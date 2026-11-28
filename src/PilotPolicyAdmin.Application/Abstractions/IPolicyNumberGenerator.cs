namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The numbers a policy is given: the quote number at creation and the policy number at bind
/// (docs/policy-document.md §3).
/// </summary>
/// <remarks>
/// A port, because uniqueness is owned by the running application and not by the document: the mock
/// adapter counts in memory, and a backend adapter will ask the server. The shape of the number is the
/// domain's (<c>PolicyNumberFormat</c>), so an adapter that returns anything else is refused by the
/// aggregate rather than published.
/// </remarks>
public interface IPolicyNumberGenerator
{
    /// <summary>The next quote number of a line and the year of the quote, for example <c>Q-AUTO-2026-000417</c>.</summary>
    /// <param name="lobCode">The line code, for example <c>LOB_AUTO</c>.</param>
    /// <param name="year">The year of the quote.</param>
    string NextQuoteNumber(string lobCode, int year);

    /// <summary>The next policy number of a line and the year of the bind, for example <c>AUTO-2026-000417</c>.</summary>
    /// <param name="lobCode">The line code, for example <c>LOB_AUTO</c>.</param>
    /// <param name="year">The year of the bind.</param>
    string NextPolicyNumber(string lobCode, int year);
}
