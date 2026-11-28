using System.Globalization;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

public static partial class PolicyValidator
{
    /// <summary>
    /// The parties of the draft: at least one, exactly one named insured, each in a role, and each in the
    /// fields of its type.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckParties(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        if (policy.Parties.Count == 0)
        {
            yield return Block(PolicyRuleCodes.PartyMissing);
            yield break;
        }

        int namedInsured = policy.Parties.Count(party => party.Roles.HasFlag(PartyRoles.NamedInsured));
        if (namedInsured != 1)
        {
            yield return Block(PolicyRuleCodes.NamedInsuredCount, namedInsured.ToString(CultureInfo.InvariantCulture));
        }

        foreach (Party party in policy.Parties)
        {
            if (party.Roles == PartyRoles.None)
            {
                yield return Block(PolicyRuleCodes.PartyRoleMissing, party.Type.ToString(), party.PartyId);
            }

            bool carriesFieldsOfTheOtherType = party.Type == PartyType.Individual
                ? party.LegalName is not null || party.VatNumber is not null
                : party.FullName is not null || party.DateOfBirth is not null;
            if (carriesFieldsOfTheOtherType)
            {
                yield return Block(PolicyRuleCodes.PartyTypeFields, party.Type.ToString(), party.PartyId);
            }
        }
    }

    /// <summary>
    /// The completeness a bound policy needs: a name, an identifier and an address for every party, and a
    /// date of birth and a licence since-date for a driver.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckPartyIdentity(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        foreach (Party party in policy.Parties)
        {
            bool missingName = party.Type == PartyType.Individual ? IsBlank(party.FullName) : IsBlank(party.LegalName);
            if (missingName || IsBlank(party.Identifier) || !IsComplete(party.Address))
            {
                yield return Block(PolicyRuleCodes.PartyIdentityMissing, MissingPartyDetail(party, missingName), party.PartyId);
            }

            if (party.Roles.HasFlag(PartyRoles.Driver) && (party.DateOfBirth is null || party.LicenseSince is null))
            {
                yield return Block(PolicyRuleCodes.DriverIncomplete, party.Type.ToString(), party.PartyId);
            }
        }
    }

    /// <summary>The first detail a party is missing, for the reader and for the test.</summary>
    private static string MissingPartyDetail(Party party, bool missingName)
    {
        if (missingName)
        {
            return "name";
        }

        return IsBlank(party.Identifier) ? "identifier" : "address";
    }

    private static bool IsComplete(Address? address) =>
        address is not null
        && !IsBlank(address.Country)
        && !IsBlank(address.City)
        && !IsBlank(address.Street)
        && !IsBlank(address.PostalCode);
}
