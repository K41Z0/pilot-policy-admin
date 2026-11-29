namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// The arithmetic of a premium that is not a full term: the version premium, the unearned premium and
/// the two changes a transaction records (docs/phase2-domain.md §9).
/// </summary>
/// <remarks>
/// <para>
/// The rating engine prices a full term and nothing else; a partial term is a ratio of that total, never a
/// partial rate. The formulas are the ones the normative document states:
/// </para>
/// <code>
/// P(n)    = round(S(n).total × periodDays(n) / termDays)
/// U(n, t) = round(P(n) × (expirationDate − t) / periodDays(n))
/// change(ENDORSEMENT n) = P(n) − U(n−1, e(n))
/// change(CANCELLATION)  = −U(n, c)
/// </code>
/// <para>
/// Each stored amount is rounded once, at the moment it is stored, and never in the middle of a ratio —
/// which is why a change is the difference of two rounded amounts rather than the rounded difference of
/// two rates. The journal then adds up for a reader, and the cent that a pure rate delta would move is
/// the price of that property.
/// </para>
/// <para>
/// The class is pure: no clock, no culture, no state. The same days and the same total always produce the
/// same amount, so a version stored a year ago reproduces its premium.
/// </para>
/// </remarks>
public static class PremiumPeriod
{
    /// <summary>The price of cover from a version's effective date to the end of the term.</summary>
    /// <param name="fullTermTotal">The total of the rating snapshot for the whole term.</param>
    /// <param name="periodDays">The days from the version's effective date to the expiration date.</param>
    /// <param name="termDays">The days of the policy term.</param>
    /// <returns>The period amount, rounded once to the currency.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A day count is not positive, or the period is longer than the term.</exception>
    public static decimal VersionPremium(decimal fullTermTotal, int periodDays, int termDays)
    {
        if (termDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(termDays), termDays, "A term has at least one day.");
        }

        if (periodDays < 0 || periodDays > termDays)
        {
            throw new ArgumentOutOfRangeException(
                nameof(periodDays),
                periodDays,
                "A version period runs from its effective date to the end of the term.");
        }

        return Round(fullTermTotal * periodDays / termDays);
    }

    /// <summary>The premium of a version that is not yet earned at a day: what a cancellation refunds.</summary>
    /// <param name="versionPremium">The version premium, as <see cref="VersionPremium"/> produced it.</param>
    /// <param name="periodDays">The days the version prices.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <param name="asOf">The day the unearned premium is counted at.</param>
    /// <returns>The unearned amount, rounded once.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A day count is not positive.</exception>
    public static decimal Unearned(decimal versionPremium, int periodDays, DateOnly expirationDate, DateOnly asOf)
    {
        if (periodDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(periodDays), periodDays, "A version prices at least one day.");
        }

        int remainingDays = Math.Clamp(expirationDate.DayNumber - asOf.DayNumber, 0, periodDays);
        return Round(versionPremium * remainingDays / periodDays);
    }

    /// <summary>
    /// The change an endorsement records: the new version charged for the rest of the term, less the
    /// unearned part of the previous version at the day the change takes effect.
    /// </summary>
    /// <param name="versionPremium">The new version's premium.</param>
    /// <param name="previousVersionPremium">The premium of the version the change replaces.</param>
    /// <param name="previousPeriodDays">The days the previous version prices.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <param name="effectiveDate">The day the endorsement takes effect.</param>
    /// <returns>The signed change: positive when the insured owes more, negative when the policy refunds.</returns>
    public static decimal EndorsementChange(
        decimal versionPremium,
        decimal previousVersionPremium,
        int previousPeriodDays,
        DateOnly expirationDate,
        DateOnly effectiveDate) =>
        versionPremium
        - Unearned(previousVersionPremium, previousPeriodDays, expirationDate, effectiveDate);

    /// <summary>
    /// The refund a cancellation records: the whole unearned premium of the current version at the day
    /// cover ends, as a negative amount. A flat cancellation is the same formula with the effective date
    /// at the start of the term, which refunds the whole premium.
    /// </summary>
    /// <param name="versionPremium">The current version's premium.</param>
    /// <param name="periodDays">The days the current version prices.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <param name="cancellationEffectiveDate">The day cover ends.</param>
    /// <returns>The signed refund, never positive.</returns>
    public static decimal CancellationRefund(
        decimal versionPremium,
        int periodDays,
        DateOnly expirationDate,
        DateOnly cancellationEffectiveDate) =>
        -Unearned(versionPremium, periodDays, expirationDate, cancellationEffectiveDate);

    /// <summary>Rounds an amount to the currency, away from zero at the midpoint, as the rating model does.</summary>
    /// <param name="amount">The amount.</param>
    /// <returns>The amount with two decimals.</returns>
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
