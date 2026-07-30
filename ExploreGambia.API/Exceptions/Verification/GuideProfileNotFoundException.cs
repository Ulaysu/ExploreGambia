namespace ExploreGambia.API.Exceptions.Verification;

public sealed class GuideProfileNotFoundException : Exception
{
    public const string SafeMessage =
        "A Guide profile was not found for the authenticated user.";

    public GuideProfileNotFoundException()
        : base(SafeMessage)
    {
    }
}
