using PilotPolicyAdmin.Application.Documents;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Tests.Registry;

/// <summary>
/// The phase-2 policy file: the document the store keeps and a backend would exchange
/// (docs/phase2-domain.md §11).
/// </summary>
/// <remarks>
/// The reader is strict in both directions: the shape by the codec, the format version and the arithmetic by
/// the reader. A file whose stored premium was edited is refused rather than interpreted, and a file of
/// another major version is not read as this one.
/// </remarks>
[TestClass]
public sealed class PolicyFileDocumentTests
{
    [TestMethod]
    public void AFile_RoundTripsThroughItsJson()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyAggregate aggregate = RegistryFixture.Aggregate(600.00m);

        string json = PolicyFileDocumentJson.Serialize(PolicyFileDocumentBuilder.Build(aggregate, line));
        Result<PolicyFileDocument> parsed = PolicyFileDocumentJson.Deserialize(json);

        Assert.IsTrue(parsed.IsSuccess, $"The file does not parse: {parsed.Error}");
        PolicyAggregate restored = PolicyFileDocumentReader.Read(parsed.Value, line).ShouldSucceed();

        Assert.AreEqual(aggregate.Policy.PolicyId, restored.Policy.PolicyId);
        Assert.AreEqual(aggregate.Policy.PolicyNumber, restored.Policy.PolicyNumber);
        Assert.HasCount(aggregate.Versions.Count, restored.Versions);
        Assert.HasCount(aggregate.Transactions.Count, restored.Transactions);
        Assert.AreEqual(600.00m, restored.WrittenPremium);
        Assert.AreEqual(aggregate.CurrentVersion.VersionPremium, restored.CurrentVersion.VersionPremium);
        Assert.AreEqual("2.0", parsed.Value.SchemaVersion);

        string again = PolicyFileDocumentJson.Serialize(PolicyFileDocumentBuilder.Build(restored, line));
        Assert.AreEqual(json, again);
    }

    [TestMethod]
    public void AFileOfAnotherMajorVersion_IsNotRead()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyFileDocument file = PolicyFileDocumentBuilder.Build(RegistryFixture.Aggregate(600.00m), line);

        Error error = PolicyFileDocumentReader
            .Read(file with { SchemaVersion = "1.0" }, line)
            .ShouldFail();

        Assert.AreEqual(DocumentErrors.SchemaVersionUnsupported, error.Code.Value);
    }

    [TestMethod]
    public void AFileWhoseVersionPremiumWasEdited_IsRefused()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyAggregate aggregate = RegistryFixture.Aggregate(600.00m);
        PolicyFileDocument file = PolicyFileDocumentBuilder.Build(aggregate, line);

        PolicyFileDocument tampered = file with
        {
            Versions =
            [
                .. file.Versions.Select(version => version with
                {
                    Premium = version.Premium with { VersionPremium = 1.00m },
                }),
            ],
        };

        Error error = PolicyFileDocumentReader.Read(tampered, line).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.VersionPremiumMismatch, error.Code.Value);
    }

    [TestMethod]
    public void AFileWhoseEntryWasEdited_IsRefused()
    {
        LineDefinition line = RegistryFixture.Line();
        PolicyAggregate aggregate = RegistryFixture.Aggregate(600.00m);
        PolicyFileDocument file = PolicyFileDocumentBuilder.Build(aggregate, line);

        PolicyFileDocument tampered = file with
        {
            Transactions =
            [
                .. file.Transactions.Select(entry => entry with { PremiumChange = 599.99m }),
            ],
        };

        Error error = PolicyFileDocumentReader.Read(tampered, line).ShouldFail();

        Assert.AreEqual(RegistryRuleCodes.TransactionPremiumMismatch, error.Code.Value);
    }

    [TestMethod]
    public void AFileWithAMemberTheFormatDoesNotDeclare_IsRefused()
    {
        LineDefinition line = RegistryFixture.Line();
        string json = PolicyFileDocumentJson.Serialize(PolicyFileDocumentBuilder.Build(RegistryFixture.Aggregate(600.00m), line));
        string unexpected = json.Replace(
            "\"schemaVersion\"",
            "\"unexpected\": 1,\n  \"schemaVersion\"",
            StringComparison.Ordinal);

        Error error = PolicyFileDocumentJson.Deserialize(unexpected).ShouldFail();

        Assert.AreEqual(DocumentErrors.UnknownMember, error.Code.Value);
    }

    [TestMethod]
    public void AFileThatIsNotJson_IsRefused()
    {
        Error error = PolicyFileDocumentJson.Deserialize("not a policy").ShouldFail();

        Assert.AreEqual(DocumentErrors.InvalidJson, error.Code.Value);
    }

    [TestMethod]
    public void AFileWhoseAnswerRecordsNoMoment_ReadsBackAsNoMoment()
    {
        // The file declares a moment for every answer, so a content whose answer carries none writes the
        // default one. Read back as a moment, it dates the answer to year 1 and every age counted from it
        // — the driver's, which the catalog prices in bands — falls outside its bands.
        LineDefinition line = RegistryFixture.Line() with
        {
            Questions =
            [
                new QuestionDefinition
                {
                    Code = "Q_AUTO_MILEAGE_BAND",
                    Label = "How far do you drive in a year?",
                    Version = 1,
                    AnswerType = AnswerType.Text,
                    RequiredFrom = PolicyStatus.Quote,
                },
            ],
        };
        PolicyContent content = RegistryFixture.Content() with
        {
            Answers =
            [
                new UnderwritingAnswer
                {
                    QuestionCode = "Q_AUTO_MILEAGE_BAND",
                    QuestionVersion = 1,
                    Value = new TextValue("UP_TO_15000"),
                    AnsweredAt = null,
                },
            ],
        };

        string json = PolicyFileDocumentJson.Serialize(
            PolicyFileDocumentBuilder.Build(RegistryFixture.Aggregate(line, content, 600.00m), line));
        PolicyAggregate restored = PolicyFileDocumentReader
            .Read(PolicyFileDocumentJson.Deserialize(json).ShouldSucceed(), line)
            .ShouldSucceed();

        UnderwritingAnswer answer = restored.CurrentVersion.Content.Answers.Single();
        Assert.IsNull(answer.AnsweredAt, "An answer the file records without a moment carries none after the round trip.");
        Assert.AreEqual("UP_TO_15000", ((TextValue)answer.Value).Value);
    }
}
