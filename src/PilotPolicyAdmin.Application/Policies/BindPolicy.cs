using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Binds the quote: the policy number, the moment, and the proof that the draft satisfies the rules of bind
/// (docs/policy-rules.md §1).
/// </summary>
/// <remarks>
/// The number is assigned by the application, for the line and the year of the bind, and the aggregate
/// refuses one of another shape. The rules are the aggregate's to enforce — the use case only supplies the
/// number and the moment — so a draft that cannot be bound fails with the first finding of the validator.
/// </remarks>
public sealed class BindPolicy
{
    private readonly ILineCatalog _catalog;
    private readonly IPolicyNumberGenerator _numbers;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the line is read from.</param>
    /// <param name="numbers">The source of the policy number.</param>
    /// <param name="clock">The clock the moment of the bind comes from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public BindPolicy(ILineCatalog catalog, IPolicyNumberGenerator numbers, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(clock);

        _catalog = catalog;
        _numbers = numbers;
        _clock = clock;
    }

    /// <summary>Binds the draft.</summary>
    /// <param name="draft">The quote.</param>
    /// <returns>Success, or the first reason the quote cannot be bound.</returns>
    public Result Execute(Policy draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        Result<LineDefinition> lineResult = DraftLine.Find(_catalog, draft);
        if (lineResult.IsFailure)
        {
            return Result.Failure(lineResult.Error!);
        }

        DateTimeOffset boundAt = _clock.Now;
        string policyNumber = _numbers.NextPolicyNumber(draft.LobCode, boundAt.Year);

        return draft.Bind(lineResult.Value, policyNumber, boundAt);
    }
}
