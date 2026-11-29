using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// The term of a policy: the first and the last day of cover, and the day count every ratio is taken
/// over (docs/phase2-domain.md §3.5).
/// </summary>
/// <remarks>
/// <para>
/// The term is a pair of calendar days and the difference between them: <c>[effective, expiration)</c>,
/// so a policy from 2026-01-01 to 2027-01-01 covers 365 days. The count is actual/actual within the
/// term — no 30/360 convention and no month arithmetic — because the premium of a version is a ratio of
/// days of the term and a reader must be able to reproduce it with a calendar.
/// </para>
/// <para>
/// The term is fixed at issue and never changes: a change of term is a new policy, not an endorsement
/// (docs/phase2-domain.md §7.3).
/// </para>
/// </remarks>
public sealed record PolicyTerm
{
    /// <summary>The first day of cover.</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The day after the last day of cover.</summary>
    public required DateOnly ExpirationDate { get; init; }

    /// <summary>The number of days the term covers: the denominator of every pro-rata ratio.</summary>
    public int Days => ExpirationDate.DayNumber - EffectiveDate.DayNumber;

    /// <summary>Creates a term, or names the reason the two days cannot be one.</summary>
    /// <param name="effectiveDate">The first day of cover.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <returns>The term, or the first reason it is not a term.</returns>
    public static Result<PolicyTerm> Create(DateOnly effectiveDate, DateOnly expirationDate)
    {
        if (expirationDate <= effectiveDate)
        {
            return Result.Failure<PolicyTerm>(Error.Of(
                PolicyRuleCodes.TermInvalid,
                "The expiration day is not after the effective day."));
        }

        return Result.Success(new PolicyTerm
        {
            EffectiveDate = effectiveDate,
            ExpirationDate = expirationDate,
        });
    }

    /// <summary>Whether the day falls inside the term.</summary>
    /// <param name="day">The day.</param>
    public bool Contains(DateOnly day) => day >= EffectiveDate && day < ExpirationDate;

    /// <summary>
    /// The days from a day to the end of the term: the numerator of a version's ratio
    /// (docs/phase2-domain.md §9.1).
    /// </summary>
    /// <param name="day">The first day the ratio covers.</param>
    /// <returns>The days from <paramref name="day"/> to the expiration date, never negative.</returns>
    public int DaysToExpiration(DateOnly day) => Math.Max(0, ExpirationDate.DayNumber - day.DayNumber);
}
