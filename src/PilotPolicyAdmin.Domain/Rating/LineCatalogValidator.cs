using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Rating;

/// <summary>
/// The load-time check of a line catalog (ARCHITECTURE.md §5.4, docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// The engine prices what the catalog declares, so a catalog it cannot price is refused when the line
/// loads: a quote that fails at the counter is a defect of the tariff, not of the request. The check
/// covers what the engine reads — the coverages with their rates, limit sets and deductibles, the
/// factors with their bands, the fees, the minimum premium and the tax rate. The questions of a line are
/// the policy validator's data and are not read here.
/// </remarks>
internal static class LineCatalogValidator
{
    /// <summary>Checks a line, returning the first problem, or <see langword="null"/> when it can be priced.</summary>
    /// <param name="line">The line to check.</param>
    internal static string? Validate(LineDefinition line)
    {
        if (string.IsNullOrWhiteSpace(line.Code))
        {
            return "The line has no code.";
        }

        if (string.IsNullOrWhiteSpace(line.Name))
        {
            return $"The line {line.Code} has no name.";
        }

        if (line.Currency is not { Length: 3 } || !line.Currency.All(char.IsAsciiLetterUpper))
        {
            return $"The line {line.Code} is not priced in an ISO 4217 currency.";
        }

        if (line.CatalogVersion < 1)
        {
            return $"The catalog of {line.Code} has version {line.CatalogVersion} instead of a version from 1.";
        }

        if (!IsMoney(line.MinimumPremium))
        {
            return $"The minimum premium of {line.Code} is not a non-negative money amount.";
        }

        if (line.TaxRate is < 0m or > 1m)
        {
            return $"The tax rate of {line.Code} is not a fraction between 0 and 1.";
        }

        if (line.Coverages.Count == 0)
        {
            return $"The line {line.Code} offers no coverage.";
        }

        if (line.Coverages.Select(coverage => coverage.Code).Distinct(StringComparer.Ordinal).Count() != line.Coverages.Count)
        {
            return $"The line {line.Code} offers two coverages with one code.";
        }

        foreach (CoverageDefinition coverage in line.Coverages)
        {
            if (ValidateCoverage(line, coverage) is { } problem)
            {
                return problem;
            }
        }

        foreach (FactorDefinition factor in line.Factors)
        {
            if (ValidateFactor(line, factor) is { } problem)
            {
                return problem;
            }
        }

        return ValidateFees(line);
    }

    private static string? ValidateCoverage(LineDefinition line, CoverageDefinition coverage)
    {
        if (string.IsNullOrWhiteSpace(coverage.Code))
        {
            return $"The line {line.Code} offers a coverage without a code.";
        }

        if (string.IsNullOrWhiteSpace(coverage.Label))
        {
            return $"The coverage {coverage.Code} has no label.";
        }

        if (!Enum.IsDefined(coverage.Category) || !Enum.IsDefined(coverage.Scope) || !Enum.IsDefined(coverage.Basis)
            || !Enum.IsDefined(coverage.Rate.Type))
        {
            return $"The coverage {coverage.Code} carries a value outside its enumeration.";
        }

        if (!IsMoney(coverage.Rate.Value))
        {
            return $"The rate of {coverage.Code} is not a non-negative money amount.";
        }

        foreach (LimitSet limitSet in coverage.LimitSets)
        {
            if (ValidateLimitSet(line, coverage, limitSet) is { } problem)
            {
                return problem;
            }
        }

        if (NamesAnAmount(coverage.Rate)
            && !coverage.LimitSets.All(set => set.Limits.Count(entry => entry.Scope == LimitScope.SumInsured) == 1))
        {
            return $"The rate of {coverage.Code} is applied to an amount, and its limit sets do not each carry exactly one insured-value limit.";
        }

        foreach (DeductibleOption option in coverage.Deductibles)
        {
            if (ValidateDeductible(coverage, option) is { } problem)
            {
                return problem;
            }
        }

        return null;
    }

