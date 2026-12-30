using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SecureDeviceHub.Api.Models;
using SecureDeviceHub.Api.Services;

namespace SecureDeviceHub.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting("auth")]
public sealed class AuthController(AuthenticationService auth) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
        => (await auth.RegisterAsync(request, ct)) switch
        {
            RegisterResult.Created => StatusCode(StatusCodes.Status201Created),
            RegisterResult.DuplicateEmail => Conflict(new { message = "Email is already registered." }),
            _ => BadRequest(new { message = "Enter valid details and a password of at least 12 characters." })
        };

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var response = await auth.LoginAsync(request, ct);
        return response is null ? Unauthorized() : Ok(response);
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshTokenRequest request, CancellationToken ct)
    {
        var response = await auth.RefreshAsync(request.RefreshToken, ct);
        return response is null ? Unauthorized() : Ok(response);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshTokenRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request.RefreshToken, ct);
        return NoContent();
    }
}
