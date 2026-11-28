using System.Text.Json;
using Bunit;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;
using PolicyPage = PilotPolicyAdmin.UI.Pages.Policy;

namespace PilotPolicyAdmin.UI.Tests.Quotes;

/// <summary>
/// The document the wizard produces: the full cycle of a line, from the quote to the issued policy and to the
/// JSON a reader downloads (docs/policy-document.md §2, §5).
/// </summary>
[TestClass]
public sealed class PolicyDocumentTests : UiTestContext
{
    [TestMethod]
    [DataRow("LOB_AUTO")]
    [DataRow("LOB_PROPERTY")]
    [DataRow("LOB_TRAVEL")]
    public void TheFullCycle_OfEveryLine_EndsInTheDocumentOfThePolicy(string lobCode)
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, lobCode);

        Assert.IsNotNull(session.Report);
        Assert.IsTrue(session.Report.IsValid, string.Join(" ", session.Report.Issues));
        Assert.IsTrue(session.Bind().IsSuccess, session.Failure?.ToString());
        Assert.IsTrue(session.Issue().IsSuccess, session.Failure?.ToString());
        Assert.AreEqual(PolicyStatus.Issued, session.Draft!.Status);

        string json = session.DocumentJson() ?? throw new AssertFailedException("The issued policy has no document.");
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        Assert.AreEqual("1.0", root.GetProperty("schemaVersion").GetString());
        Assert.AreEqual("ISSUED", root.GetProperty("policy").GetProperty("status").GetString());
        Assert.AreEqual(lobCode, root.GetProperty("policy").GetProperty("lobCode").GetString());
        Assert.AreEqual(session.Draft.PolicyNumber, root.GetProperty("policy").GetProperty("policyNumber").GetString());
        Assert.AreEqual(session.Premium!.Total, root.GetProperty("premium").GetProperty("total").GetDecimal());
        Assert.HasCount(session.Draft.ActiveCoverages.Count, root.GetProperty("coverages").EnumerateArray().ToList());
        Assert.HasCount(session.Draft.Answers.Count, root.GetProperty("underwriting").GetProperty("answers").EnumerateArray().ToList());
    }

    [TestMethod]
    public void TheDocument_OfTheSameDraft_IsByteIdentical()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_TRAVEL");

        string first = session.DocumentJson()!;
        string second = session.DocumentJson()!;

        Assert.AreEqual(first, second, "The document is a function of the draft, not of the moment it is built.");
    }

    [TestMethod]
    public void TheDocument_CarriesTheCaseOfTheLine_OfEveryObjectKind()
    {
        WizardSession auto = Resolve<WizardSession>();
        Complete(auto, "LOB_AUTO");

        string json = auto.DocumentJson()!;
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement insuredObject = document.RootElement.GetProperty("objects")[0];

        Assert.AreEqual("VEHICLE", insuredObject.GetProperty("objectType").GetString());
        Assert.AreEqual("JTDBR32E720123456", insuredObject.GetProperty("details").GetProperty("vin").GetString());
        Assert.AreEqual("SAFE_FULL", insuredObject.GetProperty("details").GetProperty("safetyDevices").GetString());
    }

    [TestMethod]
    public void ThePolicyPage_RendersTheDocument_AndTheSchemaVersionIsInIt()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_PROPERTY");
        Assert.IsTrue(session.Bind().IsSuccess);
        Assert.IsTrue(session.Issue().IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyPage>();

        string markup = cut.Find("[data-testid=policy-json]").TextContent;
        Assert.Contains("\"schemaVersion\": \"1.0\"", markup);
        Assert.Contains("\"status\": \"ISSUED\"", markup);
    }

    [TestMethod]
    public void ThePolicyPage_SaysWhatIsMissing_WhileTheDraftIsIncomplete()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyPage>();

        Assert.HasCount(1, cut.FindAll("[data-testid=policy-not-ready]"));
        Assert.HasCount(0, cut.FindAll("[data-testid=policy-json]"));
        Assert.IsNotEmpty(cut.FindAll("[data-testid^=issue-]"));
    }
}