    private static string? ValidateLimitSet(LineDefinition line, CoverageDefinition coverage, LimitSet limitSet)
    {
        if (string.IsNullOrWhiteSpace(limitSet.Key) || string.IsNullOrWhiteSpace(limitSet.Label))
        {
            return $"A limit set of {coverage.Code} has no key or no label.";
        }

        if (limitSet.Multiplier <= 0m)
        {
            return $"The limit set {coverage.Code} ({limitSet.Key}) carries a multiplier of {limitSet.Multiplier}.";
        }

        if (limitSet.Limits.Count == 0)
        {
            return $"The limit set {coverage.Code} ({limitSet.Key}) carries no limit.";
        }

        if (limitSet.Limits.Select(entry => entry.Scope).Distinct().Count() != limitSet.Limits.Count)
        {
            return $"The limit set {coverage.Code} ({limitSet.Key}) carries one scope twice.";
        }

        foreach (LimitEntry entry in limitSet.Limits)
        {
            if (!Enum.IsDefined(entry.Scope) || !IsMoney(entry.Amount))
            {
                return $"A limit entry of {coverage.Code} ({limitSet.Key}) is not a non-negative amount of a known scope.";
            }

            if (entry.Scope == LimitScope.SumInsured && entry.Amount != 0m)
            {
                return $"The insured-value limit of {coverage.Code} ({limitSet.Key}) carries {entry.Amount}: the object or the derivation supplies that amount.";
            }

            if (entry.DerivedFrom is not { } derivation)
            {
                continue;
            }

            if (derivation.Percent is <= 0m or > 100m)
            {
                return $"The limit of {coverage.Code} ({limitSet.Key}) derives {derivation.Percent} per cent of another coverage.";
            }

            if (string.Equals(derivation.CoverageCode, coverage.Code, StringComparison.Ordinal)
                || line.FindCoverage(derivation.CoverageCode) is null)
            {
                return $"The limit of {coverage.Code} ({limitSet.Key}) derives from {derivation.CoverageCode}, which is not another coverage of the line.";
            }
        }

        return null;
    }

    private static string? ValidateDeductible(CoverageDefinition coverage, DeductibleOption option)
    {
        if (!Enum.IsDefined(option.Type) || !Enum.IsDefined(option.Basis))
        {
            return $"A deductible of {coverage.Code} carries a value outside its enumeration.";
        }

        if (option.Group is { } group && string.IsNullOrWhiteSpace(group))
        {
            return $"A deductible of {coverage.Code} belongs to a group without a key.";
        }

        if (option.Multiplier <= 0m)
        {
            return $"A deductible of {coverage.Code} carries a multiplier of {option.Multiplier}.";
        }

        bool amountIsUsable = option.Type switch
        {
            DeductibleType.Fixed => IsMoney(option.Amount),
            DeductibleType.Percent => option.Amount is >= 0m and <= 100m,
            DeductibleType.WaitingDays => option.Amount >= 0m && decimal.Truncate(option.Amount) == option.Amount,
            _ => false,
        };

        return amountIsUsable
            ? null
            : $"A deductible of {coverage.Code} carries the amount {option.Amount}, which its type does not accept.";
    }

