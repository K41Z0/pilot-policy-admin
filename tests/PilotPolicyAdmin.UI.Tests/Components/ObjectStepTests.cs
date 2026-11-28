using Bunit;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The subject step of every line: the form of the object the line insures, rendered in both languages
/// (ARCHITECTURE.md §4.12, §4.13).
/// </summary>
/// <remarks>
/// The step picks the form from the kind of the object the line insures, so a test that renders only the auto
/// form never renders the words of the trip. A missing resource key throws where the reader would see a banner,
/// which is how this test failed before the key existed.
/// </remarks>
[TestClass]
public sealed class ObjectStepTests : UiTestContext
{
    [TestMethod]
    [DataRow("LOB_AUTO", "vehicle-vin")]
    [DataRow("LOB_PROPERTY", "property-construction")]
    [DataRow("LOB_TRAVEL", "trip-start")]
    public void TheSubjectStep_OfEveryLine_RendersTheFormOfItsObject_InBothLanguages(string lobCode, string testId)
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start(lobCode).IsSuccess, session.Failure?.ToString());

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<LanguageSwitch>(0);
            builder.CloseComponent();
            builder.OpenComponent<ObjectStep>(1);
            builder.CloseComponent();
        }));

        Assert.HasCount(1, cut.FindAll($"[data-testid={testId}]"), $"{lobCode} renders the form of its subject.");

        string english = cut.Markup;

        cut.Find("[data-testid=language-ru]").Click();

        cut.WaitForAssertion(() => Assert.AreNotEqual(english, cut.Markup, $"{lobCode} is worded in Russian."));
        Assert.HasCount(1, cut.FindAll($"[data-testid={testId}]"), $"{lobCode} keeps its form in Russian.");
    }

    [TestMethod]
    public void TheSubjectStep_OfTravel_RendersTheDateOfBirthOfATraveller()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_TRAVEL").IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<ObjectStep>();

        Assert.HasCount(1, cut.FindAll("[data-testid=traveller-birth]"), "The form offers the date of birth of a traveller.");
        Assert.Contains("Traveller's date of birth", cut.Markup);
    }
}
