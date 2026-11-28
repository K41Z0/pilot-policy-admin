using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

[TestClass]
public sealed class PolicyLifecycleTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    [TestMethod]
    public void Create_ValidIdentity_IsAQuote()
    {
        Policy policy = TestDrafts.Create(AutoLine, TestDrafts.EffectiveDate, TestDrafts.ExpirationDate);

        Assert.AreEqual(PolicyStatus.Quote, policy.Status);
        Assert.AreEqual("Q-AUTO-2026-000417", policy.QuoteNumber);
        Assert.IsNull(policy.PolicyNumber);
        Assert.IsNull(policy.BoundAt);
        Assert.IsNull(policy.IssuedAt);
        Assert.AreEqual(TestDrafts.Created, policy.CreatedAt);
        Assert.AreEqual(TestDrafts.Created, policy.UpdatedAt);
        Assert.IsEmpty(policy.Parties);
        Assert.IsEmpty(policy.Objects);
        Assert.IsEmpty(policy.Coverages);
        Assert.IsEmpty(policy.Answers);
    }

    [TestMethod]
    public void Create_EmptyId_Fails()
    {
        Result<Policy> result = Policy.Create(
            Guid.Empty,
            "LOB_AUTO",
            1,
            "Q-AUTO-2026-000417",
            TestDrafts.QuoteDate,
            TestDrafts.EffectiveDate,
            TestDrafts.ExpirationDate,
            "LV",
            "EUR",
            TestDrafts.Created);

        Assert.AreEqual(PolicyRuleCodes.IdentityInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Create_LineCodeWithoutItsPrefix_Fails()
    {
        Result<Policy> result = Policy.Create(
            TestDrafts.PolicyId,
            "AUTO",
            1,
            "Q-AUTO-2026-000417",
            TestDrafts.QuoteDate,
            TestDrafts.EffectiveDate,
            TestDrafts.ExpirationDate,
            "LV",
            "EUR",
            TestDrafts.Created);

        Assert.AreEqual(PolicyRuleCodes.LineCodeInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Create_QuoteNumberOfAnotherYear_Fails()
    {
        Result<Policy> result = Policy.Create(
            TestDrafts.PolicyId,
            "LOB_AUTO",
            1,
            "Q-AUTO-2025-000417",
            TestDrafts.QuoteDate,
            TestDrafts.EffectiveDate,
            TestDrafts.ExpirationDate,
            "LV",
            "EUR",
            TestDrafts.Created);

        Assert.AreEqual(PolicyRuleCodes.QuoteNumberInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Create_CurrencyThatIsNotACode_Fails()
    {
        Result<Policy> result = Policy.Create(
            TestDrafts.PolicyId,
            "LOB_AUTO",
            1,
            "Q-AUTO-2026-000417",
            TestDrafts.QuoteDate,
            TestDrafts.EffectiveDate,
            TestDrafts.ExpirationDate,
            "LV",
            "euro",
            TestDrafts.Created);

        Assert.AreEqual(PolicyRuleCodes.CurrencyInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Bind_AValidDraft_AssignsTheNumberAndTheMoment()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);

        policy.Bind(AutoLine, "AUTO-2026-000417", TestDrafts.BindMoment).ShouldSucceed();

        Assert.AreEqual(PolicyStatus.Bound, policy.Status);
        Assert.AreEqual("AUTO-2026-000417", policy.PolicyNumber);
        Assert.AreEqual(TestDrafts.BindMoment, policy.BoundAt);
        Assert.AreEqual(TestDrafts.BindMoment, policy.UpdatedAt);
        Assert.IsNull(policy.IssuedAt);
    }

    [TestMethod]
    public void Bind_ADraftThatBreaksARule_FailsWithThatRule()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);
        policy.RemoveParty(TestDrafts.NamedInsuredId, TestDrafts.Later).ShouldSucceed();

        Result result = policy.Bind(AutoLine, "AUTO-2026-000417", TestDrafts.BindMoment);

        Assert.AreEqual(PolicyRuleCodes.PartyMissing, result.ShouldFail().Code.Value);
        Assert.AreEqual(PolicyStatus.Quote, policy.Status);
    }

    [TestMethod]
    public void Bind_WithTheNumberOfAnotherLine_Fails()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);

        Result result = policy.Bind(AutoLine, "PROPERTY-2026-000417", TestDrafts.BindMoment);

        Assert.AreEqual(PolicyRuleCodes.PolicyNumberInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Bind_WithTheYearBeforeTheBind_Fails()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);

        Result result = policy.Bind(AutoLine, "AUTO-2025-000417", TestDrafts.BindMoment);

        Assert.AreEqual(PolicyRuleCodes.PolicyNumberInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Bind_EarlierThanTheLastChange_Fails()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);

        Result result = policy.Bind(AutoLine, "AUTO-2026-000417", TestDrafts.Created);

        Assert.AreEqual(PolicyRuleCodes.MomentInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Bind_ATwiceBoundPolicy_Fails()
    {
        Policy policy = TestDrafts.Bound(AutoLine);

        Result result = policy.Bind(AutoLine, "AUTO-2026-000418", TestDrafts.BindMoment.AddDays(1));

        Assert.AreEqual(PolicyRuleCodes.StatusInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Issue_ABoundPolicy_RecordsTheMoment()
    {
        Policy policy = TestDrafts.Bound(AutoLine);
        DateTimeOffset issuedAt = TestDrafts.BindMoment.AddDays(1);

        policy.Issue(issuedAt).ShouldSucceed();

        Assert.AreEqual(PolicyStatus.Issued, policy.Status);
        Assert.AreEqual(issuedAt, policy.IssuedAt);
        Assert.AreEqual(issuedAt, policy.UpdatedAt);
    }

    [TestMethod]
    public void Issue_AQuote_Fails()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);

        Result result = policy.Issue(TestDrafts.BindMoment);

        Assert.AreEqual(PolicyRuleCodes.StatusInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void Issue_BeforeTheBind_Fails()
    {
        Policy policy = TestDrafts.Bound(AutoLine);

        Result result = policy.Issue(TestDrafts.BindMoment.AddSeconds(-1));

        Assert.AreEqual(PolicyRuleCodes.MomentInvalid, result.ShouldFail().Code.Value);
        Assert.AreEqual(PolicyStatus.Bound, policy.Status);
    }

    [TestMethod]
    public void SetParty_OnABoundPolicy_Fails()
    {
        Policy policy = TestDrafts.Bound(AutoLine);

        Result result = policy.SetParty(TestDrafts.Individual(TestDrafts.CoDriverId, PartyRoles.Driver), TestDrafts.BindMoment.AddDays(1));

        Assert.AreEqual(PolicyRuleCodes.NotEditable, result.ShouldFail().Code.Value);
        Assert.HasCount(1, policy.Parties);
    }

    [TestMethod]
    public void SetParty_EarlierThanTheLastChange_Fails()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        Result result = policy.SetParty(TestDrafts.Individual(TestDrafts.CoDriverId, PartyRoles.Driver), TestDrafts.Created.AddMinutes(-1));

        Assert.AreEqual(PolicyRuleCodes.MomentInvalid, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void SetParty_WithAnIdAlreadyInTheDraft_ReplacesIt()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        policy.SetParty(TestDrafts.Individual(TestDrafts.NamedInsuredId, PartyRoles.NamedInsured, "Anna B."), TestDrafts.Later).ShouldSucceed();

        Assert.HasCount(1, policy.Parties);
        Assert.AreEqual("Anna B.", policy.Parties[0].FullName);
    }

    [TestMethod]
    public void RemoveCoverage_KeepsTheRecordAsRemoved()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        policy.RemoveCoverage(TestDrafts.PropertyDamageId, TestDrafts.Later).ShouldSucceed();

        Assert.HasCount(2, policy.Coverages);
        Assert.HasCount(1, policy.ActiveCoverages);
        Assert.AreEqual(CoverageStatus.Removed, policy.FindCoverage(TestDrafts.PropertyDamageId)?.Status);
    }

    [TestMethod]
    public void RemoveParty_WithoutSuchAParty_Fails()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        Result result = policy.RemoveParty(TestDrafts.CoDriverId, TestDrafts.Later);

        Assert.AreEqual(PolicyRuleCodes.NotFound, result.ShouldFail().Code.Value);
    }

    [TestMethod]
    public void SetParty_WithAnEmptyId_Fails()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        Result result = policy.SetParty(TestDrafts.Individual(Guid.Empty, PartyRoles.Driver), TestDrafts.Later);

        Assert.AreEqual(PolicyRuleCodes.IdentityInvalid, result.ShouldFail().Code.Value);
        Assert.HasCount(1, policy.Parties);
    }

    [TestMethod]
    public void SetObject_WithAnEmptyId_Fails()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        Result result = policy.SetObject(TestDrafts.Vehicle(Guid.Empty), TestDrafts.Later);

        Assert.AreEqual(PolicyRuleCodes.IdentityInvalid, result.ShouldFail().Code.Value);
        Assert.HasCount(1, policy.Objects);
    }

    [TestMethod]
    public void SetCoverage_WithAnEmptyId_Fails()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        Coverage coverage = TestDrafts.BodilyInjury(AutoLine);

        Result result = policy.SetCoverage(coverage with { CoverageId = Guid.Empty }, TestDrafts.Later);

        Assert.AreEqual(PolicyRuleCodes.IdentityInvalid, result.ShouldFail().Code.Value);
        Assert.HasCount(2, policy.Coverages);
    }

    [TestMethod]
    public void SetAnswer_WithTheSameQuestionAndSubject_ReplacesIt()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        int answers = policy.Answers.Count;

        policy.Answer(AutoLine, "Q_AUTO_ANNUAL_MILEAGE", new NumberValue(30000m)).ShouldSucceed();

        Assert.HasCount(answers, policy.Answers);
        UnderwritingAnswer mileage = policy.Answers.Single(answer => answer.QuestionCode == "Q_AUTO_ANNUAL_MILEAGE");
        Assert.AreEqual(new NumberValue(30000m), mileage.Value);
    }
}
