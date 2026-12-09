namespace MDMS.Application.Common;

public enum ResultStatus
{
    Ok,
    Created,
    Accepted,
    Invalid,
    NotFound,
    Forbidden,
    Conflict
}

// Outcome of an application use case. Controllers map it to an HTTP status.
public sealed record ServiceResult<T>(
    ResultStatus Status,
    T? Value,
    string? Message = null)
{
    public bool IsSuccess =>
        Status == ResultStatus.Ok ||
        Status == ResultStatus.Created ||
        Status == ResultStatus.Accepted;

    public static ServiceResult<T> Ok(T value) =>
        new(ResultStatus.Ok, value);

    public static ServiceResult<T> Created(T value) =>
        new(ResultStatus.Created, value);

    public static ServiceResult<T> Accepted(T value, string? message = null) =>
        new(ResultStatus.Accepted, value, message);

    public static ServiceResult<T> Invalid(string message) =>
        new(ResultStatus.Invalid, default, message);

    public static ServiceResult<T> NotFound(string message) =>
        new(ResultStatus.NotFound, default, message);

    public static ServiceResult<T> Forbidden(string message) =>
        new(ResultStatus.Forbidden, default, message);

    public static ServiceResult<T> Conflict(string message) =>
        new(ResultStatus.Conflict, default, message);
}

public record PagedResult<T>(
    List<T> Items,
    int Total,
    int Page,
    int PageSize);
