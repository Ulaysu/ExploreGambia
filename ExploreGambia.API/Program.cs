using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using ExploreGambia.API.CustomActionFilters;
using ExploreGambia.API.Data;
using ExploreGambia.API.Mapping;
using ExploreGambia.API.Middleware;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Repositories;
using ExploreGambia.API.Services;
using ExploreGambia.API.Services.Payments;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Npgsql;
using Serilog;
using System;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Stripe;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.OpenApi;
using ExploreGambia.API.Services.Reviews;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Cloudinary;
using ExploreGambia.API.Services.PrivateDocuments.Validation;


var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// Add services to the container.

// Configure Serilog
var logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("Logs/ExploreGambia_Log.txt", rollingInterval: RollingInterval.Minute)
    .MinimumLevel.Information()
    .CreateLogger();

builder.Logging.ClearProviders();
builder.Logging.AddSerilog(logger);


builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidateModelAttribute>(); // Add the global filter here
})
.AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173",
            "https://eg-frontend-pi.vercel.app")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    // Render and other reverse proxies send the original client details in
    // forwarded headers. The rate limiter depends on RemoteIpAddress, so these
    // headers must be processed before the limiter runs.
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    // Only accept the nearest proxy hop. This keeps spoofed client-provided
    // header chains from influencing the IP address used by rate limiting.
    options.ForwardLimit = 1;

    // Trusted proxy addresses are supplied by deployment configuration so the
    // app does not hard-code environment-specific infrastructure details.
    ForwardedHeadersConfiguration.ConfigureTrustedSources(options, builder.Configuration);
});

builder.Services.Configure<RateLimitingOptions>(
    builder.Configuration.GetSection(RateLimitingOptions.SectionName));

builder.Services.AddSingleton<
    IPostConfigureOptions<PrivateDocumentStorageOptions>,
    PrivateDocumentStorageOptionsNormalizer>();
builder.Services.AddSingleton<
    IValidateOptions<PrivateDocumentStorageOptions>,
    PrivateDocumentStorageOptionsValidator>();
builder.Services
    .AddOptions<PrivateDocumentStorageOptions>()
    .BindConfiguration(PrivateDocumentStorageOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<
    IConfigureOptions<CloudinaryPrivateDocumentStorageOptions>,
    CloudinaryPrivateDocumentStorageOptionsSetup>();
builder.Services.AddSingleton<
    IValidateOptions<CloudinaryPrivateDocumentStorageOptions>,
    CloudinaryPrivateDocumentStorageStartupValidator>();
builder.Services
    .AddOptions<CloudinaryPrivateDocumentStorageOptions>()
    .ValidateOnStart();
builder.Services.AddHttpClient<ICloudinaryPrivateDocumentClient, CloudinaryPrivateDocumentClient>();
builder.Services.AddSingleton<IPrivateDocumentFileNameValidator, PrivateDocumentFileNameValidator>();
builder.Services.AddSingleton<IPrivateDocumentValidator, PrivateDocumentValidator>();
builder.Services.AddSingleton<IPrivateDocumentStorageKeyGenerator, PrivateDocumentStorageKeyGenerator>();
builder.Services.AddScoped<CloudinaryPrivateDocumentStorage>();
builder.Services.AddScoped<LocalPrivateDocumentStorage>();
builder.Services.AddScoped<IPrivateDocumentStorage>(serviceProvider =>
{
    var provider = serviceProvider
        .GetRequiredService<IOptions<PrivateDocumentStorageOptions>>()
        .Value.Provider;
    return provider switch
    {
        ExploreGambia.API.Models.PrivateDocuments.PrivateDocumentStorageProvider.Cloudinary =>
            serviceProvider.GetRequiredService<CloudinaryPrivateDocumentStorage>(),
        ExploreGambia.API.Models.PrivateDocuments.PrivateDocumentStorageProvider.Local =>
            serviceProvider.GetRequiredService<LocalPrivateDocumentStorage>(),
        _ => throw new InvalidOperationException(
            "The selected private document storage provider is unsupported.")
    };
});

// Build concrete limiter rules once at startup. Missing or invalid values fall
// back to conservative defaults instead of disabling auth endpoint protection.
var defaultRateLimitingOptions = new RateLimitingOptions();
var configuredRateLimitingOptions =
    builder.Configuration
        .GetSection(RateLimitingOptions.SectionName)
        .Get<RateLimitingOptions>()
    ?? defaultRateLimitingOptions;

var loginRateLimit = ResolveRateLimitRule(
    configuredRateLimitingOptions.Login,
    defaultRateLimitingOptions.Login);
var registrationRateLimit = ResolveRateLimitRule(
    configuredRateLimitingOptions.Registration,
    defaultRateLimitingOptions.Registration);
var refreshTokenRateLimit = ResolveRateLimitRule(
    configuredRateLimitingOptions.RefreshToken,
    defaultRateLimitingOptions.RefreshToken);

builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = async (context, cancellationToken) =>
    {
        // Fixed-window limiters expose RetryAfter when a request is rejected;
        // forwarding it helps clients back off without changing the JSON body.
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds))
                .ToString(CultureInfo.InvariantCulture);
        }

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";

        await context.HttpContext.Response.WriteAsJsonAsync(
            new { message = "Too many requests. Please try again later." },
            cancellationToken);
    };

    // Auth policies are separated so login, registration, and refresh-token
    // traffic cannot consume each other's request budgets.
    options.AddPolicy(AuthRateLimitPolicyNames.Login, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            ResolveClientRateLimitPartitionKey(httpContext),
            _ => CreateFixedWindowLimiterOptions(loginRateLimit)));

    options.AddPolicy(AuthRateLimitPolicyNames.Register, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            ResolveClientRateLimitPartitionKey(httpContext),
            _ => CreateFixedWindowLimiterOptions(registrationRateLimit)));

    options.AddPolicy(AuthRateLimitPolicyNames.RefreshToken, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            ResolveClientRateLimitPartitionKey(httpContext),
            _ => CreateFixedWindowLimiterOptions(refreshTokenRateLimit)));
});


