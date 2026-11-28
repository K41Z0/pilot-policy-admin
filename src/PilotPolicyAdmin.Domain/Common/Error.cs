namespace PilotPolicyAdmin.Domain.Common;

/// <summary>
/// A failure: a stable <see cref="ErrorCode"/> and a message for diagnostics. The user interface shows
/// the code's resource text, never the message (ARCHITECTURE.md §4.14).
/// </summary>
/// <param name="Code">The stable code a caller branches on.</param>
/// <param name="Message">A developer-facing description; not shown to the user.</param>
public sealed record Error(ErrorCode Code, string Message)
{
    /// <summary>Creates a failure from a code, for example <c>Error.Of("policy.not_found", "...")</c>.</summary>
    public static Error Of(string code, string message) => new(ErrorCode.Create(code), message);

    public override string ToString() => $"{Code}: {Message}";
}
