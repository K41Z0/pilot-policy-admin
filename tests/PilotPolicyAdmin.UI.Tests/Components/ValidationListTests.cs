using Bunit;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The findings of the policy rules as the reader sees them: the sentence of the rule and the part of the
/// policy it is about, so a finding says what to correct (ARCHITECTURE.md §4.13, §4.14).
/// </summary>
[TestClass]
public sealed class ValidationListTests : UiTestContext
{
    [TestMethod]
    public void AFinding_NamesTheQuestionItIsAbout()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        Assert.IsTrue(session.Answer("Q_AUTO_VEHICLE_MODS", new TextValue("false")).IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<ValidationList>(("Report", session.Report));
        UiText text = Resolve<UiText>();

        Assert.Contains(
            text.Question("Q_AUTO_VEHICLE_MODS"),
            cut.Find("[data-testid='issue-answer.type_mismatch']").TextContent,
            "The finding names the question whose answer is of the wrong type.");
    }

    [TestMethod]
    public void AFinding_NamesTheCoverageItIsAbout()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_PROPERTY");
        Assert.IsTrue(session.SelectCoverage("PROP_E", "E_300", deductible: null, selected: false).IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<ValidationList>(("Report", session.Report));
        UiText text = Resolve<UiText>();

        Assert.Contains(
            text.Coverage("PROP_E"),
            cut.Find("[data-testid='issue-coverage.mandatory_missing']").TextContent,
            "The finding names the coverage the line always requires.");
    }
}
