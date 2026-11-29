using System.Text;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;
using PolicyPage = PilotPolicyAdmin.UI.Pages.Policy;

namespace PilotPolicyAdmin.UI.Tests.Pages;

/// <summary>
/// The transfer of the document on the policy page: the download a reader saves and the file a reader loads
/// back (docs/policy-document.md §5, §6).
/// </summary>
[TestClass]
public sealed class PolicyDocumentTransferTests : UiTestContext
{
    [TestMethod]
    public void ThePolicyPage_OffersTheDocumentAsADownload()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Bind().IsSuccess);
        string json = session.DocumentJson() ?? throw new AssertFailedException("The policy has no document.");

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyPage>();
        AngleSharp.Dom.IElement link = cut.Find("[data-testid=download-json]");

        Assert.AreEqual("A", link.TagName);
        Assert.AreEqual($"{session.Draft!.PolicyNumber}.json", link.GetAttribute("download"));

        const string Prefix = "data:application/json;base64,";
        string href = link.GetAttribute("href") ?? string.Empty;
        Assert.StartsWith(Prefix, href);
        Assert.AreEqual(json, Encoding.UTF8.GetString(Convert.FromBase64String(href[Prefix.Length..])));
    }

    [TestMethod]
    public void ThePolicyPage_LoadsADocumentAReaderChose()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Restore().IsSuccess);
        Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Bind().IsSuccess);
        string json = session.DocumentJson()!;
        Guid policyId = session.Draft!.PolicyId;

        // The reader goes on to another line, then loads the saved policy from the file.
        Assert.IsTrue(session.Start("LOB_PROPERTY").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<PolicyPage>();
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(json, "policy.json"));

        cut.WaitForAssertion(() =>
        {
            Assert.AreEqual(policyId, session.Draft!.PolicyId);
            Assert.Contains("\"lobCode\": \"LOB_AUTO\"", cut.Find("[data-testid=policy-json]").TextContent);
        });
    }

    [TestMethod]
    public void ThePolicyPage_ReportsAFileThatIsNotADocument()
    {
        WizardSession session = Resolve<WizardSession>();
        IRenderedComponent<TestHost> cut = RenderInHost<PolicyPage>();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("not a document", "policy.json"));

        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll("[data-testid=policy-failure]")));
        Assert.IsNull(session.Draft);
    }
}
