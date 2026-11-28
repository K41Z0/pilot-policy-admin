using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Tests.TestData;

namespace PilotPolicyAdmin.Domain.Tests.Policies;

/// <summary>The rules of the policy itself: its line, its catalog version, its currency, its term, its form.</summary>
[TestClass]
public sealed class PolicyValidatorPolicyTests
{
    private static readonly LineDefinition AutoLine = TestLines.Auto();

    [TestMethod]
    public void Validate_AValidAutoQuote_HasNoFindings()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }

    [TestMethod]
    public void Validate_ADraftReadyForBind_HasNoFindingsAtBind()
    {
        Policy policy = TestDrafts.BindableQuote(AutoLine);

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Bound);

        report.ShouldHaveNoFindings();
        Assert.IsTrue(report.IsValid);
    }

    [TestMethod]
    public void Validate_AValidPropertyQuote_HasNoFindings()
    {
        LineDefinition propertyLine = TestLines.Property();
        Policy policy = TestDrafts.PropertyQuote(propertyLine);

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }

    [TestMethod]
    public void Validate_AValidTravelQuote_HasNoFindings()
    {
        LineDefinition travelLine = TestLines.Travel();
        Policy policy = TestDrafts.TravelQuote(travelLine);

        PolicyValidationReport report = PolicyValidator.Validate(policy, travelLine, PolicyStatus.Quote);

        report.ShouldHaveNoFindings();
    }

    [TestMethod]
    public void Validate_ForAStatusEarlierThanTheDraft_Throws()
    {
        Policy policy = TestDrafts.Bound(AutoLine);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote));
    }

    [TestMethod]
    public void Validate_AnotherLine_ReportsTheLineMismatch()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        LineDefinition propertyLine = TestLines.Property();

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.LineMismatch);
    }

    [TestMethod]
    public void Validate_AnotherCatalogVersion_ReportsTheCatalogMismatch()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        LineDefinition nextVersion = AutoLine with { CatalogVersion = 2 };

        PolicyValidationReport report = PolicyValidator.Validate(policy, nextVersion, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CatalogMismatch);
    }

    [TestMethod]
    public void Validate_AnotherCurrency_ReportsTheCurrencyMismatch()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        LineDefinition dollars = AutoLine with { Currency = "USD" };

        PolicyValidationReport report = PolicyValidator.Validate(policy, dollars, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.CurrencyMismatch);
    }

    [TestMethod]
    public void Validate_ATermThatIsNotAYear_ReportsTheTerm()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetTerm(TestDrafts.EffectiveDate, TestDrafts.EffectiveDate.AddMonths(6), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        Assert.AreEqual("term", report.ShouldReport(PolicyRuleCodes.TermInvalid).Subject);
    }

    [TestMethod]
    public void Validate_AQuoteDatedAfterTheCoverStarts_ReportsTheQuoteDate()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetTerm(new DateOnly(2026, 11, 1), new DateOnly(2027, 11, 1), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.QuoteDateInvalid);
    }

    [TestMethod]
    public void Validate_APropertyPolicyWithoutAForm_ReportsTheForm()
    {
        LineDefinition propertyLine = TestLines.Property();
        Policy policy = TestDrafts.PropertyQuote(propertyLine);
        policy.SetForm(null, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, propertyLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.FormInvalid);
    }

    [TestMethod]
    public void Validate_AnAutoPolicyWithAHomeownersForm_ReportsTheForm()
    {
        Policy policy = TestDrafts.AutoQuote(AutoLine);
        policy.SetForm(PolicyForm.Ho3, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Quote);

        report.ShouldReport(PolicyRuleCodes.FormInvalid);
    }

    [TestMethod]
    public void Validate_ATravelCoverThatStartsAfterTheTrip_ReportsTheCoverage()
    {
        LineDefinition travelLine = TestLines.Travel();
        Policy policy = TestDrafts.TravelQuote(travelLine);
        DateOnly start = new(2027, 3, 1);
        DateOnly end = new(2027, 3, 11);
        policy.SetTerm(start.AddDays(1), end, TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, travelLine, PolicyStatus.Quote);

        Assert.AreEqual("start", report.ShouldReport(PolicyRuleCodes.TravelCoverageInvalid).Subject);
    }

    [TestMethod]
    public void Validate_ATravelCoverThatEndsBeforeTheTrip_ReportsTheCoverage()
    {
        LineDefinition travelLine = TestLines.Travel();
        Policy policy = TestDrafts.TravelQuote(travelLine);
        DateOnly start = new(2027, 3, 1);
        DateOnly end = new(2027, 3, 11);
        policy.SetTerm(start, end.AddDays(-1), TestDrafts.Later).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, travelLine, PolicyStatus.Quote);

        Assert.AreEqual("end", report.ShouldReport(PolicyRuleCodes.TravelCoverageInvalid).Subject);
    }

    [TestMethod]
    public void Validate_ForIssueWithoutTheIssueMoment_ReportsTheMoment()
    {
        Policy policy = TestDrafts.Bound(AutoLine);

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Issued);

        Assert.AreEqual("issuedAt", report.ShouldReport(PolicyRuleCodes.MomentInvalid).Subject);
    }

    [TestMethod]
    public void Validate_AnIssuedPolicy_HasNoFindingsAtIssue()
    {
        Policy policy = TestDrafts.Bound(AutoLine);
        policy.Issue(TestDrafts.BindMoment.AddDays(1)).ShouldSucceed();

        PolicyValidationReport report = PolicyValidator.Validate(policy, AutoLine, PolicyStatus.Issued);

        report.ShouldHaveNoFindings();
    }
}
