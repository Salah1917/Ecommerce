namespace ProductService.Api.Services;

/// <summary>
/// Minimal operation result mapped to HTTP by controllers.
/// </summary>
public sealed record ServiceResult<T>(int StatusCode, T? Value, string? Error)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;

    public static ServiceResult<T> Ok(T value) => new(200, value, null);

    public static ServiceResult<T> Created(T value) => new(201, value, null);

    public static ServiceResult<T> Fail(int statusCode, string error) =>
        new(statusCode, default, error);
}
