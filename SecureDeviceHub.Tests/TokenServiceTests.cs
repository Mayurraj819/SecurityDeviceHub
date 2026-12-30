using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using SecureDeviceHub.Api.Data;
using SecureDeviceHub.Api.Services;
using Xunit;

namespace SecureDeviceHub.Tests;

public sealed class TokenServiceTests
{
    [Fact]
    public void RefreshToken_IsRandomAndStoresOnlyHash()
    {
        var token = TokenService.NewRefreshToken();
        var next = TokenService.NewRefreshToken();
        Assert.NotEqual(token, next);
        var hash = TokenService.HashRefreshToken(token);
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, TokenService.HashRefreshToken(token));
        Assert.NotEqual(token, hash);
        Assert.NotEqual(hash, TokenService.HashRefreshToken(next));
    }

    [Fact]
    public void AccessToken_HasValidSignatureAndExpectedClaims()
    {
        var options = new JwtOptions
        {
            Issuer = "lab-api", Audience = "lab-mobile",
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            AccessTokenMinutes = 5
        };
        var user = new AppUser { FullName = "Test Student", Email = "student@example.test", Role = "Student" };
        var response = new TokenService(options).CreateResponse(user, TokenService.NewRefreshToken());

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(response.AccessToken, new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = options.Issuer,
            ValidateAudience = true, ValidAudience = options.Audience,
            ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
            RoleClaimType = "role"
        }, out _);
        Assert.Equal(user.Id.ToString(), principal.FindFirst("sub")?.Value);
        Assert.True(principal.IsInRole("Student"));
        Assert.True(response.AccessTokenExpiresAtUtc > DateTime.UtcNow);
    }

    [Fact]
    public void PasswordHasher_DoesNotStorePlaintext()
    {
        var user = new AppUser();
        var hasher = new PasswordHasher<AppUser>();
        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var hash = hasher.HashPassword(user, password);
        Assert.NotEqual(password, hash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, hash, "wrong"));
    }
}
