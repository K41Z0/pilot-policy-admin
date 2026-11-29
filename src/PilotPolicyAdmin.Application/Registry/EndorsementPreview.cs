using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Registry;

/// <summary>
/// What an endorsement would do to a policy, before it is written: the version it produces, the day it takes
/// effect and the premium it changes (ARCHITECTURE.md §10.3).
/// </summary>
/// <remarks>
/// <para>
/// The amounts are the ones the journal would record, not a forecast of them: the preview is the evaluation
/// <see cref="ApplyEndorsement"/> performs, read instead of saved, so a reader who confirms sees exactly the
/// numbers the policy is then written with (docs/phase2-domain.md §9).
/// </para>
/// <para>
/// Nothing here is stored, and nothing here can be entered: a caller passes a content and the use case prices
/// it. A version that would be refused is not previewed at all — the refusal is the answer.
/// </para>
/// </remarks>
public sealed record EndorsementPreview
{
    /// <summary>The policy the change amends.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The currency of the amounts, as the policy records it.</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>The version the policy currently reads: the one the change replaces.</summary>
    public required int CurrentVersionNumber { get; init; }

    /// <summary>The version the change would write.</summary>
    public required int NextVersionNumber { get; init; }

    /// <summary>The day the change would take effect.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The premium of the current version, for the days it prices.</summary>
    public required decimal CurrentVersionPremium { get; init; }

    /// <summary>The premium the next version would price for the rest of the term.</summary>
    public required decimal NextVersionPremium { get; init; }

    /// <summary>The next version's price for the whole term, as the engine rated it.</summary>
    public required decimal FullTermPremium { get; init; }

    /// <summary>
    /// The signed change the journal would record: the next version charged for the rest of the term, less the
    /// unearned part of the current one.
    /// </summary>
    public required decimal PremiumChange { get; init; }

    /// <summary>The premium the policy would have been written for after the entry.</summary>
    public required decimal WrittenPremiumAfter { get; init; }

    /// <summary>Reads an evaluated change as the preview a reader is shown.</summary>
    /// <param name="evaluation">The change, evaluated and not yet written.</param>
    /// <returns>The version it would produce and the amount it would move.</returns>
    /// <exception cref="ArgumentNullException">The evaluation is null.</exception>
    /// <exception cref="InvalidOperationException">The evaluated policy holds no endorsement entry.</exception>
    internal static EndorsementPreview From(EndorsementEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);

        PolicyAggregate before = evaluation.Before;
        PolicyAggregate after = evaluation.After;
        PolicyTransaction entry = after.Transactions[^1];
        if (entry.Type != PolicyTransactionType.Endorsement)
        {
            throw new InvalidOperationException(
                $"The evaluated change of {after.Policy.PolicyNumber} wrote no endorsement entry to read.");
        }

        return new EndorsementPreview
        {
            PolicyId = after.Policy.PolicyId,
            CurrencyCode = after.Policy.CurrencyCode,
            CurrentVersionNumber = before.CurrentVersion.VersionNumber,
            NextVersionNumber = after.CurrentVersion.VersionNumber,
            EffectiveDate = after.CurrentVersion.EffectiveDate,
            CurrentVersionPremium = before.CurrentVersion.VersionPremium,
            NextVersionPremium = after.CurrentVersion.VersionPremium,
            FullTermPremium = after.CurrentVersion.FullTermPremium.Total,
            PremiumChange = entry.PremiumChange,
            WrittenPremiumAfter = after.WrittenPremium,
        };
    }
}
