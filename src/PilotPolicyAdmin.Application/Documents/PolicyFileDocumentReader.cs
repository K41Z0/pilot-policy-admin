using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// Reads a phase-2 policy file as untrusted input and rebuilds the aggregate it describes
/// (docs/phase2-domain.md §11).
/// </summary>
/// <remarks>
/// <para>
/// The reader is as strict as the phase-1 import: the shape is checked by the codec (unknown members
/// rejected), the format version by this class, and then the file is replayed — the version chain in order,
/// the journal in order, and every stored premium re-derived and compared. A file that does not replay is
/// refused, never repaired: repairing would mean guessing what the writer meant.
/// </para>
/// <para>
/// What the reader does not do is re-rate. The premium of a version is the snapshot the file records, and
/// the check is arithmetic — that the period amount is the snapshot's total reduced by the days the version
/// covers, and that every change and refund follows from the two versions they join. Re-pricing a stored
/// policy would need the catalog of the day it was issued, which is a question for the import of a draft and
/// not for the store of the registry.
/// </para>
/// </remarks>
public static class PolicyFileDocumentReader
{
    /// <summary>The major version of the file format this application reads.</summary>
    private const int SupportedMajorVersion = 2;

    /// <summary>Rebuilds the aggregate a file describes.</summary>
    /// <param name="document">The file, already parsed and shape-checked.</param>
    /// <param name="line">The catalog version the file names, for the answers of the versions.</param>
    /// <returns>The aggregate, or the step of the read that refused the file.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static Result<PolicyAggregate> Read(PolicyFileDocument document, LineDefinition line)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(line);

        if (!Version.TryParse(document.SchemaVersion, out Version? version) || version.Major != SupportedMajorVersion)
        {
            return Result.Failure<PolicyAggregate>(Error.Of(
                DocumentErrors.SchemaVersionUnsupported,
                $"The file is version {document.SchemaVersion}; this application reads {SupportedMajorVersion}.x."));
        }

        Result<IssuedPolicy> policy = ReadPolicy(document.Policy);
        if (policy.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(policy.Error!);
        }

        List<PolicyVersion> versions = [];
        foreach (PolicyFileVersion source in document.Versions)
        {
            Result<PolicyVersion> read = ReadVersion(policy.Value, source, line);
            if (read.IsFailure)
            {
                return Result.Failure<PolicyAggregate>(read.Error!);
            }

            versions.Add(read.Value);
        }

        List<PolicyTransaction> transactions = [];
        foreach (PolicyFileTransaction source in document.Transactions)
        {
            Result<PolicyTransaction> read = ReadTransaction(policy.Value, source);
            if (read.IsFailure)
            {
                return Result.Failure<PolicyAggregate>(read.Error!);
            }

            transactions.Add(read.Value);
        }

