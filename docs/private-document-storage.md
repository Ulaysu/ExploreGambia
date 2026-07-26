# Private document storage

## Architecture and trust boundaries

`IPrivateDocumentStorage` is the only application-facing storage contract. It
returns opaque keys and provider-independent metadata; it never returns local
paths, Cloudinary SDK objects, asset IDs, or delivery URLs.

Upload processing is ordered as follows:

1. The provider-independent validator checks the caller-owned stream, filename,
   declared content type, size, and file signature.
2. The server generates an unpredictable date-partitioned storage key.
3. Exactly one configured provider stores the validated bytes.
4. The caller receives the opaque key, normalized content type, and size.

Callers retain ownership of upload streams. A successful read transfers
ownership of `StoredDocumentReadResult` to the caller; callers must dispose the
result asynchronously so its stream and HTTP/provider resources are released.

Keys have the form `<prefix>/yyyy/MM/<random-id>`. They contain no filename,
email address, user ID, document number, or other client input. Application code
must store and pass keys unchanged and must not parse them or construct URLs.

The existing `IMediaService` is the public tour-media workflow.
`IPrivateDocumentStorage` is a separate private-document workflow. They are not
interchangeable and the public service must never be used for identity or
verification documents.

## Supported documents

Private storage accepts only:

| Declared content type | Extensions | Required signature |
| --- | --- | --- |
| `image/jpeg` | `.jpg`, `.jpeg` | JPEG magic bytes beginning `FF D8 FF` |
| `image/png` | `.png` | Complete eight-byte PNG signature |

Filename extension, declared content type, and detected signature must agree.
Empty files, unreadable streams, files over the configured limit, and all other
formats are rejected before a provider is invoked. This includes PDF, SVG, GIF,
WebP, executables, archives, HTML, and scripts.

## Development configuration

Local storage is for non-production development and testing only. Configure an
explicit absolute root outside `wwwroot`, for example:

```json
{
  "PrivateDocumentStorage": {
    "Provider": "Local",
    "LocalStorageRoot": "D:\\private-data\\exploregambia",
    "MaxFileSizeBytes": 5242880,
    "AllowedContentTypes": [ "image/jpeg", "image/png" ],
    "AllowedExtensions": [ ".jpg", ".jpeg", ".png" ],
    "StoragePrefix": "provider-verification"
  }
}
```

Do not add static-file middleware for this root, mount it beneath `wwwroot`, or
place it in a directory served by a reverse proxy. The process account needs
read, create, replace, and delete access only to this root.

Production startup rejects the local provider even if a path is configured.

## Production Cloudinary configuration

Production uses `Cloudinary`. Supply secrets through deployment environment
variables or an approved secret manager:

```text
PrivateDocumentStorage__Provider=Cloudinary
PRIVATE_DOCUMENT_CLOUDINARY_CLOUD_NAME=<secret-managed value>
PRIVATE_DOCUMENT_CLOUDINARY_API_KEY=<secret-managed value>
PRIVATE_DOCUMENT_CLOUDINARY_API_SECRET=<secret-managed value>
```

The private-prefixed variables are preferred. Shared `CLOUDINARY_CLOUD_NAME`,
`CLOUDINARY_API_KEY`, and `CLOUDINARY_API_SECRET` variables remain supported for
deployment compatibility. Never commit values to source, test snapshots, shell
history, or documentation.

Cloudinary uploads use `resource_type=image` and `type=authenticated`, without
transformations, recompression, or format conversion. Reads occur through a
backend-generated signed HTTPS endpoint and are streamed. Deletes use
authenticated image deletion with invalidation enabled.

CDN invalidation is requested, but edge-cache propagation is not guaranteed to
be immediate. Authorization must never rely on CDN invalidation timing.

There is no fallback from Cloudinary to local storage after configuration,
startup, upload, read, or deletion failure.

## Errors

| Condition | Application exception | Expected API outcome |
| --- | --- | --- |
| Invalid filename, type, signature, size, or stream | `DocumentValidationException` | Safe validation response |
| Missing document during read | `DocumentNotFoundException` | Not-found response |
| Invalid or unsafe configuration | `DocumentConfigurationException` / options startup failure | Startup failure or safe configuration response |
| Provider upload, read, or delete failure | `DocumentStorageException` | Generic storage failure |

Provider messages, payloads, credentials, paths, and URLs must not cross the
storage boundary. Deletion is idempotent: deleting an already missing document
succeeds. Reads after successful deletion eventually return
`DocumentNotFoundException`; Cloudinary cache invalidation may take time.

## Privacy, logging, and telemetry

Storage telemetry records operation, outcome, duration, configured provider,
validated size, and validated content type where applicable. Read/delete
correlation uses a consistent truncated SHA-256 reference, never the raw key.

Never log, return, or persist as storage metadata:

- document bytes or extracted document content;
- original filenames;
- credentials or configuration payloads;
- raw storage keys;
- local filesystem paths;
- Cloudinary response bodies, SDK objects, `asset_id`, public IDs beyond the
  internal key mapping, or public/signed/authenticated URLs.

