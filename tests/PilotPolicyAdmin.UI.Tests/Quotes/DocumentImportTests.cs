using System.Text.Json;
using System.Text.Json.Nodes;
using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Application.Policies;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Quotes;

/// <summary>
/// The document as the persistence unit: a policy is imported back from the JSON a reader downloads, and a
/// file that is not the policy it claims to be is refused (docs/policy-document.md §6).
/// </summary>
[TestClass]
public sealed class DocumentImportTests : UiTestContext
{
    [TestMethod]
    [DataRow("LOB_AUTO")]
    [DataRow("LOB_PROPERTY")]
    [DataRow("LOB_TRAVEL")]
    public void TheDocumentOfAnIssuedPolicy_ImportsBackToTheSamePolicy_AndExportsByteIdentically(string lobCode)
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, lobCode);
        Assert.IsTrue(session.Bind().IsSuccess, session.Failure?.ToString());
        Assert.IsTrue(session.Issue().IsSuccess, session.Failure?.ToString());
        string json = session.DocumentJson() ?? throw new AssertFailedException("The issued policy has no document.");

        WizardSession restored = NewSession();
        Assert.IsTrue(restored.Import(json).IsSuccess, restored.Failure?.ToString());

        Assert.AreEqual(session.Draft!.PolicyId, restored.Draft!.PolicyId);
        Assert.AreEqual(PolicyStatus.Issued, restored.Draft.Status);
        Assert.AreEqual(session.Draft.PolicyNumber, restored.Draft.PolicyNumber);
        Assert.AreEqual(session.Draft.Parties.Count, restored.Draft.Parties.Count);
        Assert.AreEqual(session.Draft.ActiveCoverages.Count, restored.Draft.ActiveCoverages.Count);
        Assert.AreEqual(session.Draft.Answers.Count, restored.Draft.Answers.Count);
        Assert.AreEqual(json, restored.DocumentJson(), "A document imported and exported again is the same document.");
    }

    [TestMethod]
    public void TheDocumentOfAQuote_ImportsBackAsAQuote()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        string json = session.DocumentJson() ?? throw new AssertFailedException("The quote has no document.");

        Result<Policy> imported = Resolve<ImportPolicyDocument>().Execute(json);

        Assert.IsTrue(imported.IsSuccess, imported.Error?.ToString());
        Assert.AreEqual(PolicyStatus.Quote, imported.Value.Status);
        Assert.IsNull(imported.Value.PolicyNumber);
    }

    [TestMethod]
    public void ATextThatIsNotJson_IsRefused()
    {
        Assert.AreEqual(DocumentErrors.InvalidJson, Import("{ \"schemaVersion\": ").Error!.Code.Value);
    }

    [TestMethod]
    public void AMemberTheApplicationDoesNotKnow_IsRefused()
    {
        string json = Edit(IssuedDocument(), root => root["policy"]!["undeclared"] = "x");

        Assert.AreEqual(DocumentErrors.UnknownMember, Import(json).Error!.Code.Value);
    }

    [TestMethod]
    public void ARequiredMemberThatIsMissing_IsRefused()
    {
        string json = Edit(IssuedDocument(), root => root["policy"]!.AsObject().Remove("status"));

        Assert.AreEqual(DocumentErrors.UnknownMember, Import(json).Error!.Code.Value);
    }

    [TestMethod]
    public void ANewerMajorVersionOfTheFormat_IsRefused()
    {
        string json = Edit(IssuedDocument(), root => root["schemaVersion"] = "2.0");

        Assert.AreEqual(DocumentErrors.SchemaVersionUnsupported, Import(json).Error!.Code.Value);
    }

    [TestMethod]
    public void ACatalogTheApplicationDoesNotHave_IsRefused()
    {
        string json = Edit(IssuedDocument(), root => root["policy"]!["catalogVersion"] = 99);

        Assert.AreEqual(DocumentErrors.CatalogUnknown, Import(json).Error!.Code.Value);
    }

    [TestMethod]
    public void APremiumThatDoesNotFollowFromTheSelections_IsRefused()
    {
        string json = Edit(IssuedDocument(), root =>
        {
            JsonObject premium = root["premium"]!.AsObject();
            premium["total"] = premium["total"]!.GetValue<decimal>() + 1m;
        });

        Assert.AreEqual(DocumentErrors.PremiumMismatch, Import(json).Error!.Code.Value);
    }

    [TestMethod]
    public void ADocumentThatBreaksARuleOfItsPolicy_IsRefused()
    {
        string json = Edit(IssuedDocument(), root =>
            root["parties"]!.AsArray()[0]!.AsObject().Remove("licenseSince"));

        Assert.AreEqual(PolicyRuleCodes.DriverIncomplete, Import(json).Error!.Code.Value);
    }

    [TestMethod]
    public void TheSampleDocumentOfTheRepository_Imports_AndShowsItsPolicy()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "docs", "policy.sample.json");
        string json = File.ReadAllText(path);

        WizardSession session = NewSession();
        Assert.IsTrue(session.Import(json).IsSuccess, session.Failure?.ToString());

        Assert.AreEqual(PolicyStatus.Issued, session.Draft!.Status);
        Assert.AreEqual("AUTO-2026-000417", session.Draft.PolicyNumber);
        Assert.AreEqual(559.56m, session.Premium!.Total, "The premium of the sample is the premium of its selections.");
        Assert.IsNotNull(session.DocumentJson(), "The imported sample is a document the page can show.");
    }

    /// <summary>Imports a text, and fails the test when the import was not asked to refuse it.</summary>
    private Result<Policy> Import(string documentJson)
    {
        Result<Policy> imported = Resolve<ImportPolicyDocument>().Execute(documentJson);
        Assert.IsTrue(imported.IsFailure, "The document was accepted.");
        return imported;
    }

    /// <summary>The document of an issued auto policy.</summary>
    private string IssuedDocument()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Bind().IsSuccess);
        Assert.IsTrue(session.Issue().IsSuccess);

        return session.DocumentJson() ?? throw new AssertFailedException("The issued policy has no document.");
    }

    /// <summary>The document with one edit of its JSON.</summary>
    private static string Edit(string json, Action<JsonObject> edit)
    {
        JsonObject root = JsonNode.Parse(json)?.AsObject() ?? throw new AssertFailedException("The document is not a JSON object.");
        edit(root);
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }
}
