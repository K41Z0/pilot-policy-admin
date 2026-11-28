using System.Globalization;
using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.Infrastructure.Mock.Runtime;

/// <summary>
/// The quote and policy numbers of the pilot: a six-digit sequence per line and year, counted in memory
/// (docs/policy-document.md §3).
/// </summary>
/// <remarks>
/// Uniqueness is owned by the running application, not by the document, and the mock runs in one browser, so
/// a counter is enough. The number's shape is the domain's (<see cref="PolicyNumberFormat"/>): the aggregate
/// refuses a number of another shape, which keeps a wrong adapter from publishing a wrong identity.
/// </remarks>
public sealed class PolicyNumberGenerator : IPolicyNumberGenerator
{
    private readonly Dictionary<string, int> _sequences = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public string NextQuoteNumber(string lobCode, int year) =>
        $"Q-{LineKey(lobCode)}-{year.ToString("0000", CultureInfo.InvariantCulture)}-{Next(lobCode, year):000000}";

    /// <inheritdoc />
    public string NextPolicyNumber(string lobCode, int year) =>
        $"{LineKey(lobCode)}-{year.ToString("0000", CultureInfo.InvariantCulture)}-{Next(lobCode, year):000000}";

    /// <summary>The next number of the sequence of a line and a year.</summary>
    private int Next(string lobCode, int year)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lobCode);

        string key = $"{lobCode}/{year.ToString(CultureInfo.InvariantCulture)}";
        _sequences.TryGetValue(key, out int last);
        int next = last + 1;
        _sequences[key] = next;
        return next;
    }

    /// <summary>The line as the number names it: <c>LOB_AUTO</c> is <c>AUTO</c>.</summary>
    private static string LineKey(string lobCode) => lobCode.StartsWith("LOB_", StringComparison.Ordinal)
        ? lobCode["LOB_".Length..]
        : lobCode;
}
