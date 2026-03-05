namespace Grafx.Core.Models;

public sealed record Result<T>
{
    public T? Value { get; init; }
    public string? Error { get; init; }
    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new() { Value = value };
    public static Result<T> Fail(string error) => new() { Error = error };
}

public sealed record Result
{
    public string? Error { get; init; }
    public bool IsSuccess => Error is null;

    public static Result Ok() => new();
    public static Result Fail(string error) => new() { Error = error };
}
