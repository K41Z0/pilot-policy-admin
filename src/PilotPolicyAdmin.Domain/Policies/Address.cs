namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>A postal address of a party or of a property location (docs/policy-schema-v1.json, address).</summary>
/// <param name="Country">ISO 3166-1 alpha-2 country code.</param>
/// <param name="City">City or town.</param>
/// <param name="Street">Street and building, with the apartment where there is one.</param>
/// <param name="PostalCode">Postal code as the country writes it.</param>
public sealed record Address(string Country, string City, string Street, string PostalCode);
