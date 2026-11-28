using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Rating;

/// <summary>
/// The premium of a policy, computed from a line catalog and a rating request — the normative formula of
/// docs/rating-model-v1.md §1–§3.
/// </summary>
/// <remarks>
/// <para>
/// The engine is a pure function of its two inputs: the catalog it was created with and the request it
/// prices. It reads no clock, no store and no draft, so the same catalog version and the same request
/// always produce the same snapshot (ARCHITECTURE.md §4.9). The tariff is data: adding a rate, a factor
/// band or a limit set changes the catalog and its version, never this class.
/// </para>
/// <para>
/// One premium per selected coverage: the rate applied to the exposure, times the factors that price that
/// coverage, times the multiplier of the chosen limit set and of the chosen deductible, rounded once.
/// Then the line minimum as its own adjustment, the fees of the line, and the tax on net and fees. The
/// product statement — *base tariff × line factors + correction for limits and deductible* — is the same
/// arithmetic: the correction is the loading of the rated base (docs/rating-model-v1.md §1).
/// </para>
/// <para>
/// The engine does not judge the policy. It refuses a selection it cannot price and says nothing about
/// coverages forbidden together, dates, parties or status; those are the policy's rules
/// (<see cref="PolicyValidator"/>), declared by the catalog and enforced before the engine runs.
/// </para>
/// </remarks>
public sealed class RatingEngine
{
    /// <summary>The version of the rating model this engine implements, recorded in every snapshot.</summary>
    public const string Version = "1.0";

    private const string MinimumAdjustmentCode = "MIN_PREMIUM";
    private const string MinimumAdjustmentLabel = "Minimum premium";

    private readonly LineDefinition[] _lines;

    private RatingEngine(LineDefinition[] lines) => _lines = lines;

    /// <summary>
    /// Creates an engine over a catalog, refusing a line the engine cannot price.
    /// </summary>
    /// <remarks>
    /// The catalog is checked when it loads, never at the first quote: a multiplier not above zero, a band
    /// that leaves a gap or overlaps, an amount that is not money, a limit set without its insured-value
    /// entry — the line is refused with <see cref="RatingErrors.ConfigInvalid"/>
    /// (ARCHITECTURE.md §5.4, docs/rating-model-v1.md §4).
    /// </remarks>
    /// <param name="lines">The lines of the catalog, in catalog order.</param>
    /// <returns>The engine, or the first reason the catalog cannot be priced.</returns>
    /// <exception cref="ArgumentNullException">The lines are null.</exception>
    public static Result<RatingEngine> Create(IEnumerable<LineDefinition> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        LineDefinition[] configured = [.. lines];
        if (configured.Length == 0)
        {
            return Result.Failure<RatingEngine>(Error.Of(RatingErrors.ConfigInvalid, "The catalog carries no line."));
        }

        foreach (LineDefinition line in configured)
        {
            if (LineCatalogValidator.Validate(line) is { } problem)
            {
                return Result.Failure<RatingEngine>(Error.Of(
                    RatingErrors.ConfigInvalid,
                    $"The catalog of {line.Code} cannot be priced: {problem}"));
            }
        }

        return Result.Success(new RatingEngine(configured));
    }

    /// <summary>The lines the engine prices, in catalog order.</summary>
    public IReadOnlyList<LineDefinition> Lines => _lines;

    /// <summary>
    /// Prices a request: one row per selected coverage, the adjustments of the line, and the totals.
    /// </summary>
    /// <remarks>
    /// The rows follow the coverage order of the catalog and each row lists its factors in the catalog's
    /// factor order, so two runs on one request are byte-identical and two exports are diffable. Nothing
    /// is rounded between the base and the row premium; the row, the tax and the totals are rounded to
    /// cents, once each (docs/rating-model-v1.md §1, §3).
    /// </remarks>
    /// <param name="request">The line, the selections and the objects the exposure counts.</param>
    /// <returns>The snapshot, or the first reason the request cannot be priced.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    public Result<PremiumSnapshot> Rate(RatingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        LineDefinition? line = FindLine(request.LobCode, request.CatalogVersion);
        if (line is null)
        {
            return Fail<PremiumSnapshot>(
                RatingErrors.CatalogUnknown,
                $"No catalog version {request.CatalogVersion} of {request.LobCode} is registered.");
        }

        foreach (CoverageSelection selection in request.Coverages)
        {
            if (line.FindCoverage(selection.CoverageCode) is null)
            {
                return Fail<PremiumSnapshot>(
                    RatingErrors.CoverageUnknown,
                    $"{selection.CoverageCode} is not a coverage of {line.Code} version {line.CatalogVersion}.");
            }
        }

        if (request.Coverages.Count == 0)
        {
            return Fail<PremiumSnapshot>(
                RatingErrors.CoverageRequiredMissing,
                $"The request selects no coverage of {line.Code}.");
        }

