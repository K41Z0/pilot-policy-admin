using System.Globalization;

namespace PilotPolicyAdmin.Domain.Policies;

/// <summary>
/// The shape of the two numbers a policy carries (docs/policy-document.md §3): the quote number
/// <c>Q-AUTO-2026-000417</c> while it is a quote, and the policy number <c>AUTO-2026-000417</c> once it
/// is bound — the line without its <c>LOB_</c> prefix, the year, and a six-digit sequence.
/// </summary>
/// <remarks>
/// The format is checked here, in the domain, because the line segment of the number is the line of the
/// policy: a number of another line would describe another contract. Uniqueness of a sequence is owned
/// by the running application, which knows every number it has issued.
/// </remarks>
public static class PolicyNumberFormat
{
    private const string QuotePrefix = "Q";
    private const string LinePrefix = "LOB_";
    private const int YearDigits = 4;
    private const int SequenceDigits = 6;

    /// <summary>The line segment of a policy number, for example <c>AUTO</c> for <c>LOB_AUTO</c>.</summary>
    /// <exception cref="ArgumentException">The line code is null, empty or white space.</exception>
    public static string LineSegment(string lobCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lobCode);
        return lobCode.StartsWith(LinePrefix, StringComparison.Ordinal) ? lobCode[LinePrefix.Length..] : lobCode;
    }

    /// <summary>The quote number of a new quote, for example <c>Q-AUTO-2026-000417</c>.</summary>
    public static string QuoteNumber(string lobCode, int year, int sequence) =>
        Compose(lobCode, QuotePrefix, year, sequence);

    /// <summary>The policy number assigned at bind, for example <c>AUTO-2026-000417</c>.</summary>
    public static string PolicyNumber(string lobCode, int year, int sequence) =>
        Compose(lobCode, prefix: null, year, sequence);

    /// <summary>Whether the value is a quote number of this line, and of this year when one is given.</summary>
    public static bool IsQuoteNumber(string? number, string lobCode, int? year = null) =>
        IsNumber(number, QuotePrefix, lobCode, year);

    /// <summary>Whether the value is a policy number of this line, and of this year when one is given.</summary>
    public static bool IsPolicyNumber(string? number, string lobCode, int? year = null) =>
        IsNumber(number, quotePrefix: null, lobCode, year);

    private static string Compose(string lobCode, string? prefix, int year, int sequence)
    {
        string line = LineSegment(lobCode);
        string yearPart = Format(year, YearDigits);
        string sequencePart = Format(sequence, SequenceDigits);
        return prefix is null
            ? $"{line}-{yearPart}-{sequencePart}"
            : $"{prefix}-{line}-{yearPart}-{sequencePart}";
    }

    private static bool IsNumber(string? number, string? quotePrefix, string lobCode, int? year)
    {
        if (string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(lobCode))
        {
            return false;
        }

        string[] parts = number.Split('-');
        int offset = quotePrefix is null ? 0 : 1;
        if (parts.Length != offset + 3)
        {
            return false;
        }

        if (quotePrefix is not null && !string.Equals(parts[0], quotePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return string.Equals(parts[offset], LineSegment(lobCode), StringComparison.Ordinal)
            && IsDigits(parts[offset + 1], YearDigits)
            && (year is null || string.Equals(parts[offset + 1], Format(year.Value, YearDigits), StringComparison.Ordinal))
            && IsDigits(parts[offset + 2], SequenceDigits);
    }

    private static string Format(int value, int digits) => value.ToString($"D{digits}", CultureInfo.InvariantCulture);

    private static bool IsDigits(string value, int length) =>
        value.Length == length && value.All(char.IsAsciiDigit);
}
