using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Application.Policies;

/// <summary>
/// Starts a quote of a line: the identity, the term and the catalog version of the draft the wizard fills
/// (ARCHITECTURE.md §4.7).
/// </summary>
/// <remarks>
/// The quote is created with the number the application assigns and the day of the clock, so two quotes
/// never share an identity. The term is the one the wizard already knows — a year of cover for a policy
/// line, the days of the trip for travel, which the object step sets again from the trip itself.
/// </remarks>
public sealed class StartPolicyDraft
{
    /// <summary>The jurisdiction whose rules the pilot applies. The catalog carries no jurisdiction yet.</summary>
    public const string PilotJurisdiction = "LV";

    private readonly ILineCatalog _catalog;
    private readonly IPolicyNumberGenerator _numbers;
    private readonly IClock _clock;

    /// <summary>Creates the use case.</summary>
    /// <param name="catalog">The catalog the line is read from.</param>
    /// <param name="numbers">The source of the quote number.</param>
    /// <param name="clock">The clock the quote date and its moment come from.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public StartPolicyDraft(ILineCatalog catalog, IPolicyNumberGenerator numbers, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(clock);

        _catalog = catalog;
        _numbers = numbers;
        _clock = clock;
    }

    /// <summary>Creates the quote of a line with the given term.</summary>
    /// <param name="lobCode">The line code, for example <c>LOB_AUTO</c>.</param>
    /// <param name="effectiveDate">The first day of cover.</param>
    /// <param name="expirationDate">The day after the last day of cover.</param>
    /// <returns>The draft, or the reason it cannot be created.</returns>
    public Result<Policy> Execute(string lobCode, DateOnly effectiveDate, DateOnly expirationDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lobCode);

        LineDefinition? line = _catalog.Lines.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, lobCode, StringComparison.Ordinal));

        if (line is null)
        {
            return Result.Failure<Policy>(Error.Of(
                Domain.Rating.RatingErrors.CatalogUnknown,
                $"No line {lobCode} is registered."));
        }

        return Policy.Create(
            Guid.NewGuid(),
            line.Code,
            line.CatalogVersion,
            _numbers.NextQuoteNumber(line.Code, _clock.Today.Year),
            _clock.Today,
            effectiveDate,
            expirationDate,
            PilotJurisdiction,
            line.Currency,
            _clock.Now);
    }
}
