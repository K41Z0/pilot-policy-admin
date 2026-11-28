namespace PilotPolicyAdmin.Domain.Common;

/// <summary>
/// A stable error identifier of the shape <c>area.code</c>, for example <c>policy.not_found</c>.
/// Callers and the user interface branch on the code; the message is for a log or a failure report.
/// </summary>
public sealed record ErrorCode
{
    private ErrorCode(string value) => Value = value;

    /// <summary>The code itself, for example <c>rating.config_invalid</c>.</summary>
    public string Value { get; }

    /// <summary>Creates a code. A blank code is a programming error, not a runtime condition.</summary>
    /// <exception cref="ArgumentException">The value is null, empty or white space.</exception>
    public static ErrorCode Create(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return new ErrorCode(value);
    }

    public override string ToString() => Value;
}
