namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>The kind of party a policy is written for (docs/policy-document.md §2, parties).</summary>
public enum PartyType
{
    /// <summary>A natural person.</summary>
    Individual = 0,

    /// <summary>A legal person.</summary>
    Organization = 1,
}

/// <summary>
/// The roles a party holds on one policy (docs/policy-document.md §2, parties).
/// </summary>
/// <remarks>
/// The roles are a set, so the enum is a bit mask: a party that is both the named insured and the driver
/// carries <see cref="NamedInsured"/> and <see cref="Driver"/>. A party with no role does not exist.
/// </remarks>
[Flags]
public enum PartyRoles
{
    /// <summary>No role: a party in that state is incomplete, not a party without a role.</summary>
    None = 0,

    /// <summary>The insured named on the policy; exactly one party holds it.</summary>
    NamedInsured = 1,

    /// <summary>An insured named jointly with the named insured.</summary>
    JointInsured = 2,

    /// <summary>A person who may drive the insured vehicle.</summary>
    Driver = 4,

    /// <summary>A party insured in addition to the named insured.</summary>
    AdditionalInsured = 8,

    /// <summary>The mortgagee or loss payee of a leased or financed object.</summary>
    MortgageeLossPayee = 16,

    /// <summary>The party a benefit is paid to.</summary>
    Beneficiary = 32,

    /// <summary>The agent who produced the policy.</summary>
    Agent = 64,
}

/// <summary>
/// A party of the policy in the roles it holds (docs/policy-document.md §2, parties).
/// </summary>
/// <remarks>
/// A party is an immutable value of the draft: an edit replaces it, and <see cref="Policy.SetParty"/> is
/// the only way in. <see cref="PartyId"/> is the identity — two parties with the same id are the same
/// party, and the aggregate cannot hold both.
/// </remarks>
public sealed record Party
{
    /// <summary>The stable identity of the party inside the policy.</summary>
    public required Guid PartyId { get; init; }

    /// <summary>Whether the party is a natural or a legal person.</summary>
    public required PartyType Type { get; init; }

    /// <summary>The roles the party holds on this policy; at least one.</summary>
    public required PartyRoles Roles { get; init; }

    /// <summary>Full name of a natural person.</summary>
    public string? FullName { get; init; }

    /// <summary>Legal name of an organization.</summary>
    public string? LegalName { get; init; }

    /// <summary>Personal code or registration number; masked wherever it leaves the application.</summary>
    public string? Identifier { get; init; }

    /// <summary>Date of birth; required of a natural person and of a driver.</summary>
    public DateOnly? DateOfBirth { get; init; }

    /// <summary>Contact e-mail of the party.</summary>
    public string? Email { get; init; }

    /// <summary>Contact phone of the party, in international form.</summary>
    public string? Phone { get; init; }

    /// <summary>Postal address of the party.</summary>
    public Address? Address { get; init; }

    /// <summary>Driving licence number; a driver carries one.</summary>
    public string? LicenseNumber { get; init; }

    /// <summary>Country that issued the driving licence.</summary>
    public string? LicenseCountry { get; init; }

    /// <summary>Date the driving licence was first issued; the base of the driving experience.</summary>
    public DateOnly? LicenseSince { get; init; }

    /// <summary>VAT number of an organization.</summary>
    public string? VatNumber { get; init; }
}