    private static string? ValidateFactor(LineDefinition line, FactorDefinition factor)
    {
        if (string.IsNullOrWhiteSpace(factor.Code) || string.IsNullOrWhiteSpace(factor.Label))
        {
            return $"A factor of {line.Code} has no code or no label.";
        }

        if (string.IsNullOrWhiteSpace(factor.Source))
        {
            return $"The factor {factor.Code} reads no source.";
        }

        if (!Enum.IsDefined(factor.Kind))
        {
            return $"The factor {factor.Code} reads its source in an unknown way.";
        }

        if (factor.AppliesTo.Count == 0)
        {
            return $"The factor {factor.Code} prices no coverage.";
        }

        foreach (string code in factor.AppliesTo)
        {
            if (!string.Equals(code, "*", StringComparison.Ordinal) && line.FindCoverage(code) is null)
            {
                return $"The factor {factor.Code} prices {code}, which the line does not offer.";
            }
        }

        if (factor.Bands.Count == 0)
        {
            return $"The factor {factor.Code} has no band.";
        }

        if (factor.Bands.Select(band => band.Key).Distinct(StringComparer.Ordinal).Count() != factor.Bands.Count)
        {
            return $"The factor {factor.Code} carries two bands with one key.";
        }

        foreach (FactorBand band in factor.Bands)
        {
            if (string.IsNullOrWhiteSpace(band.Key) || string.IsNullOrWhiteSpace(band.Label))
            {
                return $"A band of {factor.Code} has no key or no label.";
            }

            if (band.Multiplier <= 0m)
            {
                return $"The band {factor.Code} ({band.Key}) carries a multiplier of {band.Multiplier}.";
            }

            if (band.Min is { } min && band.Max is { } max && min >= max)
            {
                return $"The band {factor.Code} ({band.Key}) does not run forward: {min} to {max}.";
            }
        }

        return factor.Kind switch
        {
            FactorKind.Choice => ValidateChoiceBands(factor),
            FactorKind.Range => ValidateRangeBands(factor),
            _ => null,
        };
    }

    private static string? ValidateChoiceBands(FactorDefinition factor)
    {
        FactorBand? ranged = factor.Bands.FirstOrDefault(band => band.Min is not null || band.Max is not null);

        return ranged is null
            ? null
            : $"The band {factor.Code} ({ranged.Key}) gives a range to a factor of named values.";
    }

    /// <summary>
    /// Proves that the ranges of a factor are half-open, <c>[Min, Max)</c>, and neither overlap nor leave a
    /// gap, so a value the bands describe lands in exactly one of them (docs/rating-model-v1.md §4).
    /// </summary>
    /// <remarks>
    /// The lowest and the highest band may be bounded: a count of vehicles starts at one, and a tariff may
    /// stop at the end of what it sells — the duration of a trip ends at 90 days because a longer trip is
    /// referred, not priced. A value outside those ends is refused when it is requested
    /// (<see cref="RatingErrors.FactorBandUnknown"/>); a hole between two bands is a defect of the tariff
    /// and is refused here, never at the counter.
    /// </remarks>
    private static string? ValidateRangeBands(FactorDefinition factor)
    {
        FactorBand[] ordered = [.. factor.Bands.OrderBy(band => band.Min ?? decimal.MinValue)];

        for (int index = 1; index < ordered.Length; index++)
        {
            if (ordered[index - 1].Max is not { } previousMax || ordered[index].Min != previousMax)
            {
                return $"The bands of {factor.Code} overlap or leave a gap at {ordered[index].Key}.";
            }
        }

        return null;
    }

    private static string? ValidateFees(LineDefinition line)
    {
        if (line.Fees.Select(fee => fee.Code).Distinct(StringComparer.Ordinal).Count() != line.Fees.Count)
        {
            return $"The line {line.Code} charges two fees with one code.";
        }

        foreach (FeeDefinition fee in line.Fees)
        {
            if (string.IsNullOrWhiteSpace(fee.Code) || string.IsNullOrWhiteSpace(fee.Label))
            {
                return $"A fee of {line.Code} has no code or no label.";
            }

            if (!IsMoney(fee.Amount))
            {
                return $"The fee {fee.Code} of {line.Code} is not a non-negative money amount.";
            }
        }

        return null;
    }

    private static bool NamesAnAmount(Rate rate) =>
        rate.Type is RateType.PerMille or RateType.PercentOfExposure;

    private static bool IsMoney(decimal value) =>
        value >= 0m && decimal.Round(value, 2) == value;
}
