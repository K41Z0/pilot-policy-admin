using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>The kinds of journal entry a policy has in this phase (docs/phase2-domain.md §8.1).</summary>
public enum PolicyTransactionType
{
    /// <summary>The transaction that puts the policy in force; it creates version 1 and is always first.</summary>
    NewBusiness = 0,

    /// <summary>A mid-term amendment; it creates the next version.</summary>
    Endorsement = 1,

    /// <summary>The transaction that ends cover; it creates no version and is always last.</summary>
    Cancellation = 2,
}

/// <summary>
/// One entry of the journal of a policy: a sequence, a type, the dates, the signed change in premium, a
/// sentence a person reads and the typed detail of its kind (docs/phase2-domain.md §3.4, §8).
/// </summary>
/// <remarks>
/// <para>
/// The journal is append-only. A transaction is never updated and never deleted, and a cancellation is not
/// undone by editing it: the record says the policy was cancelled and it stays true. A wrong amount cannot
/// be corrected either, because the amount is derived from a version — a wrong version is corrected by a new
/// version, which brings its own transaction with its own signed change.
/// </para>
/// <para>
/// <see cref="PremiumChange"/> is computed from the version chain and never entered: positive is charged to
/// the insured, negative is refunded. The description is written for a person and is never parsed; the
/// machine-readable detail is <see cref="Endorsement"/> or <see cref="Cancellation"/>.
/// </para>
/// </remarks>
public sealed record PolicyTransaction
{
    /// <summary>The identity of the entry.</summary>
    public required Guid TransactionId { get; init; }

    /// <summary>The policy whose journal this is.</summary>
    public required Guid PolicyId { get; init; }

    /// <summary>The position of the entry, contiguous from 1: the order of processing is its truth.</summary>
    public required int Sequence { get; init; }

    /// <summary>What kind of transaction it is.</summary>
    public required PolicyTransactionType Type { get; init; }

    /// <summary>The day the transaction was processed.</summary>
    public required DateOnly TransactionDate { get; init; }

    /// <summary>The day it takes effect; the type decides which day that is (docs/phase2-domain.md §8.2).</summary>
    public required DateOnly EffectiveDate { get; init; }

    /// <summary>The signed change in premium: positive charged, negative refunded.</summary>
    public required decimal PremiumChange { get; init; }

    /// <summary>The sentence the journal shows, for example <c>Added drivers: A. Ozols, J. Bērziņš</c>.</summary>
    public required string Description { get; init; }

    /// <summary>The version the transaction created; absent for a cancellation.</summary>
    public int? VersionNumber { get; init; }

    /// <summary>The change set, for an endorsement.</summary>
    public Endorsement? Endorsement { get; init; }

    /// <summary>The reason, for a cancellation.</summary>
    public PolicyCancellation? Cancellation { get; init; }

    /// <summary>The moment the entry was written.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Who wrote the entry.</summary>
    public required string CreatedBy { get; init; }

