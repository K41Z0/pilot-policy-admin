using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Domain.Tests.TestData;

/// <summary>Assertions of the domain tests, so a failing test says what it expected and what it got.</summary>
internal static class DomainAssertions
{
    /// <summary>The value of a successful result; the test fails with the error otherwise.</summary>
    internal static T ShouldSucceed<T>(this Result<T> result)
    {
        Assert.IsTrue(result.IsSuccess, $"Expected a success, got: {result.Error}");
        return result.Value;
    }

    /// <summary>A successful result without a value.</summary>
    internal static void ShouldSucceed(this Result result) =>
        Assert.IsTrue(result.IsSuccess, $"Expected a success, got: {result.Error}");

    /// <summary>The error of a failed result; the test fails with the given expectation otherwise.</summary>
    internal static Error ShouldFail(this Result result)
    {
        Assert.IsTrue(result.IsFailure, "Expected a failure, got a success.");
        return result.Error ?? throw new InvalidOperationException("A failed result carries an error.");
    }

    /// <summary>The error of a failed result that produces a value.</summary>
    internal static Error ShouldFail<T>(this Result<T> result)
    {
        Assert.IsTrue(result.IsFailure, "Expected a failure, got a success.");
        return result.Error ?? throw new InvalidOperationException("A failed result carries an error.");
    }

    /// <summary>The one finding with the given code; the test fails with every finding otherwise.</summary>
    internal static PolicyIssue ShouldReport(this PolicyValidationReport report, string code)
    {
        PolicyIssue? issue = report.Issues
            .FirstOrDefault(finding => string.Equals(finding.Code.Value, code, StringComparison.Ordinal));
        Assert.IsNotNull(issue, $"Expected the finding '{code}'. Reported: {Describe(report)}");
        return issue;
    }

    /// <summary>The finding with the given code is not in the report.</summary>
    internal static void ShouldNotReport(this PolicyValidationReport report, string code)
    {
        bool reported = report.Issues
            .Any(finding => string.Equals(finding.Code.Value, code, StringComparison.Ordinal));
        Assert.IsFalse(reported, $"The finding '{code}' was not expected. Reported: {Describe(report)}");
    }

    /// <summary>The report has no finding at all, of any level.</summary>
    internal static void ShouldHaveNoFindings(this PolicyValidationReport report) =>
        Assert.IsEmpty(report.Issues, $"Expected no finding. Reported: {Describe(report)}");

    /// <summary>The draft satisfies every rule: nothing blocks it and nothing refers it.</summary>
    internal static void ShouldBeValid(this PolicyValidationReport report) =>
        Assert.IsTrue(report.IsValid, $"Expected a valid draft. Reported: {Describe(report)}");

    /// <summary>Replaces the limits of a coverage of the draft.</summary>
    internal static void SetLimits(this Policy policy, Guid coverageId, params Limit[] limits)
    {
        Coverage coverage = policy.FindCoverage(coverageId)
            ?? throw new InvalidOperationException($"The draft has no coverage {coverageId}.");
        policy.SetCoverage(coverage with { Limits = limits }, TestDrafts.Later).ShouldSucceed();
    }

    /// <summary>Replaces the deductibles of a coverage of the draft.</summary>
    internal static void SetDeductibles(this Policy policy, Guid coverageId, params Deductible[] deductibles)
    {
        Coverage coverage = policy.FindCoverage(coverageId)
            ?? throw new InvalidOperationException($"The draft has no coverage {coverageId}.");
        policy.SetCoverage(coverage with { Deductibles = deductibles }, TestDrafts.Later).ShouldSucceed();
    }

    /// <summary>Answers a question of the line.</summary>
    internal static Result Answer(
        this Policy policy,
        LineDefinition line,
        string questionCode,
        UnderwritingValue value,
        Guid? objectId = null,
        Guid? partyId = null)
    {
        QuestionDefinition question = line.FindQuestion(questionCode)
            ?? throw new InvalidOperationException($"The test line does not ask {questionCode}.");

        return policy.SetAnswer(
            new UnderwritingAnswer
            {
                QuestionCode = question.Code,
                QuestionVersion = question.Version,
                ObjectId = objectId,
                PartyId = partyId,
                Value = value,
                AnsweredAt = TestDrafts.Later,
            },
            TestDrafts.Later);
    }

    private static string Describe(PolicyValidationReport report) =>
        report.Issues.Count == 0
            ? "nothing"
            : string.Join(", ", report.Issues.Select(finding => $"{finding.Code} ({finding.Level})"));
}
