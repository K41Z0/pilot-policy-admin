namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>The policy form of a homeowners policy (docs/policy-schema-v1.json, policyFormCode).</summary>
/// <remarks>
/// The form decides which perils are covered: HO-2 names them, HO-3 and HO-5 cover everything except
/// what they exclude. The value is a fact of the form the insured bought, not something the line derives.
/// </remarks>
public enum PolicyForm
{
    /// <summary>The broad named-perils form.</summary>
    Ho2 = 0,

    /// <summary>The special all-risk form.</summary>
    Ho3 = 1,

    /// <summary>The comprehensive form.</summary>
    Ho5 = 2,
}
