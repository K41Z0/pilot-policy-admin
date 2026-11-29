namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The stable codes with which the application refuses a policy document (docs/policy-document.md §6).
/// </summary>
/// <remarks>
/// The codes are <c>area.code</c> codes like the domain's, so the user interface shows the sentence its
/// resource holds and never the message of the failure (ARCHITECTURE.md §4.14). A refusal names the step of
/// the import that refused the file: the JSON itself, its shape, the version of the format, the catalog the
/// policy was priced against, the rules of the policy, or the premium it records.
/// </remarks>
public static class DocumentErrors
{
    /// <summary>The text is not JSON.</summary>
    public const string InvalidJson = "document.invalid_json";

    /// <summary>The JSON shape is not the shape of a policy: an unknown member, a missing one, or another type.</summary>
    public const string UnknownMember = "document.unknown_member";

    /// <summary>The document names a major version of the format this application does not read.</summary>
    public const string SchemaVersionUnsupported = "document.schema_version_unsupported";

    /// <summary>The document names a line of business or a catalog version the application does not have.</summary>
    public const string CatalogUnknown = "document.catalog_unknown";

    /// <summary>The document breaks a rule of the policy it describes.</summary>
    public const string Invalid = "document.invalid";

    /// <summary>The premium the document records is not the premium its selections rate.</summary>
    public const string PremiumMismatch = "document.premium_mismatch";
}
