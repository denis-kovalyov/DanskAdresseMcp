using System.Diagnostics.CodeAnalysis;

namespace DanskAdresseMcp.Common;

/// <summary>UnusableRecord: the API answered, but with a record we can't use (unreadable, or no usable coordinate).</summary>
public enum ErrorKind { InvalidInput, NotFound, Upstream, UnusableRecord, Timeout }

/// <summary>What went wrong, worded so that the caller can fix it. Input: which of several inputs failed, if known.</summary>
public sealed record Error(ErrorKind Kind, string Message, string? Input = null);

/// <summary>Either a value or an error. Expected failures are values, not exceptions.</summary>
public readonly record struct Result<T>(T? Value, Error? Error)
{
    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsOk => Error is null;

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(ErrorKind kind, string message) => new(default, new Error(kind, message));

    public static Result<T> Fail(Error error) => new(default, error);
}
