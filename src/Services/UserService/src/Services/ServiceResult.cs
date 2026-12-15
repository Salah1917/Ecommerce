using UserService.Api.Contracts;

namespace UserService.Api.Services;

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

/// <summary>
/// 30-second distributed cache for profile responses.
/// </summary>
public interface IProfileCache
{
    Task<ProfileResponse?> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task SetAsync(Guid userId, ProfileResponse profile, CancellationToken cancellationToken);

    Task RemoveAsync(Guid userId, CancellationToken cancellationToken);
}
