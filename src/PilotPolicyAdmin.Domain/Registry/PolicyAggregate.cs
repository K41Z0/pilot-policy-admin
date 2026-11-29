using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Rating;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// A registry policy with its versions and its journal: the unit of consistency of phase 2
/// (docs/phase2-domain.md §3.6).
/// </summary>
/// <remarks>
/// <para>
/// One applied endorsement writes one version and one transaction together; a version without its
/// transaction, or a transaction that creates a version without one, is not a state the application may
/// persist. That is why the aggregate — and not a repository — is what a use case hands over: the store
/// receives a whole policy, and the arithmetic of the journal is checked where the journal is built.
/// </para>
/// <para>
/// The aggregate is immutable. Every operation returns the next state or the first reason the state cannot
/// exist, so a caller cannot hold a half-written endorsement: there is no way to append a version without
/// its transaction through this type.
/// </para>
/// <para>
/// The amounts are derived, never entered: the version premium follows from the term and the snapshot, the
/// change follows from the two version premiums, and the refund from the unearned premium. A stored policy
/// is checked against the same formulas when it is read back (<see cref="Rehydrate"/>), so a file whose
/// numbers were edited is refused rather than trusted.
/// </para>
/// </remarks>
public sealed record PolicyAggregate
{
    /// <summary>The registry record: identity, term, status and cancellation.</summary>
    public required IssuedPolicy Policy { get; init; }

    /// <summary>The versions of the policy, in the order they were written.</summary>
    public required IReadOnlyList<PolicyVersion> Versions { get; init; }

    /// <summary>The journal of the policy, in the order it was written.</summary>
    public required IReadOnlyList<PolicyTransaction> Transactions { get; init; }

    /// <summary>The version the policy currently reads: the highest number written.</summary>
    /// <exception cref="InvalidOperationException">The aggregate holds no such version.</exception>
    public PolicyVersion CurrentVersion => Versions.FirstOrDefault(version => version.VersionNumber == Policy.CurrentVersionNumber)
        ?? throw new InvalidOperationException(
            $"The policy {Policy.PolicyNumber} records version {Policy.CurrentVersionNumber}, which it does not hold.");

    /// <summary>The premium the policy was written for: the sum of the journal's changes.</summary>
    public decimal WrittenPremium => Transactions.Sum(transaction => transaction.PremiumChange);

    /// <summary>The part of the written premium a cancellation refunded.</summary>
    public decimal RefundedPremium => -Transactions
        .Where(transaction => transaction.Type == PolicyTransactionType.Cancellation)
        .Sum(transaction => transaction.PremiumChange);

    /// <summary>The last day a transaction was processed, or <see langword="null"/> for an empty journal.</summary>
    public DateOnly? LastTransactionDate => Transactions.Count == 0 ? null : Transactions[^1].TransactionDate;

    /// <summary>The premium the policy prices for its current version, while it is in force.</summary>
    /// <param name="today">The day the registry is read on.</param>
    /// <returns>The current version's period premium, or zero when the policy is not in force.</returns>
    public decimal InForcePremium(DateOnly today) => Policy.IsInForce(today) ? CurrentVersion.VersionPremium : 0m;

    /// <summary>The premium of the current version that is not yet earned at a day.</summary>
    /// <param name="today">The day the unearned premium is counted at.</param>
    /// <returns>The unearned amount: zero once the policy is cancelled or its term has ended.</returns>
    public decimal UnearnedPremium(DateOnly today) =>
        Policy.Read(today) == PolicyReading.InForce ? CurrentVersion.UnearnedPremium(today) : 0m;

    /// <summary>The premium the policy has earned at a day: what it was written for, less what is unearned.</summary>
    /// <param name="today">The day the earned premium is counted at.</param>
    public decimal EarnedPremium(DateOnly today) => WrittenPremium - UnearnedPremium(today);

    /// <summary>How the policy reads on a day (docs/phase2-domain.md §4.3).</summary>
    /// <param name="today">The day the registry is read on.</param>
    public PolicyReading Read(DateOnly today) => Policy.Read(today);

