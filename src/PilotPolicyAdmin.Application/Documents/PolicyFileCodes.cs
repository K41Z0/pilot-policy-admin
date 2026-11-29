using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The vocabulary of the phase-2 policy file: the key each value of the registry is written as, and the
/// value a key names (docs/phase2-domain.md §11).
/// </summary>
/// <remarks>
/// <para>
/// One place for both directions, because the file is a round trip: the builder writes a key and the reader
/// must read back the value it named. The keys of the phase-1 blocks — parties, objects, coverages,
/// underwriting, premium — stay where they are in <see cref="PolicyDocumentCodes"/>: a version carries the
/// same blocks, so it carries the same vocabulary.
/// </para>
/// <para>
/// The status enum gained <see cref="PolicyStatus.Cancelled"/> with the registry, so the file names it here
/// and not in the phase-1 codec: a 1.0 document is a quote or a policy, and a reader of that format must not
/// accept a cancelled status it has no shape for.
/// </para>
/// </remarks>
internal static class PolicyFileCodes
{
    /// <summary>The key of a status of a registry policy.</summary>
    internal static string Key(PolicyStatus status) => status switch
    {
        PolicyStatus.Cancelled => "CANCELLED",
        PolicyStatus.Bound => "BOUND",
        PolicyStatus.Quote => "QUOTE",
        _ => "ISSUED",
    };

    /// <summary>The status a key names, or <see langword="null"/>.</summary>
    internal static PolicyStatus? ParseStatus(string? value) => value switch
    {
        "ISSUED" => PolicyStatus.Issued,
        "CANCELLED" => PolicyStatus.Cancelled,
        _ => null,
    };

    /// <summary>The key of a kind of journal entry.</summary>
    internal static string Key(PolicyTransactionType type) => type switch
    {
        PolicyTransactionType.Endorsement => "ENDORSEMENT",
        PolicyTransactionType.Cancellation => "CANCELLATION",
        _ => "NEW_BUSINESS",
    };

    /// <summary>The kind of journal entry a key names, or <see langword="null"/>.</summary>
    internal static PolicyTransactionType? ParseTransactionType(string? value) => value switch
    {
        "NEW_BUSINESS" => PolicyTransactionType.NewBusiness,
        "ENDORSEMENT" => PolicyTransactionType.Endorsement,
        "CANCELLATION" => PolicyTransactionType.Cancellation,
        _ => null,
    };

    /// <summary>The key of a kind of endorsement item.</summary>
    internal static string Key(EndorsementChangeType changeType) => changeType switch
    {
        EndorsementChangeType.Limit => "LIMIT",
        EndorsementChangeType.Deductible => "DEDUCTIBLE",
        EndorsementChangeType.Driver => "DRIVER",
        EndorsementChangeType.InsuredObject => "OBJECT",
        _ => "COVERAGE",
    };

    /// <summary>The kind of endorsement item a key names, or <see langword="null"/>.</summary>
    internal static EndorsementChangeType? ParseChangeType(string? value) => value switch
    {
        "COVERAGE" => EndorsementChangeType.Coverage,
        "LIMIT" => EndorsementChangeType.Limit,
        "DEDUCTIBLE" => EndorsementChangeType.Deductible,
        "DRIVER" => EndorsementChangeType.Driver,
        "OBJECT" => EndorsementChangeType.InsuredObject,
        _ => null,
    };

    /// <summary>The key of what an endorsement item does.</summary>
    internal static string Key(EndorsementAction action) => action switch
    {
        EndorsementAction.Remove => "REMOVE",
        EndorsementAction.Modify => "MODIFY",
        _ => "ADD",
    };

    /// <summary>What an endorsement item does, as a key names it, or <see langword="null"/>.</summary>
    internal static EndorsementAction? ParseAction(string? value) => value switch
    {
        "ADD" => EndorsementAction.Add,
        "REMOVE" => EndorsementAction.Remove,
        "MODIFY" => EndorsementAction.Modify,
        _ => null,
    };

    /// <summary>The key of the reason of a change.</summary>
    internal static string Key(PolicyChangeReason reason) => reason switch
    {
        PolicyChangeReason.DataCorrection => "DATA_CORRECTION",
        PolicyChangeReason.Underwriter => "UNDERWRITER",
        PolicyChangeReason.Other => "OTHER",
        _ => "INSURED_REQUEST",
    };

    /// <summary>The reason a key names, or <see langword="null"/>.</summary>
    internal static PolicyChangeReason? ParseReason(string? value) => value switch
    {
        "INSURED_REQUEST" => PolicyChangeReason.InsuredRequest,
        "DATA_CORRECTION" => PolicyChangeReason.DataCorrection,
        "UNDERWRITER" => PolicyChangeReason.Underwriter,
        "OTHER" => PolicyChangeReason.Other,
        _ => null,
    };
}
