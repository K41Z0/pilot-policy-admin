namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// The stable codes of the phase-2 rules, in the shape <c>area.code</c> a caller branches on and the user
/// interface translates (docs/phase2-domain.md §10).
/// </summary>
/// <remarks>
/// <para>
/// A code is the contract of a refusal: the user interface maps it to a resource key, a test asserts it,
/// and a caller branches on it. The codes of the phase-1 rules are reused unchanged where a version is
/// validated — <see cref="Policies.PolicyRuleCodes"/> is the vocabulary there, not a second copy of it.
/// </para>
/// <para>
/// The holder of a rule is named in docs/phase2-domain.md §10: the aggregate refuses the request, the
/// store refuses the write, or the application refuses the command it could not complete. The code does
/// not change with the holder, so a test does not care which layer said no.
/// </para>
/// </remarks>
public static class RegistryRuleCodes
{
    // The policy and the registry (§10.1).
    /// <summary>A transition that is not in the table of the statuses, or an operation on a cancelled policy.</summary>
    public const string StatusInvalid = "policy.status_invalid";

    /// <summary>An endorsement of a policy that is not issued.</summary>
    public const string NotIssued = "policy.not_issued";

    /// <summary>An endorsement or a cancellation outside the days the policy covers.</summary>
    public const string NotInForce = "policy.not_in_force";

    /// <summary>A change to a field the policy fixes at issue.</summary>
    public const string Immutable = "policy.immutable";

    /// <summary>A delete of a policy, a version, an endorsement or a transaction.</summary>
    public const string NotDeletable = "policy.not_deletable";

    /// <summary>A policy number that is already in the registry.</summary>
    public const string NumberDuplicate = "policy.number_duplicate";

    /// <summary>A registry policy that does not hold version 1 and its new-business transaction.</summary>
    public const string RegistryIncomplete = "policy.registry_incomplete";

    /// <summary>An identity the registry does not hold.</summary>
    public const string NotFound = "policy.not_found";

    /// <summary>A line or catalog version the application does not carry.</summary>
    public const string CatalogUnknown = "registry.catalog_unknown";

    // The version (§10.2).
    /// <summary>A version number that is not the previous number plus one, or that already exists.</summary>
    public const string VersionNumberInvalid = "version.number_invalid";

    /// <summary>A version that takes effect on a day the term or the version chain does not allow.</summary>
    public const string VersionEffectiveDateInvalid = "version.effective_date_invalid";

    /// <summary>A version without a named insured, an insured object, a coverage or a premium.</summary>
    public const string VersionContentIncomplete = "version.content_incomplete";

    /// <summary>An update, a replacement or a delete of a stored version.</summary>
    public const string VersionImmutable = "version.immutable";

    /// <summary>A version priced with another catalog version than the one the policy is pinned to.</summary>
    public const string VersionCatalogMismatch = "version.catalog_mismatch";

    /// <summary>A version premium that is not the period amount of its snapshot.</summary>
    public const string VersionPremiumMismatch = "version.premium_mismatch";

    /// <summary>No version at all, or a current version number that is not the highest one.</summary>
    public const string VersionCurrentInvalid = "version.current_invalid";

    // The endorsement (§10.3).
    /// <summary>An endorsement with no items.</summary>
    public const string EndorsementEmpty = "endorsement.empty";

    /// <summary>An item whose target does not follow from the two versions, or names an unknown code.</summary>
    public const string EndorsementItemInvalid = "endorsement.item_invalid";

    /// <summary>The same target twice in one endorsement.</summary>
    public const string EndorsementDuplicateTarget = "endorsement.duplicate_target";

    /// <summary>An item that would change a field the policy fixes at issue.</summary>
    public const string EndorsementFieldForbidden = "endorsement.field_forbidden";

    /// <summary>An effective date other than the day the endorsement is applied, or outside the version chain.</summary>
    public const string EndorsementEffectiveDateInvalid = "endorsement.effective_date_invalid";

    /// <summary>The resulting version fails a rule no phase-1 code names.</summary>
    public const string EndorsementVersionInvalid = "endorsement.version_invalid";

    /// <summary>A reason outside the list, or <c>OTHER</c> without the text it requires.</summary>
    public const string EndorsementReasonInvalid = "endorsement.reason_invalid";

    /// <summary>An edit or a reversal of an applied endorsement.</summary>
    public const string EndorsementImmutable = "endorsement.immutable";

    /// <summary>An auto policy that would keep no driver.</summary>
    public const string DriverLastRemoved = "driver.last_removed";

    /// <summary>A policy that would keep no insured object.</summary>
    public const string ObjectLastRemoved = "object.last_removed";

    /// <summary>The vehicle identification number of an added vehicle is insured on another policy in force.</summary>
    public const string VinAlreadyInsured = "object.vin_already_insured";

    // The transaction (§10.4).
    /// <summary>An update or a delete of a stored transaction.</summary>
    public const string TransactionImmutable = "transaction.immutable";

    /// <summary>A sequence that is not the previous plus one, or that already exists.</summary>
    public const string TransactionSequenceInvalid = "transaction.sequence_invalid";

    /// <summary>An unknown type, or a type without the detail it requires.</summary>
    public const string TransactionTypeInvalid = "transaction.type_invalid";

    /// <summary>A transaction without a date, a type, an effective date, an amount or a description.</summary>
    public const string TransactionFieldMissing = "transaction.field_missing";

    /// <summary>A transaction date that runs backwards, or an effective date the type does not allow.</summary>
    public const string TransactionDateInvalid = "transaction.date_invalid";

    /// <summary>A change in premium that is not the formula of the version chain.</summary>
    public const string TransactionPremiumMismatch = "transaction.premium_mismatch";

    /// <summary>A transaction after a cancellation.</summary>
    public const string TransactionAfterCancellation = "transaction.after_cancellation";

    /// <summary>A version without its transaction, or a version-creating transaction without its version.</summary>
    public const string TransactionOrphan = "transaction.orphan";

    // The cancellation (§10.5).
    /// <summary>A second cancellation of the same policy.</summary>
    public const string CancellationAlreadyCancelled = "cancellation.already_cancelled";

    /// <summary>A reason outside the list, or a reason that requires a text without one.</summary>
    public const string CancellationReasonInvalid = "cancellation.reason_invalid";

    /// <summary>A refund that is not the unearned premium at the cancellation date.</summary>
    public const string CancellationRefundMismatch = "cancellation.refund_mismatch";

    /// <summary>The storage of the browser refused to read or write.</summary>
    public const string StorageUnavailable = "storage.unavailable";
}
