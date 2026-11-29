using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Quotes;

/// <summary>
/// The review step: the last stage of the wizard, where a complete quote is bound, issued and taken to the
/// JSON of the policy (docs/policy-document.md §3, §5).
/// </summary>
/// <remarks>
/// The data of the quote is written through the use cases the earlier steps call (<see cref="QuoteFlow"/>);
/// what this test drives is the screen: the buttons of the review, their state at each status, and the
/// document the reader reaches through <b>View policy JSON</b>.
/// </remarks>
[TestClass]
public sealed class ReviewTests : UiTestContext
{
    [TestMethod]
    public void TheReview_BindsIssuesAndOpensTheJsonOfThePolicy()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        IRenderedComponent<TestHost> cut = RenderInHost<ReviewStep>();

        Assert.IsFalse(HasAttribute(cut, "bind-policy", "disabled"), "A complete quote can be bound.");
        Assert.IsTrue(HasAttribute(cut, "issue-policy", "disabled"), "A quote cannot be issued before it is bound.");

        cut.Find("[data-testid=bind-policy]").Click();

        Assert.AreEqual(PolicyStatus.Bound, session.Draft!.Status);
        Assert.IsFalse(HasAttribute(cut, "issue-policy", "disabled"), "A bound policy can be issued.");

        cut.Find("[data-testid=issue-policy]").Click();

        Assert.AreEqual(PolicyStatus.Issued, session.Draft!.Status);

        cut.Find("[data-testid=view-json]").Click();

        NavigationManager navigation = Resolve<NavigationManager>();
        Assert.IsTrue(navigation.Uri.EndsWith("/policy", StringComparison.Ordinal), navigation.Uri);

        string json = session.DocumentJson() ?? throw new AssertFailedException("The issued policy has no document.");
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        Assert.AreEqual("ISSUED", root.GetProperty("policy").GetProperty("status").GetString());
        Assert.AreEqual(session.Draft.PolicyNumber, root.GetProperty("policy").GetProperty("policyNumber").GetString());
        Assert.AreEqual(session.Premium!.Total, root.GetProperty("premium").GetProperty("total").GetDecimal());
    }

    [TestMethod]
    public void TheIssueAction_WritesThePolicyToTheRegistry()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        IRenderedComponent<TestHost> cut = RenderInHost<ReviewStep>();
        cut.Find("[data-testid=bind-policy]").Click();
        cut.Find("[data-testid=issue-policy]").Click();

        string registryKey = $"pilot-policy-admin.policy.{session.Draft!.PolicyId:D}";
        IReadOnlyList<JSRuntimeInvocation> writes = JSInterop.Invocations["localStorage.setItem"];

        JSRuntimeInvocation file = writes.Last(invocation => (string)invocation.Arguments[0]! == registryKey);
        Assert.AreEqual(session.Draft.PolicyId.ToString("D"), writes.Last(invocation => (string)invocation.Arguments[0]! == "pilot-policy-admin.registry").Arguments[1]);
        StringAssert.Contains((string)file.Arguments[1]!, "\"schemaVersion\": \"2.0\"");
        StringAssert.Contains((string)file.Arguments[1]!, session.Draft.PolicyNumber!);
    }

    [TestMethod]
    public void TheReview_OfAnIncompleteQuote_CannotBindIt()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<ReviewStep>();

        Assert.IsTrue(HasAttribute(cut, "bind-policy", "disabled"), "A quote with findings cannot be bound.");
        Assert.IsTrue(HasAttribute(cut, "view-json", "disabled"), "The document is refused until the draft is complete.");
    }

    [TestMethod]
    [DataRow("LOB_AUTO")]
    [DataRow("LOB_PROPERTY")]
    [DataRow("LOB_TRAVEL")]
    public void TheReview_OfEveryLine_RendersEveryCoverageAndItsFactors_InBothLanguages(string lobCode)
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, lobCode);

        IRenderedComponent<TestHost> cut = RenderInHost<ReviewStep>();
        AssertReview(cut, session);

        string english = cut.FindAll("td")[0].TextContent.Trim();

        Resolve<LocalizationService>().SetCulture("ru");

        AssertReview(cut, session);
        Assert.AreNotEqual(english, cut.FindAll("td")[0].TextContent.Trim(),
            "The review re-renders in the new language without losing the draft.");
    }

    /// <summary>The review shows a row per selected coverage and the premium it was priced at.</summary>
    private static void AssertReview(IRenderedComponent<TestHost> cut, WizardSession session)
    {
        foreach (Coverage coverage in session.Draft!.ActiveCoverages)
        {
            Assert.HasCount(1, cut.FindAll($"[data-testid=review-coverage-{coverage.Code}]"),
                $"{coverage.Code} has a row in the review.");
        }

        Assert.IsNotEmpty(cut.Find("[data-testid=review-premium]").TextContent.Trim());
        Assert.IsNotEmpty(cut.Find("[data-testid=review-party]").TextContent.Trim());
        Assert.IsNotEmpty(cut.Find("[data-testid=review-subject]").TextContent.Trim());
    }

    /// <summary>Whether a button of the review carries an attribute, empty for a boolean attribute.</summary>
    private static bool HasAttribute(IRenderedComponent<TestHost> cut, string testId, string name) =>
        cut.Find($"[data-testid={testId}]").HasAttribute(name);
}
