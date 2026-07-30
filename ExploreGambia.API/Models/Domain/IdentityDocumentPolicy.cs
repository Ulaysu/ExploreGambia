namespace ExploreGambia.API.Models.Domain;

/// <summary>
/// Defines server-controlled evidence requirements for supported identity
/// document types.
/// </summary>
public static class IdentityDocumentPolicy
{
    public static bool RequiresBackEvidence(IdentityDocumentType documentType) =>
        documentType switch
        {
            IdentityDocumentType.NationalId => true,
            IdentityDocumentType.Passport => false,
            IdentityDocumentType.DriversLicence => true,
            _ => throw new ArgumentOutOfRangeException(
                nameof(documentType),
                documentType,
                "Unsupported identity document type.")
        };

    public static bool TryParse(string? value, out IdentityDocumentType documentType)
    {
        var normalizedValue = value?.Trim();

        if (string.Equals(
                normalizedValue,
                nameof(IdentityDocumentType.NationalId),
                StringComparison.OrdinalIgnoreCase))
        {
            documentType = IdentityDocumentType.NationalId;
            return true;
        }

        if (string.Equals(
                normalizedValue,
                nameof(IdentityDocumentType.Passport),
                StringComparison.OrdinalIgnoreCase))
        {
            documentType = IdentityDocumentType.Passport;
            return true;
        }

        if (string.Equals(
                normalizedValue,
                nameof(IdentityDocumentType.DriversLicence),
                StringComparison.OrdinalIgnoreCase))
        {
            documentType = IdentityDocumentType.DriversLicence;
            return true;
        }

        documentType = default;
        return false;
    }
}
