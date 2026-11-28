using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Lines;

/// <summary>
/// One line of business as data: the subject it insures, the coverages with their rates, limit sets and
/// deductible options, the factors, the questions, and the money the policy total needs
/// (ARCHITECTURE.md §5.1, docs/rating-model-v1.md §4).
/// </summary>
/// <remarks>
/// The core knows the shape of a line, not the lines themselves: adding a line is a new instance of this
/// record, its translations, and its tests, and nothing in the engine or the wizard changes. The
/// <see cref="CatalogVersion"/> is immutable once a policy exists against it — a tariff change is a new
/// version, and a policy records the version that priced it.
/// </remarks>
public sealed record LineDefinition
{
    /// <summary>The code of the line, for example <c>LOB_AUTO</c>.</summary>
    public required string Code { get; init; }

    /// <summary>The name of the line in the language of the catalog.</summary>
    public required string Name { get; init; }

    /// <summary>The kind of subject the line insures; a policy of the line has objects of this type only.</summary>
    public required InsuredObjectType SubjectType { get; init; }

    /// <summary>The currency of the line; a policy has one currency and it is this one.</summary>
    public required string Currency { get; init; }

    /// <summary>The version of the catalog; a policy records the version it was priced with.</summary>
    public int CatalogVersion { get; init; } = 1;

    /// <summary>The coverages of the line, in catalog order.</summary>
    public IReadOnlyList<CoverageDefinition> Coverages { get; init; } = [];

    /// <summary>The choices between combinations of coverages the line offers.</summary>
    public IReadOnlyList<CoverageRequirement> Requirements { get; init; } = [];

    /// <summary>The rating factors of the line, in catalog order.</summary>
    public IReadOnlyList<FactorDefinition> Factors { get; init; } = [];

    /// <summary>The underwriting questions of the line, in catalog order.</summary>
    public IReadOnlyList<QuestionDefinition> Questions { get; init; } = [];

    /// <summary>
    /// The coverages the line requires when a vehicle is leased or financed, in addition to the
    /// mortgagee or loss payee the policy then needs (docs/policy-document.md §4).
    /// </summary>
    public IReadOnlyList<string> RequiredWhenFinanced { get; init; } = [];

    /// <summary>The minimum premium of the line, applied as its own adjustment line.</summary>
    public decimal MinimumPremium { get; init; }

    /// <summary>The fees of the line, applied as adjustment lines.</summary>
    public IReadOnlyList<FeeDefinition> Fees { get; init; } = [];

    /// <summary>The tax rate applied to the net premium and the fees.</summary>
    public decimal TaxRate { get; init; }

    /// <summary>The coverage with the given code, or <see langword="null"/> if the line does not offer it.</summary>
    public CoverageDefinition? FindCoverage(string code) =>
        Coverages.FirstOrDefault(coverage => string.Equals(coverage.Code, code, StringComparison.Ordinal));

    /// <summary>The question with the given code, or <see langword="null"/> if the line does not ask it.</summary>
    public QuestionDefinition? FindQuestion(string code) =>
        Questions.FirstOrDefault(question => string.Equals(question.Code, code, StringComparison.Ordinal));
}
