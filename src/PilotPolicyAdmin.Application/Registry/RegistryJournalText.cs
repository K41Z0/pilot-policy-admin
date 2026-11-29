using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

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

    /// <summary>The sentence of a coverage added by an endorsement.</summary>
    /// <param name="coverageCode">The code of the coverage in the catalog.</param>
    public static string CoverageAdded(string coverageCode) => $"Coverage {coverageCode} added";

    /// <summary>The sentence of a coverage taken out by an endorsement.</summary>
    /// <param name="coverageCode">The code of the coverage in the catalog.</param>
    public static string CoverageRemoved(string coverageCode) => $"Coverage {coverageCode} removed";

    /// <summary>The sentence of a limit changed by an endorsement.</summary>
    /// <param name="coverageCode">The code of the coverage whose limit changed.</param>
    public static string LimitChanged(string coverageCode) => $"Limit of {coverageCode} changed";

    /// <summary>The sentence of a deductible changed by an endorsement.</summary>
    /// <param name="coverageCode">The code of the coverage whose deductible changed.</param>
    public static string DeductibleChanged(string coverageCode) => $"Deductible of {coverageCode} changed";

    /// <summary>The sentence of a driver added by an endorsement.</summary>
    /// <param name="name">The name of the driver.</param>
    public static string DriverAdded(string name) => $"Driver {name} added";

    /// <summary>The sentence of a driver removed by an endorsement.</summary>
    /// <param name="name">The name of the driver.</param>
    public static string DriverRemoved(string name) => $"Driver {name} removed";

    /// <summary>The sentence of an insured object changed by an endorsement.</summary>
    /// <param name="objectType">The kind of object that changed.</param>
    public static string ObjectChanged(InsuredObjectType objectType) => objectType switch
    {
        InsuredObjectType.Vehicle => "Vehicle details changed",
        InsuredObjectType.PropertyLocation => "Dwelling details changed",
        _ => "Trip details changed",
    };

    /// <summary>The sentence an endorsement writes, from the changes it applies.</summary>
    /// <param name="items">The changes of the batch.</param>
    /// <exception cref="ArgumentNullException">The changes are null.</exception>
    public static string Endorsement(IReadOnlyList<EndorsementItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return string.Join("; ", items.Select(item => item.Description));
    }

    /// <summary>The sentence a cancellation writes, from the reason it records.</summary>
    /// <param name="reason">Why the policy is cancelled.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    public static string Cancellation(PolicyChangeReason reason, string? reasonText) => reason switch
    {
        PolicyChangeReason.InsuredRequest => "Cancellation at the insured's request",
        PolicyChangeReason.DataCorrection => "Cancellation for a data correction",
        PolicyChangeReason.Underwriter => "Cancellation by the underwriter",
        _ => $"Cancellation: {reasonText}",
    };
}
