using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;
using MockLineCatalog = PilotPolicyAdmin.Infrastructure.Mock.LineCatalog.LineCatalog;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>The rules of the answers: the question, its version, the type and the value, and what an answer does.</summary>
[TestClass]
public sealed class PolicyValidatorAnswerTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    [TestMethod]
    public void Validate_AnAnswerToAQuestionTheLineDoesNotAsk_ReportsTheQuestion()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetAnswer(
            new UnderwritingAnswer
            {
                QuestionCode = "Q_AUTO_UNKNOWN",
                QuestionVersion = 1,
                Value = new TextValue("X"),
                AnsweredAt = TestDrafts.Later,
            },
            TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("Q_AUTO_UNKNOWN", report.ShouldReport(PolicyRuleCodes.QuestionUnknown).Subject);
    }

    [TestMethod]
    public void Validate_AnAnswerToAnotherVersionOfTheQuestion_ReportsTheVersion()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetAnswer(
            new UnderwritingAnswer
            {
                QuestionCode = "Q_AUTO_ANNUAL_MILEAGE",
                QuestionVersion = 2,
                Value = new NumberValue(15000m),
                AnsweredAt = TestDrafts.Later,
            },
            TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.AnswerStaleVersion);
    }

    [TestMethod]
    public void Validate_AValueOfTheWrongType_ReportsTheType()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_ANNUAL_MILEAGE", new TextValue("15000")).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.AnswerTypeMismatch);
    }

    [TestMethod]
    public void Validate_AnOptionTheQuestionDoesNotPublish_ReportsTheOption()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_USAGE", new TextValue("SPORT")).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.AnswerOptionUnknown);
    }

    [TestMethod]
    public void Validate_AFractionalAnswerToAWholeNumberQuestion_ReportsTheValue()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_ANNUAL_MILEAGE", new NumberValue(1500.5m)).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.AnswerValueInvalid);
    }

    [TestMethod]
    public void Validate_APartyReferenceThatIsNotAPartyOfTheDraft_ReportsTheParty()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_PRIMARY_DRIVER", new PartyReferenceValue(TestDrafts.CoDriverId)).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Bound);

        report.ShouldReport(PolicyRuleCodes.AnswerPartyUnknown);
    }

    [TestMethod]
    public void Validate_ARequiredQuestionWithoutAnAnswer_ReportsTheQuestion()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.RemoveAnswer("Q_AUTO_ANNUAL_MILEAGE", objectId: null, partyId: null, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("Q_AUTO_ANNUAL_MILEAGE", report.ShouldReport(PolicyRuleCodes.AnswerMissing).Subject);
    }

    [TestMethod]
    public void Validate_AQuestionThatIsNotShown_IsNotRequired()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_USAGE", new TextValue("PLEASURE")).ShouldSucceed();
        policy.RemoveAnswer("Q_AUTO_COMMUTE_KM", objectId: null, partyId: null, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldNotReport(PolicyRuleCodes.AnswerMissing);
    }

    [TestMethod]
    public void Validate_AQuestionRequiredAtBind_IsNotRequiredAtQuote()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        PolicyValidationReport atQuote = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);
        PolicyValidationReport atBind = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Bound);

        atQuote.ShouldNotReport(PolicyRuleCodes.AnswerMissing);
        Assert.AreEqual("Q_AUTO_OWNERSHIP", atBind.ShouldReport(PolicyRuleCodes.AnswerMissing).Subject);
    }

    [TestMethod]
    public void Validate_AnAnswerWithAReferEffect_ReportsAReferralWithItsReason()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_USAGE", new TextValue("BUSINESS")).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        PolicyIssue referral = report.ShouldReport("underwriting.commercial_use");
        Assert.AreEqual(ValidationLevel.Refer, referral.Level);
        Assert.AreEqual("Q_AUTO_USAGE", referral.Subject);
        Assert.IsTrue(report.IsReferred);
        Assert.IsFalse(report.IsValid);
        Assert.IsEmpty(report.Blocking);
    }

    [TestMethod]
    public void Validate_AReferral_KeepsThePolicyFromBeingBound()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_USAGE", new TextValue("BUSINESS")).ShouldSucceed();

        Result result = policy.Bind(AutoLine, "AUTO-2026-000417", TestDrafts.BindMoment);

        Assert.AreEqual("underwriting.commercial_use", result.ShouldFail().Code.Value);
        Assert.AreEqual(PolicyStatus.Quote, policy.Status);
    }

    [TestMethod]
    public void Validate_AThresholdOfAReferEffect_RefersAtTheThresholdAndAbove()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_PRIOR_LOSSES", new NumberValue(2m)).ShouldSucceed();
        PolicyValidationReport below = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        policy.Answer(AutoLine, "Q_AUTO_PRIOR_LOSSES", new NumberValue(3m)).ShouldSucceed();
        PolicyValidationReport atThreshold = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        below.ShouldNotReport("underwriting.loss_history");
        Assert.AreEqual(ValidationLevel.Refer, atThreshold.ShouldReport("underwriting.loss_history").Level);
    }

    [TestMethod]
    public void Validate_AnAnswerWithADeclineEffect_BlocksThePolicyWithItsReason()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_BUSINESS_USE", new BooleanValue(true)).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        PolicyIssue decline = report.ShouldReport("underwriting.business_use");
        Assert.AreEqual(ValidationLevel.Block, decline.Level);
        Assert.AreEqual("Q_AUTO_BUSINESS_USE", decline.Subject);
    }

    [TestMethod]
    public void Validate_AnAnswerThatRequiresACoverageWithoutIt_ReportsTheCoverage()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        policy.Answer(AutoLine, "Q_AUTO_OWNERSHIP", new TextValue("LEASED")).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("AUTO_COLL", report.ShouldReport(PolicyRuleCodes.RequiredCoverageMissing).Subject);
    }

    [TestMethod]
    public void Validate_AnAnswerThatRequiresACoverageTheDraftCarries_HasNoFindings()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        policy.SetCoverage(TestDrafts.Collision(AutoLine), TestDrafts.Later).ShouldSucceed();
        policy.Answer(AutoLine, "Q_AUTO_OWNERSHIP", new TextValue("LEASED")).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldNotReport(PolicyRuleCodes.RequiredCoverageMissing);
    }

    [TestMethod]
    public void Validate_AnAnswerAboutAnObjectThatIsNotInTheDraft_ReportsTheObject()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetAnswer(
            new UnderwritingAnswer
            {
                QuestionCode = "Q_AUTO_ANNUAL_MILEAGE",
                QuestionVersion = 1,
                ObjectId = TestDrafts.SecondVehicleId,
                Value = new NumberValue(15000m),
                AnsweredAt = TestDrafts.Later,
            },
            TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.AnswerObjectUnknown);
    }

    [TestMethod]
    public void Validate_AnEmptyListOfParties_IsAnAnswerAndNotAGap()
    {
        LineDefinition line = new MockLineCatalog().Lines.Single(candidate =>
            string.Equals(candidate.Code, "LOB_AUTO", StringComparison.Ordinal));
        Policy policy = TestDrafts.AutoQuote(line);
        policy.SetAnswer(
            new UnderwritingAnswer
            {
                QuestionCode = "Q_AUTO_HOUSEHOLD_DRIVERS",
                QuestionVersion = 1,
                Value = new PartyListValue([]),
                AnsweredAt = TestDrafts.Later,
            },
            TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, line, PolicyStatus.Quote);

        report.ShouldNotReport(PolicyRuleCodes.AnswerValueInvalid);
    }
}