    /// <summary>
    /// Creates a journal entry, checking the fields each type requires and refuses.
    /// </summary>
    /// <param name="transactionId">The identity of the entry.</param>
    /// <param name="policyId">The policy whose journal this is.</param>
    /// <param name="sequence">The position of the entry.</param>
    /// <param name="type">What kind of transaction it is.</param>
    /// <param name="transactionDate">The day the transaction was processed.</param>
    /// <param name="effectiveDate">The day it takes effect.</param>
    /// <param name="premiumChange">The signed change in premium.</param>
    /// <param name="description">The sentence the journal shows.</param>
    /// <param name="versionNumber">The version the transaction created, where it creates one.</param>
    /// <param name="endorsement">The change set, for an endorsement.</param>
    /// <param name="cancellation">The reason, for a cancellation.</param>
    /// <param name="createdBy">Who wrote the entry.</param>
    /// <param name="createdAt">The moment the entry was written.</param>
    /// <returns>The entry, or the first reason it is not one.</returns>
    public static Result<PolicyTransaction> Create(
        Guid transactionId,
        Guid policyId,
        int sequence,
        PolicyTransactionType type,
        DateOnly transactionDate,
        DateOnly effectiveDate,
        decimal premiumChange,
        string description,
        int? versionNumber,
        Endorsement? endorsement,
        PolicyCancellation? cancellation,
        string createdBy,
        DateTimeOffset createdAt)
    {
        if (transactionId == Guid.Empty || policyId == Guid.Empty || createdAt == default)
        {
            return Result.Failure<PolicyTransaction>(Error.Of(
                RegistryRuleCodes.TransactionFieldMissing,
                "A journal entry records its identity, its policy and the moment it was written."));
        }

        if (sequence < 1)
        {
            return Result.Failure<PolicyTransaction>(Error.Of(
                RegistryRuleCodes.TransactionSequenceInvalid,
                "A journal starts at sequence 1."));
        }

        if (transactionDate == default || effectiveDate == default || string.IsNullOrWhiteSpace(description)
            || string.IsNullOrWhiteSpace(createdBy))
        {
            return Result.Failure<PolicyTransaction>(Error.Of(
                RegistryRuleCodes.TransactionFieldMissing,
                "A journal entry records both dates, a description and who wrote it."));
        }

        Result detail = CheckDetail(type, policyId, transactionId, effectiveDate, versionNumber, endorsement, cancellation);
        if (detail.IsFailure)
        {
            return Result.Failure<PolicyTransaction>(detail.Error!);
        }

        return Result.Success(new PolicyTransaction
        {
            TransactionId = transactionId,
            PolicyId = policyId,
            Sequence = sequence,
            Type = type,
            TransactionDate = transactionDate,
            EffectiveDate = effectiveDate,
            PremiumChange = premiumChange,
            Description = description,
            VersionNumber = versionNumber,
            Endorsement = endorsement,
            Cancellation = cancellation,
            CreatedAt = createdAt,
            CreatedBy = createdBy,
        });
    }

    /// <summary>Whether the entry carries the detail its type requires, and only that detail.</summary>
    private static Result CheckDetail(
        PolicyTransactionType type,
        Guid policyId,
        Guid transactionId,
        DateOnly effectiveDate,
        int? versionNumber,
        Endorsement? endorsement,
        PolicyCancellation? cancellation) => type switch
    {
        PolicyTransactionType.NewBusiness => versionNumber is null || endorsement is not null || cancellation is not null
            ? Result.Failure(Error.Of(
                RegistryRuleCodes.TransactionTypeInvalid,
                "New business creates version 1 and carries no endorsement and no cancellation."))
            : Result.Success(),
        PolicyTransactionType.Endorsement => CheckEndorsement(endorsement, policyId, transactionId, effectiveDate, versionNumber),
        _ => CheckCancellation(cancellation, effectiveDate, versionNumber),
    };

    /// <summary>Whether an endorsement entry names its change set and the version it created.</summary>
    private static Result CheckEndorsement(
        Endorsement? endorsement,
        Guid policyId,
        Guid transactionId,
        DateOnly effectiveDate,
        int? versionNumber)
    {
        if (endorsement is null || versionNumber is null)
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.TransactionTypeInvalid,
                "An endorsement entry carries its change set and the version it created."));
        }

        return endorsement.PolicyId == policyId
            && endorsement.TransactionId == transactionId
            && endorsement.EffectiveDate == effectiveDate
            ? Result.Success()
            : Result.Failure(Error.Of(
                RegistryRuleCodes.TransactionDateInvalid,
                "The change set of the entry belongs to another policy, entry or day."));
    }

    /// <summary>Whether a cancellation entry names its reason, ends cover on the day it records and creates no version.</summary>
    private static Result CheckCancellation(PolicyCancellation? cancellation, DateOnly effectiveDate, int? versionNumber)
    {
        if (cancellation is null || versionNumber is not null)
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.TransactionTypeInvalid,
                "A cancellation carries its reason and creates no version."));
        }

        return cancellation.EffectiveDate == effectiveDate
            ? Result.Success()
            : Result.Failure(Error.Of(
                RegistryRuleCodes.TransactionDateInvalid,
                "The cancellation of the entry ends cover on another day than the entry records."));
    }
}