        foreach (CoverageDefinition coverage in line.Coverages)
        {
            if (coverage.Mandatory && !Selects(request, coverage.Code))
            {
                return Fail<PremiumSnapshot>(
                    RatingErrors.CoverageRequiredMissing,
                    $"{coverage.Code} is mandatory in {line.Code} and is not selected.");
            }
        }

        if (FirstDeductibleGroupConflict(request) is { } group)
        {
            return Fail<PremiumSnapshot>(
                RatingErrors.DeductibleUnknown,
                $"The deductible group {group} is chosen twice with different deductibles.");
        }

        List<PremiumRow> rows = [];
        foreach (CoverageDefinition coverage in line.Coverages)
        {
            foreach (CoverageSelection selection in request.Coverages)
            {
                if (!string.Equals(selection.CoverageCode, coverage.Code, StringComparison.Ordinal))
                {
                    continue;
                }

                Result<PremiumRow> row = PriceRow(line, coverage, selection, request);
                if (row.IsFailure)
                {
                    return Result.Failure<PremiumSnapshot>(row.Error!);
                }

                rows.Add(row.Value);
            }
        }

        return Result.Success(Compose(line, rows));
    }

    /// <summary>Prices one selected coverage: the exposure, its factors, the two loadings, the rounded row.</summary>
    private static Result<PremiumRow> PriceRow(
        LineDefinition line,
        CoverageDefinition coverage,
        CoverageSelection selection,
        RatingRequest request)
    {
        Result<decimal> limitMultiplier = LimitMultiplier(coverage, selection, request);
        if (limitMultiplier.IsFailure)
        {
            return Result.Failure<PremiumRow>(limitMultiplier.Error!);
        }

        Result<decimal> deductibleMultiplier = DeductibleMultiplier(coverage, selection);
        if (deductibleMultiplier.IsFailure)
        {
            return Result.Failure<PremiumRow>(deductibleMultiplier.Error!);
        }

        List<AppliedFactor> applied = [];
        decimal factorProduct = 1m;
        foreach (FactorDefinition factor in line.Factors)
        {
            if (!factor.Prices(coverage.Code))
            {
                continue;
            }

            if (!selection.FactorValues.TryGetValue(factor.Source, out FactorValue? value))
            {
                return Fail<PremiumRow>(
                    RatingErrors.FactorMissing,
                    $"{coverage.Code} is priced by {factor.Code} and the request has no value for {factor.Source}.");
            }

            FactorBand? band = MatchBand(factor, value);
            if (band is null)
            {
                return Fail<PremiumRow>(
                    RatingErrors.FactorBandUnknown,
                    $"The value of {factor.Source} falls in no single band of {factor.Code}.");
            }

            applied.Add(new AppliedFactor(factor.Code, band.Key, band.Multiplier));
            factorProduct *= band.Multiplier;
        }

        Result<decimal> units = ExposureUnits(coverage.Basis, selection, request);
        if (units.IsFailure)
        {
            return Result.Failure<PremiumRow>(units.Error!);
        }

        Result<decimal> baseAmount = ExposureAmount(coverage, selection, units.Value);
        if (baseAmount.IsFailure)
        {
            return Result.Failure<PremiumRow>(baseAmount.Error!);
        }

        decimal premium = Round(baseAmount.Value * factorProduct * limitMultiplier.Value * deductibleMultiplier.Value);

        return Result.Success(new PremiumRow(
            coverage.Code,
            selection.ObjectId,
            coverage.Rate.Type,
            coverage.Rate.Value,
            units.Value,
            baseAmount.Value,
            applied,
            limitMultiplier.Value,
            deductibleMultiplier.Value,
            premium));
    }

    /// <summary>
    /// The multiplier of the chosen limit set, and the proof that the selection carries every limit entry
    /// the set publishes (docs/rating-model-v1.md §3, step 6).
    /// </summary>
    private static Result<decimal> LimitMultiplier(
        CoverageDefinition coverage,
        CoverageSelection selection,
        RatingRequest request)
    {
        if (coverage.LimitSets.Count == 0)
        {
            return Result.Success(1m);
        }

        LimitSet? limitSet = selection.LimitSetKey is null ? null : coverage.FindLimitSet(selection.LimitSetKey);
        if (limitSet is null)
        {
            return Fail<decimal>(
                RatingErrors.LimitUnknown,
                selection.LimitSetKey is null
                    ? $"{coverage.Code} publishes limit sets and none is selected."
                    : $"{coverage.Code} does not offer the limit set {selection.LimitSetKey}.");
        }

        foreach (LimitEntry entry in limitSet.Limits)
        {
            if (entry.DerivedFrom is { } derivation && !Selects(request, derivation.CoverageCode))
            {
                return Fail<decimal>(
                    RatingErrors.ConfigInvalid,
                    $"{coverage.Code} derives a limit from {derivation.CoverageCode}, which the request does not select.");
            }

            int carried = selection.Limits.Count(limit => limit.Scope == entry.Scope);
            if (carried != 1)
            {
                return Fail<decimal>(
                    RatingErrors.LimitUnknown,
                    $"The limit set {coverage.Code} ({limitSet.Key}) names the scope {entry.Scope}, and the selection carries it {carried} times.");
            }
        }

        return Result.Success(limitSet.Multiplier);
    }

    /// <summary>The multiplier of the chosen deductible, which is one the coverage offers (or 1 where it offers none).</summary>
    private static Result<decimal> DeductibleMultiplier(CoverageDefinition coverage, CoverageSelection selection)
    {
        if (coverage.Deductibles.Count == 0)
        {
            return selection.Deductible is null
                ? Result.Success(1m)
                : Fail<decimal>(RatingErrors.DeductibleUnknown, $"{coverage.Code} offers no deductible.");
        }

        if (selection.Deductible is not { } chosen)
        {
            return Fail<decimal>(
                RatingErrors.DeductibleUnknown,
                $"{coverage.Code} offers deductibles and none is selected.");
        }

        DeductibleOption? option = coverage.Deductibles.FirstOrDefault(candidate =>
            string.Equals(candidate.Group, chosen.Group, StringComparison.Ordinal)
            && candidate.Type == chosen.Type
            && candidate.Amount == chosen.Amount
            && candidate.Basis == chosen.Basis);

        return option is null
            ? Fail<decimal>(
                RatingErrors.DeductibleUnknown,
                $"{coverage.Code} does not offer a {chosen.Type} deductible of {chosen.Amount} per {chosen.Basis}.")
            : Result.Success(option.Multiplier);
    }

    /// <summary>The band of the factor the value falls in, or <see langword="null"/> when it falls in none or in two.</summary>
    private static FactorBand? MatchBand(FactorDefinition factor, FactorValue value)
    {
        if (factor.Kind == FactorKind.Choice)
        {
            return value.Choice is null
                ? null
                : factor.Bands.FirstOrDefault(band => string.Equals(band.Key, value.Choice, StringComparison.Ordinal));
        }

        if (value.Number is not { } number)
        {
            return null;
        }

        FactorBand? match = null;
        foreach (FactorBand band in factor.Bands)
        {
            bool inBand = (band.Min is not { } min || number >= min) && (band.Max is not { } max || number < max);
            if (!inBand)
            {
                continue;
            }

            if (match is not null)
            {
                return null;
            }

            match = band;
        }

        return match;
    }

    /// <summary>
    /// The units of exposure of a coverage: one per vehicle, location, trip or policy, and one per insured
    /// traveller where the basis counts persons (docs/rating-model-v1.md §2).
    /// </summary>
    private static Result<decimal> ExposureUnits(ExposureBasis basis, CoverageSelection selection, RatingRequest request)
    {
        if (basis != ExposureBasis.PerPersonTrip)
        {
            return Result.Success(1m);
        }

        if (selection.ObjectId is not { } objectId
            || request.Objects.FirstOrDefault(insuredObject => insuredObject.ObjectId == objectId) is not Trip trip)
        {
            return Fail<decimal>(
                RatingErrors.ExposureUnknown,
                $"{selection.CoverageCode} counts one unit per traveller and the selection names no trip of the request.");
        }

        return trip.TravellerPartyIds.Count == 0
            ? Fail<decimal>(
                RatingErrors.ExposureUnknown,
                $"{selection.CoverageCode} counts one unit per traveller and the trip carries none.")
            : Result.Success((decimal)trip.TravellerPartyIds.Count);
    }

    /// <summary>
    /// The rate applied to the exposure. A rate of money is applied to the units; a per-mille or a
    /// percentage rate is applied to the insured value the policy resolved for this coverage
    /// (docs/rating-model-v1.md §1, §2).
    /// </summary>
    private static Result<decimal> ExposureAmount(CoverageDefinition coverage, CoverageSelection selection, decimal units)
    {
        switch (coverage.Rate.Type)
        {
            case RateType.Flat:
                return Result.Success(coverage.Rate.Value * units);

            case RateType.PerMille:
            case RateType.PercentOfExposure:
                if (InsuredValue(selection) is not { } amount)
                {
                    return Fail<decimal>(
                        RatingErrors.ExposureUnknown,
                        $"The rate of {coverage.Code} is applied to an insured amount, which the selection does not carry.");
                }

                return Result.Success(coverage.Rate.Type == RateType.PerMille
                    ? coverage.Rate.Value * amount / 1000m
                    : coverage.Rate.Value * amount / 100m);

            default:
                return Fail<decimal>(
                    RatingErrors.ConfigInvalid,
                    $"The rate of {coverage.Code} is applied in a way the engine does not price.");
        }
    }

    /// <summary>The insured value of a selection: the amount the policy resolved for its insured-value limit.</summary>
    private static decimal? InsuredValue(CoverageSelection selection)
    {
        decimal? amount = selection.Limits.FirstOrDefault(limit => limit.Scope == LimitScope.SumInsured)?.Amount;

        return amount is > 0m ? amount : null;
    }

    /// <summary>The minimum premium, the fees and the tax, and the snapshot that records them.</summary>
    private static PremiumSnapshot Compose(LineDefinition line, IReadOnlyList<PremiumRow> rows)
    {
        decimal rowTotal = rows.Sum(row => row.Premium);
        bool minimumApplied = rowTotal < line.MinimumPremium;

        List<Adjustment> adjustments = [];
        if (minimumApplied)
        {
            adjustments.Add(new Adjustment(
                MinimumAdjustmentCode,
                MinimumAdjustmentLabel,
                AdjustmentKind.Minimum,
                line.MinimumPremium - rowTotal));
        }

        foreach (FeeDefinition fee in line.Fees)
        {
            adjustments.Add(new Adjustment(fee.Code, fee.Label, AdjustmentKind.Fee, fee.Amount));
        }

        decimal net = rowTotal < line.MinimumPremium ? line.MinimumPremium : rowTotal;
        decimal fees = line.Fees.Sum(fee => fee.Amount);
        decimal tax = Round((net + fees) * line.TaxRate);
        decimal total = net + fees + tax;

        return new PremiumSnapshot(
            SnapshotId(line, rows, adjustments, net, fees, tax, total),
            Version,
            rows,
            adjustments,
            net,
            fees,
            line.TaxRate,
            tax,
            total,
            minimumApplied);
    }

    /// <summary>
    /// The identity of a snapshot, derived from what it records: the same catalog version and the same
    /// request produce the same premium and therefore the same identity, so a re-rate is comparable and an
    /// export is diffable (docs/rating-model-v1.md §3, §5).
    /// </summary>
    private static Guid SnapshotId(
        LineDefinition line,
        IReadOnlyList<PremiumRow> rows,
        IReadOnlyList<Adjustment> adjustments,
        decimal net,
        decimal fees,
        decimal tax,
        decimal total)
    {
        StringBuilder content = new();
        Append(content, Version);
        Append(content, line.Code);
        Append(content, line.CatalogVersion.ToString(CultureInfo.InvariantCulture));
        Append(content, line.Currency);

        foreach (PremiumRow row in rows)
        {
            Append(content, row.CoverageCode);
            Append(content, row.ObjectId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty);
            Append(content, row.RateType.ToString());
            Append(content, Number(row.RateValue));
            Append(content, Number(row.ExposureUnits));
            Append(content, Number(row.Base));

            foreach (AppliedFactor factor in row.FactorsApplied)
            {
                Append(content, factor.Code);
                Append(content, factor.BandKey);
                Append(content, Number(factor.Multiplier));
            }

            Append(content, Number(row.LimitMultiplier));
            Append(content, Number(row.DeductibleMultiplier));
            Append(content, Number(row.Premium));
        }

        foreach (Adjustment adjustment in adjustments)
        {
            Append(content, adjustment.Code);
            Append(content, adjustment.Kind.ToString());
            Append(content, Number(adjustment.Amount));
        }

        Append(content, Number(line.TaxRate));
        Append(content, Number(net));
        Append(content, Number(fees));
        Append(content, Number(tax));
        Append(content, Number(total));

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(content.ToString()));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static void Append(StringBuilder content, string value)
    {
        content.Append(value);
        content.Append('\n');
    }

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static string? FirstDeductibleGroupConflict(RatingRequest request)
    {
        Dictionary<string, Deductible> chosen = new(StringComparer.Ordinal);

        foreach (CoverageSelection selection in request.Coverages)
        {
            if (selection.Deductible is not { Group: { } group } deductible)
            {
                continue;
            }

            if (!chosen.TryGetValue(group, out Deductible? first))
            {
                chosen[group] = deductible;
                continue;
            }

            if (first.Type != deductible.Type || first.Amount != deductible.Amount || first.Basis != deductible.Basis)
            {
                return group;
            }
        }

        return null;
    }

    private static bool Selects(RatingRequest request, string coverageCode) =>
        request.Coverages.Any(selection => string.Equals(selection.CoverageCode, coverageCode, StringComparison.Ordinal));

    private LineDefinition? FindLine(string lobCode, int catalogVersion) =>
        _lines.FirstOrDefault(line => string.Equals(line.Code, lobCode, StringComparison.Ordinal)
            && line.CatalogVersion == catalogVersion);

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static Result<T> Fail<T>(string code, string message) =>
        Result.Failure<T>(Error.Of(code, message));
}