// Add API Versioning
var apiVersioningBuilder = builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;

    options.ApiVersionReader = ApiVersionReader.Combine(
        new UrlSegmentApiVersionReader(),
        new HeaderApiVersionReader("x-api-version"),
        new QueryStringApiVersionReader("api-version")
    );
});

// Configure API Explorer for versioning
apiVersioningBuilder.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV"; // Example: "v1"
    options.SubstituteApiVersionInUrl = true;
});



// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Explore Gambia API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = JwtBearerDefaults.AuthenticationScheme.ToLowerInvariant(),
        BearerFormat = "JWT"
    });

    options.OperationFilter<AuthorizeOperationFilter>();
});

builder.Services.AddAutoMapper(cfg =>
{
    cfg.AddProfile<AutoMapperProfiles>();
});

// Add Repositories
builder.Services.AddScoped<ITourRepository, TourRepository>();
builder.Services.AddScoped<ITourGuideRepository, TourGuideRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<ITokenRepository, TokenRepository>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IStripePaymentService, StripePaymentService>();
builder.Services.AddScoped<IMediaService, CloudinaryMediaService>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();
builder.Services.AddScoped<IReviewService, ReviewsService>();

builder.Services.Configure<ModemPayOptions>(options =>
{
    options.PublicKey = Environment.GetEnvironmentVariable("MODEMPAY_PUBLIC_KEY")
        ?? builder.Configuration["ModemPay:PublicKey"]
        ?? string.Empty;
    options.SecretKey = Environment.GetEnvironmentVariable("MODEMPAY_SECRET_KEY")
        ?? builder.Configuration["ModemPay:SecretKey"]
        ?? string.Empty;
    options.WebhookSecret = Environment.GetEnvironmentVariable("MODEMPAY_WEBHOOK_SECRET")
        ?? builder.Configuration["ModemPay:WebhookSecret"]
        ?? string.Empty;
    options.Currency = Environment.GetEnvironmentVariable("MODEMPAY_CURRENCY")
        ?? builder.Configuration["ModemPay:Currency"]
        ?? "GMD";
    options.BaseUrl = Environment.GetEnvironmentVariable("MODEMPAY_BASE_URL")
        ?? builder.Configuration["ModemPay:BaseUrl"]
        ?? "https://api.modempay.com";
    options.TransactionPathTemplate = Environment.GetEnvironmentVariable("MODEMPAY_TRANSACTION_PATH_TEMPLATE")
        ?? builder.Configuration["ModemPay:TransactionPathTemplate"]
        ?? "/transactions/{transactionId}";
});

builder.Services.AddHttpClient<IModemPayClient, ModemPayClient>((serviceProvider, client) =>
{
    var options =
        serviceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<ModemPayOptions>>()
            .Value;

    client.BaseAddress =
        new Uri(options.BaseUrl);

    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer",
            options.SecretKey);

    client.DefaultRequestHeaders.Accept.Add(
        new MediaTypeWithQualityHeaderValue("application/json"));
});

// Stripe configuration

