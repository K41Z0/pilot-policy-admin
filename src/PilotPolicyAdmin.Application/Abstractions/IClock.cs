namespace PilotPolicyAdmin.Application.Abstractions;

/// <summary>
/// The clock of the application: the moments and the days a use case records
/// (ARCHITECTURE.md §4.8 — a use case never reads the machine clock itself).
/// </summary>
/// <remarks>
/// A port rather than <see cref="DateTimeOffset.UtcNow"/> at the call site, because a moment of a policy
/// is part of its document: a test with a fixed clock reproduces a document, and a machine that moves its
/// clock does not rewrite a quote.
/// </remarks>
public interface IClock
{
    /// <summary>The current moment, in UTC.</summary>
    DateTimeOffset Now { get; }

    /// <summary>The current day, in UTC.</summary>
    DateOnly Today { get; }
}