## Automated tests

Normal quality gate:

```powershell
dotnet restore ExploreGambia.sln
dotnet build ExploreGambia.sln -c Release --no-restore
dotnet test ExploreGambia.API.Tests\ExploreGambia.API.Tests.csproj -c Release --no-build
```

Live Cloudinary tests are opt-in and are tagged
`Category=CloudinaryIntegration`. Use dedicated, least-privilege test
credentials and a non-production Cloudinary account or folder:

```powershell
$env:RUN_CLOUDINARY_PRIVATE_INTEGRATION_TESTS = "true"
$env:PRIVATE_DOCUMENT_CLOUDINARY_CLOUD_NAME = "<test value>"
$env:PRIVATE_DOCUMENT_CLOUDINARY_API_KEY = "<test value>"
$env:PRIVATE_DOCUMENT_CLOUDINARY_API_SECRET = "<test value>"
dotnet test ExploreGambia.API.Tests\ExploreGambia.API.Tests.csproj -c Release `
  --filter "Category=CloudinaryIntegration"
```

The fixture uses a unique `integration-tests/<run-id>` prefix and attempts
cleanup for every registered key even when assertions fail.

## Local-provider manual verification

- [ ] Start in a non-production environment with an absolute root outside
  `wwwroot`.
- [ ] Upload valid JPEG and PNG samples; confirm the returned key is opaque and
  contains no filename or user data.
- [ ] Read each document through the backend and compare bytes and content type.
- [ ] Delete each document and verify a later read reports not found.
- [ ] Repeat deletion and confirm it succeeds.
- [ ] Attempt direct HTTP access to the root and confirm no route/static file
  serves it.
- [ ] Cancel an upload and confirm no temporary or accessible document remains.
- [ ] Review logs for filenames, raw keys, paths, and content.

## Cloudinary manual verification

- [ ] Start with `Provider=Cloudinary` and private credentials supplied by the
  deployment secret store.
- [ ] Upload a test image and confirm Cloudinary reports
  `image/authenticated`.
- [ ] Read through the backend and compare bytes and content type.
- [ ] Attempt the corresponding unsigned `image/upload` URL and confirm access
  is denied.
- [ ] Delete through the backend and confirm repeated deletion succeeds.
- [ ] Confirm a later backend read reports not found, allowing for CDN
  invalidation propagation.
- [ ] Review application and provider logs for credentials, filenames, raw
  keys, response bodies, asset IDs, and delivery URLs.
- [ ] Remove all test-prefix assets after verification.

## Security review checklist

- [ ] Confidentiality: authenticated delivery, backend-only reads, and no
  static local exposure.
- [ ] Integrity: extension/type/signature agreement and byte-preserving upload.
- [ ] Least privilege: dedicated provider credentials and restricted local
  filesystem access.
- [ ] Secure defaults: Cloudinary selected by default; local prohibited in
  production; invalid configuration fails startup.
- [ ] Availability: bounded read/delete retries honor cancellation.
- [ ] Cleanup: local temporary files and uncertain/cancelled Cloudinary uploads
  receive best-effort cleanup.
- [ ] Isolation: provider types and URLs remain inside the provider boundary.
- [ ] Privacy: logs and results contain no content, filenames, credentials,
  provider payloads, or reusable URLs.

## Issue 17 audit record

The following audits are part of the release quality gate:

- **Dependency isolation:** production `CloudinaryDotNet` references are limited
  to the two provider implementations: the pre-existing public
  `CloudinaryMediaService` and the private
  `CloudinaryPrivateDocumentClient`. Private contracts, application results,
  validation, logging, and exception types have no SDK types.
- **URL exposure:** delivery URLs and `asset_id` exist only in the internal
  Cloudinary adapter response used to validate and discard provider output.
  `StoredDocumentResult`, `StoredDocumentReadResult`, global exception output,
  and storage log templates expose none of them.
- **Production safety:** options validation rejects unknown providers and
  incomplete configuration; the environment validator rejects local storage in
  production; production DI does not register the local implementation; the
  provider factory has no fallback branch.
- **Security:** authenticated delivery protects confidentiality; signature and
  agreement checks protect integrity; server-generated keys minimize disclosed
  identity data; bounded buffering/retries and cancellation protect resources;
  atomic local writes and uncertain-upload cleanup limit partial artifacts.

Re-run source audits when provider code changes:

```powershell
rg -n "CloudinaryDotNet" ExploreGambia.API --glob "*.cs"
rg -n "SecureUrl|PublicUrl|signedUrl|authenticatedUrl|asset_id|AssetId" `
  ExploreGambia.API\Services\PrivateDocuments `
  ExploreGambia.API\Models\PrivateDocuments `
  ExploreGambia.API\Exceptions\PrivateDocuments
rg -n "IsProduction|OptionsValidationException|fallback" `
  ExploreGambia.API\Services\PrivateDocuments `
  ExploreGambia.API\Models\Configurations
```
