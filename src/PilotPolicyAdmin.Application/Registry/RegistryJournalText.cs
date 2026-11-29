namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// The words the pilot writes into the journal and the name it records as the author, because it has no
/// identity of its own (ARCHITECTURE.md §1: identity and login are outside this application).
/// </summary>
/// <remarks>
/// These are stored values, not labels: a journal entry keeps the sentence it was written with, so a change
/// of the resource files never rewrites the journal of a policy already on file. The sentence a reader sees
/// for the entry is the one the entry carries.
/// </remarks>
public static class RegistryJournalText
{
    /// <summary>The author the registry records for a change made from the user interface.</summary>
    public const string Operator = "operator";

    /// <summary>The sentence the journal shows for the issue of a policy.</summary>
    public const string NewBusiness = "New business";
}
