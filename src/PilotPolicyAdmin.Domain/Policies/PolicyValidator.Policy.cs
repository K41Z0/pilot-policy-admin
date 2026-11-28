using System.Globalization;
using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

public static partial class PolicyValidator
{
    /// <summary>
    /// The draft against its line: one line, one catalog version, one currency, and the policy form the
    /// line needs.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckPolicy(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        if (!string.Equals(policy.LobCode, line.Code, StringComparison.Ordinal))
        {
            yield return Block(PolicyRuleCodes.LineMismatch, line.Code);
        }

        if (policy.CatalogVersion != line.CatalogVersion)
        {
            yield return Block(PolicyRuleCodes.CatalogMismatch, Number(line.CatalogVersion));
        }

        if (!string.Equals(policy.Currency, line.Currency, StringComparison.Ordinal))
        {
            yield return Block(PolicyRuleCodes.CurrencyMismatch, line.Currency);
        }

        bool needsForm = line.SubjectType == InsuredObjectType.PropertyLocation;
        if ((needsForm && policy.Form is null) || (!needsForm && policy.Form is not null))
        {
            yield return Block(PolicyRuleCodes.FormInvalid, policy.Form is null ? "missing" : policy.Form.Value.ToString());
        }
    }

    /// <summary>
    /// The term of the policy: the cover runs forward, a line that sells a year of cover sells a year of
    /// cover, the quote is not dated after the cover starts, and a trip is inside the cover it buys.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckTerm(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        if (policy.ExpirationDate <= policy.EffectiveDate)
        {
            yield return Block(PolicyRuleCodes.TermInvalid, "expiration");
        }
        else if (line.SubjectType != InsuredObjectType.Trip && policy.ExpirationDate != policy.EffectiveDate.AddYears(1))
        {
            yield return Block(PolicyRuleCodes.TermInvalid, "term");
        }

        if (policy.QuoteDate > policy.EffectiveDate)
        {
            yield return Block(PolicyRuleCodes.QuoteDateInvalid, policy.EffectiveDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (line.SubjectType != InsuredObjectType.Trip)
        {
            yield break;
        }

        foreach (Trip trip in policy.Objects.OfType<Trip>())
        {
            if (trip.StartDate is not { } start || trip.EndDate is not { } end)
            {
                continue;
            }

            if (policy.EffectiveDate > start)
            {
                yield return Block(PolicyRuleCodes.TravelCoverageInvalid, "start", trip.ObjectId);
            }

            if (policy.ExpirationDate < end)
            {
                yield return Block(PolicyRuleCodes.TravelCoverageInvalid, "end", trip.ObjectId);
            }
        }
    }

    /// <summary>
    /// The moments of the document run forward: a policy is not bound before its last change, and not
    /// issued before it was bound or after its last change.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckMoments(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        if (policy.BoundAt is { } boundAt && boundAt > policy.UpdatedAt)
        {
            yield return Block(PolicyRuleCodes.MomentInvalid, "boundAt");
        }

        if (policy.Status != PolicyStatus.Issued && stage != PolicyStatus.Issued)
        {
            yield break;
        }

        if (policy.IssuedAt is not { } issuedAt)
        {
            yield return Block(PolicyRuleCodes.MomentInvalid, "issuedAt");
        }
        else if (policy.BoundAt is not { } bound || issuedAt < bound || issuedAt > policy.UpdatedAt)
        {
            yield return Block(PolicyRuleCodes.MomentInvalid, "issuedAt");
        }
    }
}