builder.Services.Configure<StripeOptions>(options =>
{
    options.SecretKey = Environment.GetEnvironmentVariable("STRIPE_SECRET_KEY")
        ?? builder.Configuration["Stripe:SecretKey"]
        ?? string.Empty;
    options.PublishableKey = Environment.GetEnvironmentVariable("STRIPE_PUBLISHABLE_KEY")
        ?? builder.Configuration["Stripe:PublishableKey"]
        ?? string.Empty;
    options.SuccessUrl = Environment.GetEnvironmentVariable("STRIPE_SUCCESS_URL")
        ?? builder.Configuration["Stripe:SuccessUrl"]
        ?? string.Empty;
    options.CancelUrl = Environment.GetEnvironmentVariable("STRIPE_CANCEL_URL")
        ?? builder.Configuration["Stripe:CancelUrl"]
        ?? string.Empty;
    options.WebhookSecret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET")
        ?? builder.Configuration["Stripe:WebhookSecret"]
        ?? string.Empty;
});

var stripeSecretKey = Environment.GetEnvironmentVariable("STRIPE_SECRET_KEY");
if (string.IsNullOrEmpty(stripeSecretKey))
{
    throw new InvalidOperationException("Stripe Secret key is missing!");
}

StripeConfiguration.ApiKey = stripeSecretKey;



builder.Services.AddIdentityCore<ApplicationUser>()
    .AddRoles<IdentityRole>()
    .AddTokenProvider<DataProtectorTokenProvider<ApplicationUser>>("ExploreGambia")
    .AddEntityFrameworkStores<ExploreGambiaAuthDbContext>()
    .AddDefaultTokenProviders();

// Add AuthService to DI
builder.Services.AddScoped<IAuthService, AuthService>();

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;
    options.Password.RequiredUniqueChars = 1;
});

builder.Services.AddDataProtection().PersistKeysToDbContext<ExploreGambiaAuthDbContext>();


var dbConnection = ResolvePostgresConnectionString(builder.Configuration);
if (string.IsNullOrWhiteSpace(dbConnection))
{
    throw new InvalidOperationException(
        "PostgreSQL connection is missing. Configure ConnectionStrings__DefaultConnection, DATABASE_URL, or PGHOST/PGPORT/PGDATABASE/PGUSER/PGPASSWORD.");
}

if (!builder.Environment.IsDevelopment() &&
    (dbConnection.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
     dbConnection.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException(
        "Production database connection is pointing to localhost. Configure ConnectionStrings__DefaultConnection in Railway.");
}

ValidatePostgresConnectionString(dbConnection);

// Add DbContext
builder.Services.AddDbContext<ExploreGambiaDbContext>(options => 
options.UseNpgsql(
    dbConnection, npsql => npsql.MigrationsHistoryTable("__EFMigrationsHistory_App")));
 
builder.Services.AddDbContext<ExploreGambiaAuthDbContext>(options =>
    options.UseNpgsql(
    dbConnection, npsql => npsql.MigrationsHistoryTable("__EFMigrationsHistory_Auth")));

// Read the secret key from environment variable
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET");

if (string.IsNullOrEmpty(jwtSecret))
{
    throw new InvalidOperationException("JWT Secret key is missing!");
}

// Configure JWT authentication
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            //ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidAudiences = new[] { builder.Configuration["Jwt:Audience"] },
            IssuerSigningKey = key

        };
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                if (context.Exception.GetType() == typeof(SecurityTokenExpiredException))
                {
                    Log.Warning("Expired JWT Token.");
                    context.Response.Headers["WWW-Authenticate"] = "Bearer, error=\"expired_token\"";
                }
                else if (context.Exception.GetType() == typeof(SecurityTokenInvalidSignatureException) || context.Exception.GetType() == typeof(SecurityTokenException))
                {
                    Log.Warning("Invalid JWT Token.");
                    context.Response.Headers["WWW-Authenticate"] = "Bearer, error=\"invalid_token\"";
                }
                else
                {
                    Log.Error(context.Exception, "JWT Authentication failed.");
                }
                return Task.CompletedTask;
            },
        };
    });

builder.Services.AddScoped<DataSeeder>();