        return PolicyAggregate.Rehydrate(policy.Value, versions, transactions);
    }

    /// <summary>The registry record of the file.</summary>
    private static Result<IssuedPolicy> ReadPolicy(PolicyFileHeader source)
    {
        PolicyStatus? status = PolicyFileCodes.ParseStatus(source.Status);
        if (status is not { } parsedStatus)
        {
            return Refuse<IssuedPolicy>($"The file has no usable status '{source.Status}'.");
        }

        PolicyForm? form = null;
        if (source.PolicyFormCode is { } formCode)
        {
            form = PolicyDocumentCodes.ParseForm(formCode);
            if (form is null)
            {
                return Refuse<IssuedPolicy>($"The file has no usable policyFormCode '{formCode}'.");
            }
        }

        Result<PolicyTerm> term = PolicyTerm.Create(source.Term.EffectiveDate, source.Term.ExpirationDate);
        if (term.IsFailure)
        {
            return Result.Failure<IssuedPolicy>(term.Error!);
        }

        PolicyCancellation? cancellation = null;
        if (source.Cancellation is { } block)
        {
            PolicyChangeReason? reason = PolicyFileCodes.ParseReason(block.ReasonCode);
            if (reason is not { } parsedReason)
            {
                return Refuse<IssuedPolicy>($"The file has no usable cancellation reason '{block.ReasonCode}'.");
            }

            Result<PolicyCancellation> created = PolicyCancellation.Create(
                block.CancelledAt,
                block.EffectiveDate,
                parsedReason,
                block.ReasonText);
            if (created.IsFailure)
            {
                return Result.Failure<IssuedPolicy>(created.Error!);
            }

            cancellation = created.Value;
        }

        return Result.Success(new IssuedPolicy
        {
            PolicyId = source.PolicyId,
            PolicyNumber = source.PolicyNumber,
            QuoteNumber = source.QuoteNumber,
            LobCode = source.LobCode,
            CatalogVersion = source.CatalogVersion,
            CurrencyCode = source.CurrencyCode,
            JurisdictionCode = source.JurisdictionCode,
            Form = form,
            Term = term.Value,
            BoundAt = source.BoundAt,
            IssuedAt = source.IssuedAt,
            Status = parsedStatus,
            CurrentVersionNumber = source.CurrentVersionNumber,
            Cancellation = cancellation,
            CreatedAt = source.CreatedAt,
            UpdatedAt = source.UpdatedAt,
        });
    }

    /// <summary>One version of the file, replayed against the policy's term and catalog version.</summary>
    private static Result<PolicyVersion> ReadVersion(IssuedPolicy policy, PolicyFileVersion source, LineDefinition line)
    {
        Result<PolicyContent> content = ReadContent(source, line);
        if (content.IsFailure)
        {
            return Result.Failure<PolicyVersion>(content.Error!);
        }

        Result<PremiumSnapshot> premium = ReadPremium(source.Premium.FullTerm);
        if (premium.IsFailure)
        {
            return Result.Failure<PolicyVersion>(premium.Error!);
        }

        return PolicyVersion.Rehydrate(
            source.VersionId,
            policy,
            source.VersionNumber,
            source.TransactionId,
            source.EffectiveDate,
            source.TermDays,
            source.PeriodDays,
            source.CatalogVersion,
            content.Value,
            premium.Value,
            source.Premium.VersionPremium,
            source.CreatedBy,
            source.CreatedAt);
    }

    /// <summary>The content of a version: the phase-1 blocks, with the answers typed by their questions.</summary>
    private static Result<PolicyContent> ReadContent(PolicyFileVersion source, LineDefinition line)
    {
        List<Party> parties = [];
        foreach (PolicyDocumentParty party in source.Parties)
        {
            Result<Party> mapped = PolicyDocumentReader.Party(party);
            if (mapped.IsFailure)
            {
                return Result.Failure<PolicyContent>(mapped.Error!);
            }

            parties.Add(mapped.Value);
        }

        List<InsuredObject> objects = [];
        foreach (PolicyDocumentObject insuredObject in source.Objects)
        {
            Result<InsuredObject> mapped = PolicyDocumentReader.InsuredObject(insuredObject);
            if (mapped.IsFailure)
            {
                return Result.Failure<PolicyContent>(mapped.Error!);
            }

            objects.Add(mapped.Value);
        }

        List<Coverage> coverages = [];
        foreach (PolicyDocumentCoverage coverage in source.Coverages)
        {
            Result<Coverage> mapped = PolicyDocumentReader.Coverage(coverage);
            if (mapped.IsFailure)
            {
                return Result.Failure<PolicyContent>(mapped.Error!);
            }

            coverages.Add(mapped.Value);
        }

        List<UnderwritingAnswer> answers = [];
        foreach (PolicyDocumentAnswer answer in source.Underwriting.Answers)
        {
            Result<UnderwritingAnswer> mapped = PolicyDocumentReader.Answer(answer, line);
            if (mapped.IsFailure)
            {
                return Result.Failure<PolicyContent>(mapped.Error!);
            }

            answers.Add(mapped.Value);
        }

        return Result.Success(new PolicyContent
        {
            PlanCode = source.PlanCode,
            Parties = parties,
            Objects = objects,
            Coverages = coverages,
            Answers = answers,
        });
    }

    /// <summary>The premium of a version, back from the shape the file writes it in.</summary>
    private static Result<PremiumSnapshot> ReadPremium(PolicyDocumentPremium source)
    {
        List<PremiumRow> rows = [];
        foreach (PolicyDocumentPremiumRow row in source.Rows)
        {
            RateType? rateType = PolicyDocumentCodes.ParseRateType(row.RateType);
            if (rateType is not { } parsedRateType)
            {
                return Refuse<PremiumSnapshot>($"A premium row has no usable rate type '{row.RateType}'.");
            }

            rows.Add(new PremiumRow(
                row.CoverageCode,
                row.ObjectId,
                parsedRateType,
                row.RateValue,
                row.ExposureUnits,
                row.Base,
                [.. row.FactorsApplied.Select(factor => new AppliedFactor(factor.Code, factor.BandKey, factor.Multiplier))],
                row.LimitMultiplier,
                row.DeductibleMultiplier,
                row.Premium));
        }

        List<Adjustment> adjustments = [];
        foreach (PolicyDocumentAdjustment adjustment in source.Adjustments)
        {
            AdjustmentKind? kind = adjustment.Kind switch
            {
                "MINIMUM" => AdjustmentKind.Minimum,
                "FEE" => AdjustmentKind.Fee,
                _ => null,
            };

            if (kind is not { } parsedKind)
            {
                return Refuse<PremiumSnapshot>($"A premium adjustment has no usable kind '{adjustment.Kind}'.");
            }

            adjustments.Add(new Adjustment(adjustment.Code, adjustment.Label, parsedKind, adjustment.Amount));
        }

        return Result.Success(new PremiumSnapshot(
            source.SnapshotId,
            source.EngineVersion,
            rows,
            adjustments,
            source.Net,
            source.Fees,
            source.TaxRate,
            source.Tax,
            source.Total,
            source.MinimumPremiumApplied));
    }

    /// <summary>One entry of the journal, with the detail its type requires.</summary>
    private static Result<PolicyTransaction> ReadTransaction(IssuedPolicy policy, PolicyFileTransaction source)
    {
        PolicyTransactionType? type = PolicyFileCodes.ParseTransactionType(source.Type);
        if (type is not { } parsedType)
        {
            return Refuse<PolicyTransaction>($"The journal has no usable type '{source.Type}'.");
        }

        Result<Endorsement?> endorsement = ReadEndorsement(source.Endorsement, policy.PolicyId, source.TransactionId);
        if (endorsement.IsFailure)
        {
            return Result.Failure<PolicyTransaction>(endorsement.Error!);
        }

        Result<PolicyCancellation?> cancellation = ReadCancellation(source.Cancellation);
        if (cancellation.IsFailure)
        {
            return Result.Failure<PolicyTransaction>(cancellation.Error!);
        }

        return PolicyTransaction.Create(
            source.TransactionId,
            policy.PolicyId,
            source.Sequence,
            parsedType,
            source.TransactionDate,
            source.EffectiveDate,
            source.PremiumChange,
            source.Description,
            source.VersionNumber,
            endorsement.Value,
            cancellation.Value,
            source.CreatedBy,
            source.CreatedAt);
    }

    /// <summary>The change set of an endorsement entry.</summary>
    private static Result<Endorsement?> ReadEndorsement(
        PolicyFileEndorsement? source,
        Guid policyId,
        Guid transactionId)
    {
        if (source is null)
        {
            return Result.Success<Endorsement?>(null);
        }

        PolicyChangeReason? reason = null;
        if (source.ReasonCode is { } reasonCode)
        {
            reason = PolicyFileCodes.ParseReason(reasonCode);
            if (reason is null)
            {
                return Refuse<Endorsement?>($"The change set has no usable reason '{reasonCode}'.");
            }
        }

        List<EndorsementItem> items = [];
        foreach (PolicyFileEndorsementItem item in source.Items)
        {
            EndorsementChangeType? changeType = PolicyFileCodes.ParseChangeType(item.ChangeType);
            EndorsementAction? action = PolicyFileCodes.ParseAction(item.Action);
            if (changeType is not { } parsedChangeType || action is not { } parsedAction)
            {
                return Refuse<Endorsement?>($"An endorsement item has no usable type or action '{item.ChangeType}/{item.Action}'.");
            }

            items.Add(new EndorsementItem
            {
                ChangeType = parsedChangeType,
                Action = parsedAction,
                TargetId = item.TargetId,
                Description = item.Description,
            });
        }

        Result<Endorsement> created = Endorsement.Create(
            source.EndorsementId,
            policyId,
            transactionId,
            source.EffectiveDate,
            reason,
            source.ReasonText,
            items,
            source.AppliedAt);

        return created.IsFailure
            ? Result.Failure<Endorsement?>(created.Error!)
            : Result.Success<Endorsement?>(created.Value);
    }

    /// <summary>The reason of a cancellation entry.</summary>
    private static Result<PolicyCancellation?> ReadCancellation(PolicyFileCancellation? source)
    {
        if (source is null)
        {
            return Result.Success<PolicyCancellation?>(null);
        }

        PolicyChangeReason? reason = PolicyFileCodes.ParseReason(source.ReasonCode);
        if (reason is not { } parsedReason)
        {
            return Refuse<PolicyCancellation?>($"The cancellation has no usable reason '{source.ReasonCode}'.");
        }

        Result<PolicyCancellation> created = PolicyCancellation.Create(
            source.CancelledAt,
            source.EffectiveDate,
            parsedReason,
            source.ReasonText);

        return created.IsFailure
            ? Result.Failure<PolicyCancellation?>(created.Error!)
            : Result.Success<PolicyCancellation?>(created.Value);
    }

    /// <summary>A refusal of the reader.</summary>
    private static Result<T> Refuse<T>(string message) => Result.Failure<T>(Error.Of(DocumentErrors.Invalid, message));
}
