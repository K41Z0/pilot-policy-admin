namespace PilotPolicyAdmin.Domain.Common;

/// <summary>
/// The outcome of an operation: success, or a failure carrying an <see cref="Error"/>. The factories
/// live on this type and produce both shapes, so a success infers its value type
/// (<c>Result.Success(order)</c>) and a failure names it (<c>Result.Failure&lt;Order&gt;(error)</c>).
/// </summary>
public sealed class Result
{
    private Result(Error? error) => Error = error;

    /// <summary>The failure, or <see langword="null"/> on success.</summary>
    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public bool IsFailure => Error is not null;

    /// <summary>The success of an operation that produces no value.</summary>
    public static Result Success() => new(error: null);

    /// <summary>The success of an operation that produces a <typeparamref name="T"/>.</summary>
    public static Result<T> Success<T>(T value) => new(value, error: null);

    /// <summary>The failure of an operation that produces no value.</summary>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result(error);
    }

    /// <summary>The failure of an operation that produces a <typeparamref name="T"/>.</summary>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static Result<T> Failure<T>(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(default!, error);
    }
}

/// <summary>
/// The outcome of an operation that produces a <typeparamref name="T"/>. Reading <see cref="Value"/> of
/// a failed result is a programming error and throws; use <see cref="Result"/> to create one.
/// </summary>
public sealed class Result<T>
{
    private readonly T _value;

    internal Result(T value, Error? error)
    {
        _value = value;
        Error = error;
    }

    /// <summary>The failure, or <see langword="null"/> on success.</summary>
    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public bool IsFailure => Error is not null;

    /// <summary>The value of a successful result.</summary>
    /// <exception cref="InvalidOperationException">The result is a failure.</exception>
    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException($"A failed result has no value: {Error}");
}
