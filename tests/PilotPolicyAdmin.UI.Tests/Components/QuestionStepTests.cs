using Bunit;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Components;
using PilotPolicyAdmin.UI.Services;
using PilotPolicyAdmin.UI.Tests;

namespace PilotPolicyAdmin.UI.Tests.Components;

/// <summary>
/// The question step as a reader answers it: the controls write the value of the type their question expects,
/// and an empty list is an answer like any other (ARCHITECTURE.md §4.12).
/// </summary>
/// <remarks>
/// These tests drive the controls rather than the use case. A test that answers through
/// <see cref="WizardSession.Answer"/> proves the domain accepts a value; only a test that opens the select and
/// clicks an item proves the control produces that value.
/// </remarks>
[TestClass]
public sealed class QuestionStepTests : UiTestContext
{
    private static readonly string[] YesNoQuestions =
        ["Q_AUTO_VEHICLE_MODS", "Q_AUTO_BUSINESS_USE", "Q_AUTO_LICENSE_STATUS"];

    [TestMethod]
    public void TheYesNoControl_WritesABoolean_AndTheQuoteCanBeBound()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        // The state the control has to leave: the answer a yes/no field wrote as text.
        foreach (string questionCode in YesNoQuestions)
        {
            Assert.IsTrue(session.Answer(questionCode, new TextValue("false")).IsSuccess);
        }

        Assert.IsTrue(
            session.Report!.Blocking.Any(issue => issue.Code.Value == PolicyRuleCodes.AnswerTypeMismatch),
            "A text answer to a yes/no question blocks the policy before the control answers it.");

        IRenderedComponent<TestHost> cut = Render<TestHost>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<QuestionStep>(0);
            builder.CloseComponent();
            builder.OpenComponent<ReviewStep>(1);
            builder.CloseComponent();
        }));

        Choose(cut, "Q_AUTO_VEHICLE_MODS", "No");
        Choose(cut, "Q_AUTO_BUSINESS_USE", "No");
        Choose(cut, "Q_AUTO_LICENSE_STATUS", "Yes");

        foreach (string questionCode in YesNoQuestions)
        {
            UnderwritingAnswer answer = session.Draft!.Answers
                .Single(candidate => string.Equals(candidate.QuestionCode, questionCode, StringComparison.Ordinal));
            Assert.IsInstanceOfType<BooleanValue>(answer.Value, $"{questionCode} is answered with a boolean.");
        }

        Assert.IsFalse(
            session.Report!.Issues.Any(issue => issue.Code.Value == PolicyRuleCodes.AnswerTypeMismatch),
            "The answers are of the types the questions expect.");

        Assert.IsFalse(
            cut.Find("[data-testid=bind-policy]").HasAttribute("disabled"),
            "The quote is complete enough to be bound once its answers are typed.");
    }

    [TestMethod]
    public void ThePartyListControl_RecordsNoOne_AsAnEmptyAnswer()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");

        Party insured = session.Draft!.Parties
            .Single(party => party.Roles.HasFlag(PartyRoles.NamedInsured));
        Assert.IsTrue(session.Answer("Q_AUTO_HOUSEHOLD_DRIVERS", new PartyListValue([insured.PartyId])).IsSuccess);

        IRenderedComponent<TestHost> cut = RenderInHost<QuestionStep>();

        Choose(cut, "Q_AUTO_HOUSEHOLD_DRIVERS", "No one");

        UnderwritingAnswer answer = session.Draft!.Answers
            .Single(candidate => string.Equals(candidate.QuestionCode, "Q_AUTO_HOUSEHOLD_DRIVERS", StringComparison.Ordinal));
        Assert.IsInstanceOfType<PartyListValue>(answer.Value, "No one is an answer, not a missing answer.");
        Assert.IsEmpty(((PartyListValue)answer.Value).PartyIds, "No one is an answer with no parties.");
        Assert.IsFalse(
            session.Report!.Issues.Any(issue => issue.Code.Value == PolicyRuleCodes.AnswerMissing),
            "A recorded empty list answers the question.");
    }

    /// <summary>Opens the select of a question and clicks one of its items, as a reader does.</summary>
    /// <param name="cut">The rendered step.</param>
    /// <param name="questionCode">The code of the question.</param>
    /// <param name="option">The text of the item to click.</param>
    private static void Choose(IRenderedComponent<TestHost> cut, string questionCode, string option)
    {
        // A MudSelect opens on the mouse-down of the control around its input, not on the input's click.
        cut.Find($"[data-testid=answer-{questionCode}]").ParentElement!.ParentElement!.MouseDown();

        var items = cut.FindAll(".mud-list-item");
        var item = items.FirstOrDefault(candidate =>
            string.Equals(candidate.TextContent.Trim(), option, StringComparison.Ordinal));
        Assert.IsNotNull(item, $"{questionCode} offers '{option}'; it offers {string.Join(", ", items.Select(candidate => candidate.TextContent.Trim()))}.");

        item.Click();
    }
}
