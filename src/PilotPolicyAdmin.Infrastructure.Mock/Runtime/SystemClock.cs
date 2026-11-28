using PilotPolicyAdmin.Application.Abstractions;

namespace PilotPolicyAdmin.Infrastructure.Mock.Runtime;

/// <summary>
/// The clock of the running application: the machine's clock, in UTC.
/// </summary>
/// <remarks>
/// The one place a moment is read from the machine. Everything above sees <see cref="IClock"/>, so a test
/// fixes the time of a quote and a document built twice is the same document.
/// </remarks>
public sealed class SystemClock : IClock
{
    /// <inheritdoc />
    public DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <inheritdoc />
    public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
}
