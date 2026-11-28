using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.UI.Services;

namespace PilotPolicyAdmin.UI.Tests.Quotes;

/// <summary>
/// The draft store: what the wizard writes when the draft has a document, and what a new session brings
/// back after a reload of the page (docs/policy-document.md §5, §6.7).
/// </summary>
[TestClass]
public sealed class DraftPersistenceTests : UiTestContext
{
    [TestMethod]
    public void ACompleteQuote_SurvivesAReload()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_AUTO");
        Guid policyId = session.Draft!.PolicyId;
        decimal premium = session.Premium!.Total;

        Assert.AreEqual(1, Store.Count, "The document of the quote is stored.");
        Assert.AreEqual(session.DocumentJson(), Store.CurrentDocument, "The store keeps the document the reader sees.");

        WizardSession reloaded = NewSession();
        Assert.IsTrue(reloaded.Restore().IsSuccess, reloaded.Failure?.ToString());

        Assert.IsNotNull(reloaded.Draft);
        Assert.AreEqual(policyId, reloaded.Draft.PolicyId);
        Assert.AreEqual(PolicyStatus.Quote, reloaded.Draft.Status);
        Assert.AreEqual(premium, reloaded.Premium?.Total);
        Assert.AreEqual(session.Draft.ActiveCoverages.Count, reloaded.Draft.ActiveCoverages.Count);
    }

    [TestMethod]
    public void AnIssuedPolicy_SurvivesAReload_WithItsNumberAndItsDocument()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_PROPERTY");
        Assert.IsTrue(session.Bind().IsSuccess);
        Assert.IsTrue(session.Issue().IsSuccess);
        string document = session.DocumentJson()!;

        WizardSession reloaded = NewSession();
        Assert.IsTrue(reloaded.Restore().IsSuccess, reloaded.Failure?.ToString());

        Assert.IsNotNull(reloaded.Draft);
        Assert.AreEqual(session.Draft!.PolicyId, reloaded.Draft.PolicyId);
        Assert.AreEqual(PolicyStatus.Issued, reloaded.Draft.Status);
        Assert.AreEqual(session.Draft.PolicyNumber, reloaded.Draft.PolicyNumber);
        Assert.AreEqual(document, reloaded.DocumentJson());
    }

    [TestMethod]
    public void ASessionWithoutAStoredDraft_StaysEmpty()
    {
        WizardSession session = NewSession();

        Assert.IsTrue(session.Restore().IsSuccess);
        Assert.IsNull(session.Draft);
        Assert.AreEqual(0, Store.Count);
    }

    [TestMethod]
    public void AStoredDocumentThatCannotBeRead_IsReported_NotDropped()
    {
        Guid policyId = Guid.NewGuid();
        Store.Put(policyId, "this is not a policy document");

        WizardSession session = NewSession();
        Result restored = session.Restore();

        Assert.IsTrue(restored.IsFailure);
        Assert.AreEqual("document.invalid_json", restored.Error!.Code.Value);
        Assert.IsNotNull(session.Failure);
        Assert.IsNull(session.Draft);
    }

    [TestMethod]
    public void ADraftThatIsNotYetADocument_IsNotStored()
    {
        WizardSession session = Resolve<WizardSession>();
        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);
        Assert.IsTrue(session.SaveParty(new Party
        {
            PartyId = Guid.NewGuid(),
            Type = PartyType.Individual,
            Roles = PartyRoles.NamedInsured,
            FullName = "Anna Berzina",
        }).IsSuccess);

        Assert.AreEqual(0, Store.Count, "A draft without a document is not written over the last one.");
    }

    [TestMethod]
    public void ANewQuoteKeepsTheLastStoredDocument_UntilItHasOneOfItsOwn()
    {
        WizardSession session = Resolve<WizardSession>();
        Complete(session, "LOB_TRAVEL");
        Guid travelId = session.Draft!.PolicyId;
        Assert.AreEqual(1, Store.Count);

        Assert.IsTrue(session.Start("LOB_AUTO").IsSuccess);

        Assert.AreEqual(1, Store.Count);
        Assert.AreEqual<Guid?>(travelId, Store.ReadCurrentPolicyId().Value);
    }
}
