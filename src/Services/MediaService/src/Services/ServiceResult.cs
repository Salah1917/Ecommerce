namespace MediaService.Api.Services;

/// <summary>
/// Small result envelope so controllers can map failures to ProblemDetails
/// without throwing.
/// </summary>
public sealed class ServiceResult<T>
{
    private ServiceResult(bool succeeded, T? value, int statusCode, string? error)
    {
        Succeeded = succeeded;
        Value = value;
        StatusCode = statusCode;
        Error = error;
    }

    public bool Succeeded { get; }

    public T? Value { get; }

    public int StatusCode { get; }

    public string? Error { get; }

    public static ServiceResult<T> Ok(T value) =>
        new(true, value, StatusCodes.Status200OK, null);

    public static ServiceResult<T> Fail(int statusCode, string error) =>
        new(false, default, statusCode, error);

    public static ServiceResult<T> Validation(string error) =>
        Fail(StatusCodes.Status422UnprocessableEntity, error);

    public static ServiceResult<T> NotFound(string error) =>
        Fail(StatusCodes.Status404NotFound, error);
}
