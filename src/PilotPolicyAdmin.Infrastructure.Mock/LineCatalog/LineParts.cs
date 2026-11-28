using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Infrastructure.Mock.LineCatalog;

/// <summary>
/// The vocabulary the lines of the catalog are written in: a limit set, a deductible option, a factor and
/// the effect of an answer (docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// A line is data, so its file should read as the tariff table it is, not as a tree of constructors. Each
/// member here names one thing the catalog publishes and returns it, so a line states a limit of "100 000
/// per person, multiplier 1.00" once and the shape of a limit set lives in one place. The members are pure
/// construction: a multiplier is still validated by <see cref="PilotPolicyAdmin.Domain.Rating.RatingEngine"/>
/// when the catalog loads, never here.
/// </remarks>
internal static class LineParts
{
    /// <summary>A split limit: the amount for one person and the amount for one accident.</summary>
    internal static LimitSet Split(string key, string label, decimal perPerson, decimal perAccident, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerPerson, perPerson), new LimitEntry(LimitScope.PerAccident, perAccident)], multiplier);

    /// <summary>A limit per injured person.</summary>
    internal static LimitSet Person(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerPerson, amount)], multiplier);

    /// <summary>A limit per accident.</summary>
    internal static LimitSet Accident(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerAccident, amount)], multiplier);

    /// <summary>A limit per occurrence of the insured event.</summary>
    internal static LimitSet Occurrence(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerOccurrence, amount)], multiplier);

    /// <summary>A limit per day of the covered event.</summary>
    internal static LimitSet Day(string key, string label, decimal amount, decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.PerDay, amount)], multiplier);

    /// <summary>
    /// A limit set whose only limit is the insured value of the object; the catalog publishes zero and the
    /// object supplies the amount.
    /// </summary>
    internal static LimitSet InsuredValue(string key, string label) =>
        new(key, label, [new LimitEntry(LimitScope.SumInsured, 0m)], 1.0000m);

    /// <summary>
    /// A limit set whose amount is a percentage of another coverage of the line: coverage B of a
    /// homeowners policy is ten per cent of the dwelling. The catalog publishes the percentage, the policy
    /// resolves the money (<see cref="PilotPolicyAdmin.Domain.Policies.Policy.ResolveLimits"/>).
    /// </summary>
    internal static LimitSet DerivedValue(
        string key,
        string label,
        string baseCoverageCode,
        decimal percent,
        decimal multiplier) =>
        new(key, label, [new LimitEntry(LimitScope.SumInsured, 0m, new DerivedFrom(baseCoverageCode, percent))], multiplier);

    /// <summary>A deductible in money, per claim.</summary>
    internal static DeductibleOption FixedDeductible(decimal amount, decimal multiplier) =>
        new(null, DeductibleType.Fixed, amount, DeductibleBasis.PerClaim, multiplier);

    /// <summary>A deductible in money that belongs to a group chosen once for the whole policy.</summary>
    internal static DeductibleOption GroupedDeductible(string group, decimal amount, decimal multiplier) =>
        new(group, DeductibleType.Fixed, amount, DeductibleBasis.PerClaim, multiplier);

    /// <summary>A deductible as a percentage of the loss, per claim.</summary>
    internal static DeductibleOption PercentDeductible(decimal percent, decimal multiplier) =>
        new(null, DeductibleType.Percent, percent, DeductibleBasis.PerClaim, multiplier);

    /// <summary>A waiting period in whole days before the cover responds, per event.</summary>
    internal static DeductibleOption WaitingDaysDeductible(decimal days, decimal multiplier) =>
        new(null, DeductibleType.WaitingDays, days, DeductibleBasis.PerEvent, multiplier);

    /// <summary>A factor of named values, one band per answer of its source.</summary>
    internal static FactorDefinition Choice(
        string code,
        string label,
        string source,
        IReadOnlyList<string> appliesTo,
        params (string Key, string Label, decimal Multiplier)[] bands) => new()
        {
            Code = code,
            Label = label,
            Kind = FactorKind.Choice,
            Source = source,
            AppliesTo = appliesTo,
            Bands = [.. bands.Select(band => new FactorBand(band.Key, band.Label, null, null, band.Multiplier))],
        };

    /// <summary>
    /// A factor of numeric bands. The bands are half-open, <c>[Min, Max)</c>, and the loader refuses a line
    /// whose bands leave a gap or overlap (docs/rating-model-v1.md §4).
    /// </summary>
    internal static FactorDefinition Range(
        string code,
        string label,
        string source,
        IReadOnlyList<string> appliesTo,
        params (string Key, string Label, decimal? Min, decimal? Max, decimal Multiplier)[] bands) => new()
        {
            Code = code,
            Label = label,
            Kind = FactorKind.Range,
            Source = source,
            AppliesTo = appliesTo,
            Bands = [.. bands.Select(band => new FactorBand(band.Key, band.Label, band.Min, band.Max, band.Multiplier))],
        };

    /// <summary>The answer turns the factor of the line on.</summary>
    internal static QuestionEffect FactorEffect(string factorCode) => new()
    {
        Kind = QuestionEffectKind.Factor,
        Target = factorCode,
    };

    /// <summary>The answer sends the policy to manual review, with the reason the catalog gives it.</summary>
    internal static QuestionEffect Refer(string? answerKey, string reason) => new()
    {
        Kind = QuestionEffectKind.Refer,
        AnswerKey = answerKey,
        Reason = ErrorCode.Create(reason),
    };

    /// <summary>The answer of at least the threshold sends the policy to manual review.</summary>
    internal static QuestionEffect ReferFrom(decimal minimumValue, string reason) => new()
    {
        Kind = QuestionEffectKind.Refer,
        MinimumValue = minimumValue,
        Reason = ErrorCode.Create(reason),
    };

    /// <summary>The answer declines the risk, with the reason the catalog gives it.</summary>
    internal static QuestionEffect Refuse(string? answerKey, string reason) => new()
    {
        Kind = QuestionEffectKind.Decline,
        AnswerKey = answerKey,
        Reason = ErrorCode.Create(reason),
    };

    /// <summary>The answer of at least the threshold declines the risk.</summary>
    internal static QuestionEffect RefuseFrom(decimal minimumValue, string reason) => new()
    {
        Kind = QuestionEffectKind.Decline,
        MinimumValue = minimumValue,
        Reason = ErrorCode.Create(reason),
    };

    /// <summary>The answer requires the coverage, on the subject it names.</summary>
    internal static QuestionEffect Require(string coverageCode, string? answerKey) => new()
    {
        Kind = QuestionEffectKind.RequireCoverage,
        AnswerKey = answerKey,
        Target = coverageCode,
    };
}
