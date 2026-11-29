using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// Builds the phase-2 policy file from an aggregate: the registry record, its versions and its journal
/// (docs/phase2-domain.md §11).
/// </summary>
/// <remarks>
/// The builder is deterministic: the same aggregate and the same catalog version produce a byte-identical
/// file, because the versions and the entries are written in the order the aggregate holds them and the
/// content of a version in the order the version holds it. Nothing is read from the clock — the moments are
/// the ones the aggregate records — so a store that writes a policy twice writes the same file.
/// </remarks>
public static class PolicyFileDocumentBuilder
{
    /// <summary>The version of the document format this builder writes.</summary>
    public const string SchemaVersion = "2.0";

    /// <summary>Builds the file of a policy.</summary>
    /// <param name="aggregate">The policy, its versions and its journal.</param>
    /// <param name="line">The catalog version the policy is pinned to, for the cause of loss of a property form.</param>
    /// <returns>The file.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static PolicyFileDocument Build(PolicyAggregate aggregate, LineDefinition line)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        ArgumentNullException.ThrowIfNull(line);

        return new PolicyFileDocument
        {
            SchemaVersion = SchemaVersion,
            Policy = Header(aggregate.Policy),
            Versions = [.. aggregate.Versions.Select(version => Version(aggregate.Policy, version, line))],
            Transactions = [.. aggregate.Transactions.Select(Transaction)],
        };
    }

    /// <summary>The registry record of the file.</summary>
    private static PolicyFileHeader Header(IssuedPolicy policy) => new()
    {
        PolicyId = policy.PolicyId,
        PolicyNumber = policy.PolicyNumber,
        QuoteNumber = policy.QuoteNumber,
        LobCode = policy.LobCode,
        CatalogVersion = policy.CatalogVersion,
        CurrencyCode = policy.CurrencyCode,
        JurisdictionCode = policy.JurisdictionCode,
        PolicyFormCode = policy.Form is { } form ? PolicyDocumentCodes.Key(form) : null,
        Status = PolicyFileCodes.Key(policy.Status),
        CurrentVersionNumber = policy.CurrentVersionNumber,
        Term = new PolicyFileTerm
        {
            EffectiveDate = policy.Term.EffectiveDate,
            ExpirationDate = policy.Term.ExpirationDate,
        },
        BoundAt = policy.BoundAt,
        IssuedAt = policy.IssuedAt,
        Cancellation = policy.Cancellation is { } cancellation ? Cancellation(cancellation) : null,
        CreatedAt = policy.CreatedAt,
        UpdatedAt = policy.UpdatedAt,
    };

    /// <summary>One version of the file: its metadata, the phase-1 content blocks and the premium.</summary>
    private static PolicyFileVersion Version(IssuedPolicy policy, PolicyVersion version, LineDefinition line) => new()
    {
        VersionId = version.VersionId,
        VersionNumber = version.VersionNumber,
        TransactionId = version.TransactionId,
        EffectiveDate = version.EffectiveDate,
        TermDays = version.TermDays,
        PeriodDays = version.PeriodDays,
        CatalogVersion = version.CatalogVersion,
        PlanCode = version.Content.PlanCode,
        Parties = [.. version.Content.Parties.Select(PolicyDocumentBuilder.Party)],
        Objects = [.. version.Content.Objects.Select(PolicyDocumentBuilder.InsuredObject)],
        Coverages = [.. version.Content.Coverages.Select(coverage => PolicyDocumentBuilder.Coverage(coverage, policy.Form, line))],
        Underwriting = new PolicyDocumentUnderwriting
        {
            Answers = [.. version.Content.Answers.Select(PolicyDocumentBuilder.Answer)],
        },
        Premium = new PolicyFilePremium
        {
            FullTerm = PolicyDocumentBuilder.Premium(version.FullTermPremium),
            VersionPremium = version.VersionPremium,
        },
        CreatedBy = version.CreatedBy,
        CreatedAt = version.CreatedAt,
    };

    /// <summary>One entry of the journal.</summary>
    private static PolicyFileTransaction Transaction(PolicyTransaction transaction) => new()
    {
        TransactionId = transaction.TransactionId,
        Sequence = transaction.Sequence,
        Type = PolicyFileCodes.Key(transaction.Type),
        TransactionDate = transaction.TransactionDate,
        EffectiveDate = transaction.EffectiveDate,
        PremiumChange = transaction.PremiumChange,
        Description = transaction.Description,
        VersionNumber = transaction.VersionNumber,
        Endorsement = transaction.Endorsement is { } endorsement ? Endorsement(endorsement) : null,
        Cancellation = transaction.Cancellation is { } cancellation ? Cancellation(cancellation) : null,
        CreatedAt = transaction.CreatedAt,
        CreatedBy = transaction.CreatedBy,
    };

    /// <summary>The change set of an endorsement entry.</summary>
    private static PolicyFileEndorsement Endorsement(Endorsement endorsement) => new()
    {
        EndorsementId = endorsement.EndorsementId,
        EffectiveDate = endorsement.EffectiveDate,
        ReasonCode = endorsement.Reason is { } reason ? PolicyFileCodes.Key(reason) : null,
        ReasonText = endorsement.ReasonText,
        Items = [.. endorsement.Items.Select(item => new PolicyFileEndorsementItem
        {
            ChangeType = PolicyFileCodes.Key(item.ChangeType),
            Action = PolicyFileCodes.Key(item.Action),
            TargetId = item.TargetId,
            Description = item.Description,
        })],
        AppliedAt = endorsement.AppliedAt,
    };

    /// <summary>The reason a policy was cancelled.</summary>
    private static PolicyFileCancellation Cancellation(PolicyCancellation cancellation) => new()
    {
        CancelledAt = cancellation.CancelledAt,
        EffectiveDate = cancellation.EffectiveDate,
        ReasonCode = PolicyFileCodes.Key(cancellation.Reason),
        ReasonText = cancellation.ReasonText,
    };
}
