using PilotPolicyAdmin.Application.Abstractions;

namespace PilotPolicyAdmin.UI.Tests.Registry;

/// <summary>
/// A clock the test sets: the day the readings of the registry are taken on, and the moments a seeded policy
/// records.
/// </summary>
/// <param name="now">The current moment, in UTC.</param>
internal sealed class FixedClock(DateTimeOffset now) : IClock
{
    /// <inheritdoc />
    public DateTimeOffset Now { get; } = now;

    /// <inheritdoc />
    public DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);
}
