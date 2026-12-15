namespace AuthService.Api.Security;

/// <summary>
/// Name and path of the httpOnly refresh-token cookie. The path keeps the cookie
/// scoped to Auth endpoints so other services never receive it.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "refresh_token";

    public const string Path = "/api/auth";
}
