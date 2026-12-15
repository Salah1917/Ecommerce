using System.Globalization;
using System.Security.Claims;
using AuthService.Api.Contracts;
using AuthService.Api.Security;
using AuthService.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Ecommerce.ServiceDefaults.Options;

namespace AuthService.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting(AuthRateLimitPolicies.Auth)]
public sealed class AuthController : ControllerBase
{
    private readonly AuthManager _auth;
    private readonly JwtOptions _jwtOptions;

    public AuthController(AuthManager auth, IOptions<JwtOptions> jwtOptions)
    {
        _auth = auth;
        _jwtOptions = jwtOptions.Value;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.RegisterAsync(
            request, RemoteIpAddress, cancellationToken);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : ProblemFor(result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.LoginAsync(
            request, RemoteIpAddress, UserAgent, cancellationToken);

        if (!result.Succeeded)
        {
            return ProblemFor(result);
        }

        var value = result.Value!;
        SetRefreshCookie(value.RefreshToken, value.RefreshTokenExpiresAt);

        return Ok(new AccessTokenResponse(
            value.AccessToken,
            "Bearer",
            SecondsUntil(value.AccessTokenExpiresAt),
            value.User));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var rawToken = Request.Cookies[RefreshTokenCookie.Name];
        var result = await _auth.RefreshAsync(rawToken, RemoteIpAddress, cancellationToken);

        if (!result.Succeeded)
        {
            DeleteRefreshCookie();
            return ProblemFor(result);
        }

        var value = result.Value!;
        SetRefreshCookie(value.RefreshToken, value.RefreshTokenExpiresAt);

        return Ok(new AccessTokenResponse(
            value.AccessToken,
            "Bearer",
            SecondsUntil(value.AccessTokenExpiresAt)));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _auth.LogoutAsync(Request.Cookies[RefreshTokenCookie.Name], cancellationToken);
        DeleteRefreshCookie();

        return Ok(new MessageResponse("Logged out"));
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var revoked = await _auth.LogoutAllAsync(userId, cancellationToken);
        DeleteRefreshCookie();

        return Ok(new MessageResponse($"Logged out of {revoked} session(s)"));
    }

    [HttpPost("verify-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyOtp(
        [FromBody] VerifyOtpRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.VerifyOtpAsync(request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp(
        [FromBody] ResendOtpRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.ResendOtpAsync(request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.ForgotPasswordAsync(
            request, RemoteIpAddress, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _auth.ResetPasswordAsync(request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    private IActionResult ProblemFor<T>(AuthResult<T> result)
    {
        if (result.RetryAfter is { } retryAfter)
        {
            Response.Headers.RetryAfter = Math
                .Ceiling(retryAfter.TotalSeconds)
                .ToString(CultureInfo.InvariantCulture);
        }

        return Problem(
            statusCode: result.StatusCode,
            title: ReasonPhrases.GetReasonPhrase(result.StatusCode),
            detail: result.Error);
    }

    private void SetRefreshCookie(string token, DateTimeOffset expiresAt)
    {
        Response.Cookies.Append(RefreshTokenCookie.Name, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = RefreshTokenCookie.Path,
            Expires = expiresAt,
            IsEssential = true
        });
    }

    private void DeleteRefreshCookie()
    {
        Response.Cookies.Delete(RefreshTokenCookie.Name, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = RefreshTokenCookie.Path
        });
    }

    private int SecondsUntil(DateTimeOffset expiresAt) =>
        Math.Max(0, (int)Math.Ceiling((expiresAt - DateTimeOffset.UtcNow).TotalSeconds));

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue("user_id");
        return Guid.TryParse(value, out userId);
    }

    private string? RemoteIpAddress =>
        HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? UserAgent =>
        Request.Headers.UserAgent.ToString();
}

/// <summary>
/// Names of the rate-limit policies used by the Auth Service.
/// </summary>
public static class AuthRateLimitPolicies
{
    public const string Auth = "auth";
}