    /// <summary>
    /// Registers a policy the phase-1 aggregate has issued: version 1 and the new-business transaction,
    /// written together.
    /// </summary>
    /// <param name="draft">The issued draft.</param>
    /// <param name="content">The content of version 1.</param>
    /// <param name="fullTermPremium">The snapshot that prices the content for the whole term.</param>
    /// <param name="description">The sentence the journal shows for the new business.</param>
    /// <param name="createdBy">Who registered the policy.</param>
    /// <param name="at">The moment the registry record is written.</param>
    /// <returns>The aggregate of a one-version policy, or the first reason it cannot exist.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static Result<PolicyAggregate> Register(
        Policy draft,
        PolicyContent content,
        PremiumSnapshot fullTermPremium,
        string description,
        string createdBy,
        DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fullTermPremium);

        Result<IssuedPolicy> registered = IssuedPolicy.Register(draft, at);
        if (registered.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(registered.Error!);
        }

        IssuedPolicy policy = registered.Value;
        Guid transactionId = Guid.NewGuid();
        Result<PolicyVersion> version = PolicyVersion.Write(
            Guid.NewGuid(),
            policy,
            versionNumber: 1,
            transactionId,
            policy.Term.EffectiveDate,
            content,
            fullTermPremium,
            createdBy,
            at);
        if (version.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(version.Error!);
        }

        Result<PolicyTransaction> newBusiness = PolicyTransaction.Create(
            transactionId,
            policy.PolicyId,
            sequence: 1,
            PolicyTransactionType.NewBusiness,
            DateOnly.FromDateTime(policy.IssuedAt.UtcDateTime),
            policy.Term.EffectiveDate,
            version.Value.VersionPremium,
            description,
            versionNumber: 1,
            endorsement: null,
            cancellation: null,
            createdBy,
            at);
        if (newBusiness.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(newBusiness.Error!);
        }

        return Result.Success(new PolicyAggregate
        {
            Policy = policy,
            Versions = [version.Value],
            Transactions = [newBusiness.Value],
        });
    }

    /// <summary>
    /// Rebuilds an aggregate from a stored policy and refuses one that does not replay: a broken version
    /// chain, a journal out of order, a version without its transaction, or an amount its own formulas do
    /// not explain.
    /// </summary>
    /// <param name="policy">The registry record.</param>
    /// <param name="versions">The versions the store holds.</param>
    /// <param name="transactions">The journal the store holds.</param>
    /// <returns>The aggregate, or the first reason the stored policy is not one.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static Result<PolicyAggregate> Rehydrate(
        IssuedPolicy policy,
        IReadOnlyList<PolicyVersion> versions,
        IReadOnlyList<PolicyTransaction> transactions)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(versions);
        ArgumentNullException.ThrowIfNull(transactions);

        PolicyAggregate aggregate = new()
        {
            Policy = policy,
            Versions = versions,
            Transactions = transactions,
        };

        Result chain = aggregate.CheckVersions();
        if (chain.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(chain.Error!);
        }

        Result journal = aggregate.CheckJournal();
        if (journal.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(journal.Error!);
        }

        Result amounts = aggregate.CheckAmounts();
        return amounts.IsFailure ? Result.Failure<PolicyAggregate>(amounts.Error!) : Result.Success(aggregate);
    }

    /// <summary>
    /// Applies an endorsement: the next version and its journal entry, written together, or the first
    /// finding (docs/phase2-domain.md §7).
    /// </summary>
    /// <param name="items">The changes of the batch, at least one.</param>
    /// <param name="reason">Why the policy was amended, where the reason was recorded.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    /// <param name="description">The sentence the journal shows for the change.</param>
    /// <param name="content">The content of the resulting version.</param>
    /// <param name="fullTermPremium">The snapshot that prices the resulting content for the whole term.</param>
    /// <param name="createdBy">Who applied the change.</param>
    /// <param name="at">The moment the change is applied; its day is the effective date.</param>
    /// <returns>The next state of the aggregate, or the first reason the change is refused.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public Result<PolicyAggregate> Endorse(
        IReadOnlyList<EndorsementItem> items,
        PolicyChangeReason? reason,
        string? reasonText,
        string description,
        PolicyContent content,
        PremiumSnapshot fullTermPremium,
        string createdBy,
        DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fullTermPremium);

        if (Policy.Status != PolicyStatus.Issued)
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.NotIssued, "Only an issued policy is endorsed.");
        }

        DateOnly effectiveDate = DateOnly.FromDateTime(at.UtcDateTime);
        if (!Policy.Term.Contains(effectiveDate))
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.NotInForce,
                "An endorsement takes effect inside the term the policy covers.");
        }

        if (effectiveDate < CurrentVersion.EffectiveDate)
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.EndorsementEffectiveDateInvalid,
                "A version cannot take effect before the version it follows.");
        }

        Guid transactionId = Guid.NewGuid();
        Result<Endorsement> endorsement = Endorsement.Create(
            Guid.NewGuid(),
            Policy.PolicyId,
            transactionId,
            effectiveDate,
            reason,
            reasonText,
            items,
            at);
        if (endorsement.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(endorsement.Error!);
        }

        Result changed = CheckItems(items, CurrentVersion.Content, content);
        if (changed.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(changed.Error!);
        }

        Result identity = CheckNamedInsuredUnchanged(CurrentVersion.Content, content);
        if (identity.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(identity.Error!);
        }

        Result floor = CheckFloors(content);
        if (floor.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(floor.Error!);
        }

        int versionNumber = Policy.CurrentVersionNumber + 1;
        Result<PolicyVersion> version = PolicyVersion.Write(
            Guid.NewGuid(),
            Policy,
            versionNumber,
            transactionId,
            effectiveDate,
            content,
            fullTermPremium,
            createdBy,
            at);
        if (version.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(version.Error!);
        }

        PolicyVersion previous = CurrentVersion;
        decimal change = PremiumPeriod.EndorsementChange(
            version.Value.VersionPremium,
            previous.VersionPremium,
            previous.PeriodDays,
            Policy.Term.ExpirationDate,
            effectiveDate);

        Result<PolicyTransaction> transaction = PolicyTransaction.Create(
            transactionId,
            Policy.PolicyId,
            Transactions.Count + 1,
            PolicyTransactionType.Endorsement,
            effectiveDate,
            effectiveDate,
            change,
            description,
            versionNumber,
            endorsement.Value,
            cancellation: null,
            createdBy,
            at);
        if (transaction.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(transaction.Error!);
        }

        return Result.Success(this with
        {
            Policy = Policy.WithVersion(versionNumber, at),
            Versions = [.. Versions, version.Value],
            Transactions = [.. Transactions, transaction.Value],
        });
    }

    /// <summary>
    /// Cancels the policy: the record ends and its journal gains one entry, or the first finding
    /// (docs/phase2-domain.md §8.2, §10.5).
    /// </summary>
    /// <param name="reason">Why the policy was cancelled.</param>
    /// <param name="reasonText">The text of the reason, where the reason requires one.</param>
    /// <param name="description">The sentence the journal shows for the cancellation.</param>
    /// <param name="createdBy">Who cancelled the policy.</param>
    /// <param name="at">The moment the cancellation is processed.</param>
    /// <returns>The cancelled aggregate, or the first reason the cancellation is refused.</returns>
    public Result<PolicyAggregate> Cancel(
        PolicyChangeReason reason,
        string? reasonText,
        string description,
        string createdBy,
        DateTimeOffset at)
    {
        if (Policy.Status == PolicyStatus.Cancelled)
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.CancellationAlreadyCancelled, "The policy is already cancelled.");
        }

        if (Policy.Status != PolicyStatus.Issued)
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.StatusInvalid, "Only an issued policy is cancelled.");
        }

        DateOnly processed = DateOnly.FromDateTime(at.UtcDateTime);
        if (processed >= Policy.Term.ExpirationDate)
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.NotInForce, "An expired term is not cancelled.");
        }

        // The journal is in processing order and its dates never go backwards (docs/phase2-domain.md §8.2):
        // a cancellation dated before the entry it would follow is not a state the aggregate can write.
        if (LastTransactionDate is { } lastEntry && processed < lastEntry)
        {
            return Fail<PolicyAggregate>(RegistryRuleCodes.TransactionDateInvalid,
                $"A cancellation processed on {processed:yyyy-MM-dd} would follow the entry of {lastEntry:yyyy-MM-dd}.");
        }

        // A cancellation processed before cover starts takes effect at inception and refunds the whole
        // premium: a flat cancellation (docs/phase2-domain.md §8.2).
        DateOnly effectiveDate = processed < Policy.Term.EffectiveDate ? Policy.Term.EffectiveDate : processed;

        Result<PolicyCancellation> cancellation = PolicyCancellation.Create(at, effectiveDate, reason, reasonText);
        if (cancellation.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(cancellation.Error!);
        }

        PolicyVersion current = CurrentVersion;
        decimal refund = PremiumPeriod.CancellationRefund(
            current.VersionPremium,
            current.PeriodDays,
            Policy.Term.ExpirationDate,
            effectiveDate);

        Result<PolicyTransaction> transaction = PolicyTransaction.Create(
            Guid.NewGuid(),
            Policy.PolicyId,
            Transactions.Count + 1,
            PolicyTransactionType.Cancellation,
            processed,
            effectiveDate,
            refund,
            description,
            versionNumber: null,
            endorsement: null,
            cancellation.Value,
            createdBy,
            at);
        if (transaction.IsFailure)
        {
            return Result.Failure<PolicyAggregate>(transaction.Error!);
        }

        return Result.Success(this with
        {
            Policy = Policy.WithCancellation(cancellation.Value, at),
            Transactions = [.. Transactions, transaction.Value],
        });
    }

    /// <summary>Whether every item's action follows from the two versions.</summary>
    private static Result CheckItems(
        IReadOnlyList<EndorsementItem> items,
        PolicyContent previous,
        PolicyContent resulting)
    {
        foreach (EndorsementItem item in items)
        {
            bool was = Contains(previous, item);
            bool isNow = Contains(resulting, item);

            bool applied = item.Action switch
            {
                EndorsementAction.Add => !was && isNow,
                EndorsementAction.Remove => was && !isNow,
                _ => was && isNow,
            };

            if (!applied)
            {
                return Result.Failure(Error.Of(
                    RegistryRuleCodes.EndorsementItemInvalid,
                    $"The item '{item.Description}' does not follow from the two versions of the policy."));
            }
        }

        return Result.Success();
    }

    /// <summary>Whether the content holds the target of an item.</summary>
    private static bool Contains(PolicyContent content, EndorsementItem item) => item.ChangeType switch
    {
        EndorsementChangeType.Coverage or EndorsementChangeType.Limit or EndorsementChangeType.Deductible =>
            content.Coverages.Any(coverage => coverage.CoverageId == item.TargetId),
        EndorsementChangeType.Driver =>
            content.Parties.Any(party => party.PartyId == item.TargetId),
        _ => content.Objects.Any(insuredObject => insuredObject.ObjectId == item.TargetId),
    };

    /// <summary>Whether the change keeps the named insured the contract was written for (docs/phase2-domain.md §7.3).</summary>
    /// <remarks>
    /// A version without exactly one named insured is the phase-1 rule's finding, with its own code, so this
    /// check only speaks when both versions name exactly one: the question here is which party that is, which
    /// no phase-1 rule asks. The identity is the field the contract fixes; the roles the party holds are what
    /// a driver change edits, and they stay editable.
    /// </remarks>
    private static Result CheckNamedInsuredUnchanged(PolicyContent previous, PolicyContent resulting)
    {
        Party[] before = [.. previous.Parties.Where(party => party.Roles.HasFlag(PartyRoles.NamedInsured))];
        Party[] after = [.. resulting.Parties.Where(party => party.Roles.HasFlag(PartyRoles.NamedInsured))];
        if (before.Length != 1 || after.Length != 1 || before[0].PartyId == after[0].PartyId)
        {
            return Result.Success();
        }

        return Fail(
            RegistryRuleCodes.EndorsementFieldForbidden,
            "The named insured is fixed at issue; an endorsement does not change who the contract names.");
    }

    /// <summary>Whether the resulting content keeps what every policy must keep (docs/phase2-domain.md §7.4).</summary>
    private Result CheckFloors(PolicyContent content)
    {
        if (content.Objects.Count == 0)
        {
            return Fail(RegistryRuleCodes.ObjectLastRemoved, "A policy insures at least one object.");
        }

        if (string.Equals(Policy.LobCode, AutoLine, StringComparison.Ordinal)
            && !content.Parties.Any(party => party.Roles.HasFlag(PartyRoles.Driver)))
        {
            return Fail(RegistryRuleCodes.DriverLastRemoved, "An auto policy keeps at least one driver.");
        }

        return Result.Success();
    }

    /// <summary>Whether the versions are a contiguous chain that the registry record describes.</summary>
    private Result CheckVersions()
    {
        if (Versions.Count == 0)
        {
            return Fail(RegistryRuleCodes.VersionCurrentInvalid, "A registry policy holds version 1.");
        }

        for (int index = 0; index < Versions.Count; index++)
        {
            PolicyVersion version = Versions[index];
            if (version.VersionNumber != index + 1)
            {
                return Fail(RegistryRuleCodes.VersionNumberInvalid,
                    "The versions of a policy are numbered contiguously from 1.");
            }

            if (version.PolicyId != Policy.PolicyId)
            {
                return Fail(RegistryRuleCodes.VersionNumberInvalid, "A version belongs to the policy it names.");
            }
        }

        if (Policy.CurrentVersionNumber != Versions.Count)
        {
            return Fail(RegistryRuleCodes.VersionCurrentInvalid,
                "The current version number is the highest version the policy holds.");
        }

        return Result.Success();
    }

    /// <summary>Whether the journal is one ordered, appended-only history of the policy.</summary>
    private Result CheckJournal()
    {
        if (Transactions.Count == 0)
        {
            return Fail(RegistryRuleCodes.RegistryIncomplete, "A registry policy holds its new-business entry.");
        }

        bool cancelled = false;
        DateOnly? previousDate = null;
        for (int index = 0; index < Transactions.Count; index++)
        {
            PolicyTransaction transaction = Transactions[index];
            if (transaction.Sequence != index + 1 || transaction.PolicyId != Policy.PolicyId)
            {
                return Fail(RegistryRuleCodes.TransactionSequenceInvalid,
                    "The journal is numbered contiguously from 1 and belongs to one policy.");
            }

            if (previousDate is { } earlier && transaction.TransactionDate < earlier)
            {
                return Fail(RegistryRuleCodes.TransactionDateInvalid,
                    "The journal is in processing order: a transaction date never goes backwards.");
            }

            previousDate = transaction.TransactionDate;

            if (cancelled)
            {
                return Fail(RegistryRuleCodes.TransactionAfterCancellation, "No entry follows a cancellation.");
            }

            switch (transaction.Type)
            {
                case PolicyTransactionType.NewBusiness when index != 0:
                    return Fail(RegistryRuleCodes.TransactionTypeInvalid, "New business is the first entry.");
                case PolicyTransactionType.Cancellation when index != Transactions.Count - 1:
                    return Fail(RegistryRuleCodes.TransactionTypeInvalid, "A cancellation is the last entry.");
                case PolicyTransactionType.Cancellation:
                    cancelled = true;
                    break;
                default:
                    break;
            }

            Result versioned = CheckVersioned(transaction);
            if (versioned.IsFailure)
            {
                return versioned;
            }
        }

        if (cancelled != (Policy.Status == PolicyStatus.Cancelled)
            || cancelled != (Policy.Cancellation is not null))
        {
            return Fail(RegistryRuleCodes.RegistryIncomplete,
                "A cancelled policy records its cancellation, and an issued one does not.");
        }

        // The other direction of the same rule: an entry that creates a version has that version, and a
        // version is created by an entry that records it (docs/phase2-domain.md §10.4).
        foreach (PolicyVersion version in Versions)
        {
            bool written = Transactions.Any(transaction =>
                transaction.TransactionId == version.TransactionId
                && transaction.VersionNumber == version.VersionNumber);

            if (!written)
            {
                return Fail(RegistryRuleCodes.TransactionOrphan,
                    $"Version {version.VersionNumber} is not created by an entry of the journal.");
            }
        }

        return Result.Success();
    }

    /// <summary>Whether a journal entry that creates a version has it, and the version has the entry.</summary>
    private Result CheckVersioned(PolicyTransaction transaction)
    {
        if (transaction.Type == PolicyTransactionType.Cancellation)
        {
            return Result.Success();
        }

        PolicyVersion? version = Versions.FirstOrDefault(candidate => candidate.VersionNumber == transaction.VersionNumber);
        if (version is null)
        {
            return Fail(RegistryRuleCodes.TransactionOrphan, "A transaction that creates a version has that version.");
        }

        if (version.TransactionId != transaction.TransactionId
            || (transaction.Type == PolicyTransactionType.Endorsement) != (transaction.Endorsement is not null))
        {
            return Fail(RegistryRuleCodes.TransactionOrphan,
                "A version and the transaction that created it record each other.");
        }

        if (transaction.Type == PolicyTransactionType.Endorsement
            && transaction.Endorsement is { } endorsement
            && endorsement.PolicyId != Policy.PolicyId)
        {
            return Fail(RegistryRuleCodes.TransactionTypeInvalid, "The change set belongs to another policy.");
        }

        return Result.Success();
    }

    /// <summary>Whether every amount in the journal follows from the version chain.</summary>
    private Result CheckAmounts()
    {
        foreach (PolicyTransaction transaction in Transactions)
        {
            decimal expected = transaction.Type switch
            {
                PolicyTransactionType.NewBusiness => Versions[0].VersionPremium,
                PolicyTransactionType.Endorsement => EndorsementChange(transaction),
                _ => CancellationRefund(transaction),
            };

            if (expected != transaction.PremiumChange)
            {
                return Fail(RegistryRuleCodes.TransactionPremiumMismatch,
                    $"The change {transaction.PremiumChange} of entry {transaction.Sequence} is not the change its versions price ({expected}).");
            }
        }

        return Result.Success();
    }

    /// <summary>The change an endorsement entry records, from the two versions it joins.</summary>
    private decimal EndorsementChange(PolicyTransaction transaction)
    {
        PolicyVersion? current = Versions.FirstOrDefault(version => version.VersionNumber == transaction.VersionNumber);
        PolicyVersion? previous = current is null
            ? null
            : Versions.FirstOrDefault(version => version.VersionNumber == current.VersionNumber - 1);
        if (current is null || previous is null)
        {
            throw new InvalidOperationException($"The endorsement entry {transaction.Sequence} has no pair of versions.");
        }

        return PremiumPeriod.EndorsementChange(
            current.VersionPremium,
            previous.VersionPremium,
            previous.PeriodDays,
            Policy.Term.ExpirationDate,
            transaction.EffectiveDate);
    }

    /// <summary>The refund a cancellation entry records, from the version in force at its date.</summary>
    private decimal CancellationRefund(PolicyTransaction transaction)
    {
        PolicyVersion current = Versions[^1];
        return PremiumPeriod.CancellationRefund(
            current.VersionPremium,
            current.PeriodDays,
            Policy.Term.ExpirationDate,
            transaction.EffectiveDate);
    }

    /// <summary>The failure of a refused change.</summary>
    private static Result Fail(string code, string message) => Result.Failure(Error.Of(code, message));

    /// <summary>The failure of a refused change, as a result of a value.</summary>
    private static Result<T> Fail<T>(string code, string message) => Result.Failure<T>(Error.Of(code, message));

    /// <summary>The line whose policies price on a driver.</summary>
    private const string AutoLine = "LOB_AUTO";
}
