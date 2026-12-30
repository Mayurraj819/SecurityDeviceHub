using System.ComponentModel.DataAnnotations;

namespace SecureDeviceHub.Api.Models;

public sealed record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 1)] string FullName,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 12)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);

public sealed record RefreshTokenRequest(
    [Required, StringLength(256)] string RefreshToken);

public sealed record AuthResponse(
    string AccessToken, string RefreshToken, DateTime AccessTokenExpiresAtUtc,
    string FullName, string Email, string Role);

public sealed record ProfileResponse(Guid Id, string FullName, string Email, string Role);
