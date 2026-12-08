using System.Diagnostics.CodeAnalysis;

namespace DanskAdresseMcp.Common;

/// <summary>UnusableRecord: the API answered, but with a record we can't use (unreadable, or no usable coordinate).</summary>
public enum ErrorKind { InvalidInput, NotFound, Upstream, UnusableRecord, Timeout }

/// <summary>What went wrong, worded so that the caller can fix it. Input: which of several inputs failed, if known.</summary>
public sealed record Error(ErrorKind Kind, string Message, string? Input = null);

/// <summary>Either a value or an error. Expected failures are values, not exceptions.</summary>
public readonly record struct Result<T>
{
    // Only Ok sets this, so default(Result<T>) is a failure rather than a success without a value.
    private readonly bool _isOk;
    private readonly Error? _error;

    private Result(bool isOk, T? value, Error? error) => (_isOk, Value, _error) = (isOk, value, error);

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsOk => _isOk;

    public T? Value { get; }

    /// <summary>Null exactly when <see cref="IsOk"/>; a default result reports that it was never set.</summary>
    public Error? Error => _isOk ? null : _error ?? NotSet;

    private static readonly Error NotSet = new(ErrorKind.Upstream, "Internal error: the operation produced no result.");

    public static Result<T> Ok(T value) => new(true, value, null);

    public static Result<T> Fail(ErrorKind kind, string message) => new(false, default, new Error(kind, message));

    public static Result<T> Fail(Error error) => new(false, default, error);
}
