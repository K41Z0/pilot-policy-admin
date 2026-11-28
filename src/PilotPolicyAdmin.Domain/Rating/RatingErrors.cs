namespace PilotPolicyAdmin.Domain.Rating;

/// <summary>
/// The stable codes the rating engine fails with, in the shape <c>area.code</c> a caller branches on and
/// the user interface translates (ARCHITECTURE.md §4.14). The list is docs/rating-model-v1.md §8.
/// </summary>
/// <remarks>
/// The codes are public because they are part of the contract: a resource key of the user interface is
/// this code, and a failure of a quote is reported by it. The policy rules have codes of their own
/// (<see cref="Policies.PolicyRuleCodes"/>); the engine refuses a selection it cannot price and says
/// nothing about what a policy is allowed to contain.
/// </remarks>
public static class RatingErrors
{
    /// <summary>No line with this line code and catalog version is registered.</summary>
    public const string CatalogUnknown = "rating.catalog_unknown";

    /// <summary>A selected coverage is not in the catalog version.</summary>
    public const string CoverageUnknown = "rating.coverage_unknown";

    /// <summary>A coverage the catalog marks mandatory is not selected.</summary>
    public const string CoverageRequiredMissing = "rating.coverage_required_missing";

    /// <summary>The basis names an amount the request does not carry, or the exposure is zero.</summary>
    public const string ExposureUnknown = "rating.exposure_unknown";

    /// <summary>The request has no value for a factor that prices a selected coverage.</summary>
    public const string FactorMissing = "rating.factor_missing";

    /// <summary>The value of a factor falls in no band, or in more than one.</summary>
    public const string FactorBandUnknown = "rating.factor_band_unknown";

    /// <summary>The limit set is not offered by the coverage, or one of its entries is missing.</summary>
    public const string LimitUnknown = "rating.limit_unknown";

    /// <summary>The deductible option is not offered by the coverage, or a group is chosen twice differently.</summary>
    public const string DeductibleUnknown = "rating.deductible_unknown";

    /// <summary>The catalog itself is broken: a multiplier not above zero, a band gap or overlap, a negative amount.</summary>
    public const string ConfigInvalid = "rating.config_invalid";
}