try
{
    var app = builder.Build();
    
    if (builder.Configuration.GetValue("DataSeeding:Enabled", true))
    {
        // Production startup seeds data by default; integration tests disable
        // this switch so they can exercise middleware without a live database.
        using (var scope = app.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var seeder = services.GetRequiredService<DataSeeder>();
            await seeder.SeedAsync();
        }
    }
    
    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment() || app.Environment.IsProduction())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseMiddleware<GlobalExceptionHandler>();

    // This must run before anything that reads Connection.RemoteIpAddress,
    // including endpoint rate-limiting policies.
    app.UseForwardedHeaders();

    app.UseHttpsRedirection();

    app.UseCors("FrontendPolicy");

    app.UseAuthentication();

    app.UseAuthorization();

    app.UseRateLimiter();

    app.MapControllers();

    app.Run();
}
catch (Exception ex)
{
    Console.WriteLine($"Fatal error: {ex.Message}\n{ex.StackTrace}");
}

static string? ResolvePostgresConnectionString(IConfiguration configuration)
{
    var configuredConnection = configuration.GetConnectionString("DefaultConnection");
    if (!string.IsNullOrWhiteSpace(configuredConnection))
    {
        return configuredConnection;
    }

    var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
    if (!string.IsNullOrWhiteSpace(databaseUrl) &&
        Uri.TryCreate(databaseUrl, UriKind.Absolute, out var databaseUri))
    {
        var userInfo = databaseUri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = databaseUri.Host,
            Port = databaseUri.Port > 0 ? databaseUri.Port : 5432,
            Database = databaseUri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo.ElementAtOrDefault(0) ?? string.Empty),
            Password = Uri.UnescapeDataString(userInfo.ElementAtOrDefault(1) ?? string.Empty),
            SslMode = SslMode.Require
        };

        return builder.ConnectionString;
    }

    var host = Environment.GetEnvironmentVariable("PGHOST");
    var database = Environment.GetEnvironmentVariable("PGDATABASE");
    var username = Environment.GetEnvironmentVariable("PGUSER");
    var password = Environment.GetEnvironmentVariable("PGPASSWORD");

    if (string.IsNullOrWhiteSpace(host) ||
        string.IsNullOrWhiteSpace(database) ||
        string.IsNullOrWhiteSpace(username) ||
        string.IsNullOrWhiteSpace(password))
    {
        return null;
    }

    var portValue = Environment.GetEnvironmentVariable("PGPORT");
    var port = int.TryParse(portValue, out var parsedPort) ? parsedPort : 5432;

    return new NpgsqlConnectionStringBuilder
    {
        Host = host,
        Port = port,
        Database = database,
        Username = username,
        Password = password,
        SslMode = SslMode.Require
    }.ConnectionString;
}

static void ValidatePostgresConnectionString(string connectionString)
{
    NpgsqlConnectionStringBuilder builder;
    try
    {
        builder = new NpgsqlConnectionStringBuilder(connectionString);
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException(
            "PostgreSQL connection string is invalid. Use Host=...;Port=...;Database=...;Username=...;Password=... format or set DATABASE_URL.",
            ex);
    }

    if (string.IsNullOrWhiteSpace(builder.Host))
    {
        throw new InvalidOperationException(
            "PostgreSQL connection string is missing Host. Check the Railway ConnectionStrings__DefaultConnection variable.");
    }
}

static RateLimitRuleOptions ResolveRateLimitRule(
    RateLimitRuleOptions? configuredRule,
    RateLimitRuleOptions defaultRule)
{
    if (configuredRule == null)
    {
        return defaultRule;
    }

    return new RateLimitRuleOptions
    {
        // Treat non-positive config values as absent so an accidental 0 cannot
        // turn an endpoint into an always-rejected route.
        PermitLimit = configuredRule.PermitLimit > 0
            ? configuredRule.PermitLimit
            : defaultRule.PermitLimit,
        WindowSeconds = configuredRule.WindowSeconds > 0
            ? configuredRule.WindowSeconds
            : defaultRule.WindowSeconds
    };
}

static string ResolveClientRateLimitPartitionKey(HttpContext httpContext)
{
    // ForwardedHeadersMiddleware rewrites RemoteIpAddress when the request came
    // through a trusted proxy, so this key represents the real client in Render.
    var remoteIpAddress = httpContext.Connection.RemoteIpAddress?.ToString();

    return string.IsNullOrWhiteSpace(remoteIpAddress)
        ? "unknown-client"
        : remoteIpAddress;
}

static FixedWindowRateLimiterOptions CreateFixedWindowLimiterOptions(
    RateLimitRuleOptions rule)
{
    // Queueing auth attempts would make rejected brute-force traffic consume
    // server resources, so fail fast once the fixed window is full.
    return new FixedWindowRateLimiterOptions
    {
        PermitLimit = rule.PermitLimit,
        Window = TimeSpan.FromSeconds(rule.WindowSeconds),
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        QueueLimit = 0,
        AutoReplenishment = true
    };
}

public partial class Program
{
}
