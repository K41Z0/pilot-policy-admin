using PilotPolicyAdmin.Domain.Lines;

namespace PilotPolicyAdmin.Domain.Policies;

public static partial class PolicyValidator
{
    /// <summary>
    /// The insured objects: at least one, of the kind the line insures, with the details the document
    /// requires, and with a vehicle identification number a vehicle can carry.
    /// </summary>
    private static IEnumerable<PolicyIssue> CheckObjects(Policy policy, LineDefinition line, PolicyStatus stage)
    {
        if (policy.Objects.Count == 0)
        {
            yield return Block(PolicyRuleCodes.ObjectMissing);
            yield break;
        }

        foreach (InsuredObject insuredObject in policy.Objects)
        {
            if (insuredObject.ObjectType != line.SubjectType)
            {
                yield return Block(PolicyRuleCodes.ObjectTypeMismatch, line.SubjectType.ToString(), insuredObject.ObjectId);
                continue;
            }

            foreach (PolicyIssue issue in CheckObjectDetails(policy, insuredObject))
            {
                yield return issue;
            }
        }

        IEnumerable<IGrouping<string, Vehicle>> repeatedVins = policy.Objects
            .OfType<Vehicle>()
            .Where(vehicle => !IsBlank(vehicle.Vin))
            .GroupBy(vehicle => vehicle.Vin!, StringComparer.Ordinal)
            .Where(vinGroup => vinGroup.Count() > 1);

        foreach (IGrouping<string, Vehicle> vinGroup in repeatedVins)
        {
            yield return Warn(PolicyRuleCodes.DuplicateVin, vinGroup.Key);
        }
    }

    private static IEnumerable<PolicyIssue> CheckObjectDetails(Policy policy, InsuredObject insuredObject) => insuredObject switch
    {
        Vehicle vehicle => CheckVehicle(vehicle),
        PropertyLocation location => CheckPropertyLocation(location),
        Trip trip => CheckTrip(policy, trip),
        _ => [],
    };

    private static IEnumerable<PolicyIssue> CheckVehicle(Vehicle vehicle)
    {
        if (!IsVin(vehicle.Vin))
        {
            yield return Block(PolicyRuleCodes.VinInvalid, vehicle.Vin, vehicle.ObjectId);
        }

        if (IsBlank(vehicle.Make))
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "make", vehicle.ObjectId);
        }

        if (IsBlank(vehicle.Model))
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "model", vehicle.ObjectId);
        }

        if (vehicle.Year is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "year", vehicle.ObjectId);
        }

        if (vehicle.Usage is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "usage", vehicle.ObjectId);
        }
    }

    private static IEnumerable<PolicyIssue> CheckPropertyLocation(PropertyLocation location)
    {
        if (location.ReplacementCost is not > 0m)
        {
            yield return Block(PolicyRuleCodes.ReplacementCostInvalid, location.ExternalRef, location.ObjectId);
        }

        if (location.ConstructionType is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "constructionType", location.ObjectId);
        }

        if (location.YearBuilt is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "yearBuilt", location.ObjectId);
        }

        if (location.ProtectionClass is not (>= 1 and <= 10))
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "protectionClass", location.ObjectId);
        }

        if (location.Occupancy is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "occupancy", location.ObjectId);
        }

        if (location.Usage is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "usage", location.ObjectId);
        }

        if (!IsComplete(location.Address))
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "address", location.ObjectId);
        }
    }

    private static IEnumerable<PolicyIssue> CheckTrip(Policy policy, Trip trip)
    {
        if (trip.StartDate is not { } start || trip.EndDate is not { } end)
        {
            yield return Block(PolicyRuleCodes.TripDatesInvalid, "missing", trip.ObjectId);
        }
        else if (start >= end)
        {
            yield return Block(PolicyRuleCodes.TripDatesInvalid, "order", trip.ObjectId);
        }

        if (trip.TripCost is not >= 0m)
        {
            yield return Block(PolicyRuleCodes.TripCostInvalid, trip.ExternalRef, trip.ObjectId);
        }

        if (trip.TripType is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "tripType", trip.ObjectId);
        }

        if (trip.Purpose is null)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "purpose", trip.ObjectId);
        }

        if (trip.DestinationCountries.Count == 0)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "destinationCountries", trip.ObjectId);
        }

        if (trip.TravellerPartyIds.Count == 0)
        {
            yield return Block(PolicyRuleCodes.ObjectDetailsMissing, "travellers", trip.ObjectId);
        }

        foreach (Guid travellerId in trip.TravellerPartyIds.Where(travellerId => policy.FindParty(travellerId) is null))
        {
            yield return Block(PolicyRuleCodes.TravellerUnknown, travellerId.ToString(), trip.ObjectId);
        }
    }

    /// <summary>
    /// A vehicle identification number: seventeen characters, no I, O or Q. Checked here rather than by a
    /// regular expression because the alphabet is the rule, and a value a reader typed is not a reason to
    /// start a regex engine.
    /// </summary>
    private static bool IsVin(string? vin)
    {
        if (vin is not { Length: 17 })
        {
            return false;
        }

        return vin.All(character =>
            char.IsAsciiDigit(character)
            || (char.IsAsciiLetterUpper(character) && character is not ('I' or 'O' or 'Q')));
    }
}
