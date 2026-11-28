using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>What a finding of the policy rules does to the policy.</summary>
public enum ValidationLevel
{
    /// <summary>The policy cannot move to the next status until the finding is resolved.</summary>
    Block = 0,

    /// <summary>The finding is reported and does not stop the policy; a person decides.</summary>
    Warn = 1,

    /// <summary>The policy stays a quote and goes to manual review; it is not bound automatically.</summary>
    Refer = 2,
}

/// <summary>
/// One finding of <see cref="PolicyValidator"/>: a stable code, what it does to the policy, and the part
/// of the policy it is about.
/// </summary>
/// <remarks>
/// There is no prose in a finding. The user interface shows the text its resource for
/// <paramref name="Code"/> provides and passes <paramref name="Subject"/> as the argument of that text, so
/// a code and a detail are enough to say what is wrong in the language of the reader
/// (ARCHITECTURE.md §4.13, §4.14).
/// </remarks>
/// <param name="Code">The rule code, for example <see cref="PolicyRuleCodes.NamedInsuredCount"/>.</param>
/// <param name="Level">What the finding does to the policy.</param>
/// <param name="Subject">The part of the policy the finding is about: a code, a field, an amount.</param>
/// <param name="SubjectId">The identity of the entity the finding is about, where it has one.</param>
public sealed record PolicyIssue(ErrorCode Code, ValidationLevel Level, string? Subject = null, Guid? SubjectId = null)
{
    /// <inheritdoc />
    public override string ToString() => Subject is null ? $"{Code} ({Level})" : $"{Code} ({Level}): {Subject}";
}

/// <summary>
/// The verdict of <see cref="PolicyValidator"/> on a draft at a status: every finding, and what the
/// findings add up to.
/// </summary>
/// <remarks>
/// A draft may advance when nothing blocks it and nothing refers it: a warning is a finding a person reads,
/// not a wall. The report is a value of one validation — it is not stored, because the draft and the
/// catalog decide it and a stale verdict is worse than none.
/// </remarks>
public sealed class PolicyValidationReport
{
    /// <summary>Creates a report from its findings, in the order the rules produced them.</summary>
    /// <param name="issues">The findings.</param>
    /// <exception cref="ArgumentNullException">The findings are null.</exception>
    public PolicyValidationReport(IReadOnlyList<PolicyIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        Issues = [.. issues];
        Blocking = [.. issues.Where(issue => issue.Level == ValidationLevel.Block)];
        Referrals = [.. issues.Where(issue => issue.Level == ValidationLevel.Refer)];
        Warnings = [.. issues.Where(issue => issue.Level == ValidationLevel.Warn)];
    }

    /// <summary>Every finding, in the order the rules produced them.</summary>
    public IReadOnlyList<PolicyIssue> Issues { get; }

    /// <summary>The findings that stop the policy.</summary>
    public IReadOnlyList<PolicyIssue> Blocking { get; }

    /// <summary>The findings that send the policy to manual review.</summary>
    public IReadOnlyList<PolicyIssue> Referrals { get; }

    /// <summary>The findings a person reads and decides on.</summary>
    public IReadOnlyList<PolicyIssue> Warnings { get; }

    /// <summary>Whether an underwriting referral is open: the policy stays a quote while it is.</summary>
    public bool IsReferred => Referrals.Count > 0;

    /// <summary>Whether the draft satisfies every rule of the status it was validated for.</summary>
    public bool IsValid => Blocking.Count == 0 && Referrals.Count == 0;
}
