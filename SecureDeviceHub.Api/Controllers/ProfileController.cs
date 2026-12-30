using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureDeviceHub.Api.Data;
using SecureDeviceHub.Api.Models;

namespace SecureDeviceHub.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize]
[Route("api/profile")]
public sealed class ProfileController(AuthDbContext db) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<ProfileResponse>> Me(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId))
            return Unauthorized();

        var profile = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new ProfileResponse(u.Id, u.FullName, u.Email, u.Role))
            .SingleOrDefaultAsync(ct);
        return profile is null ? Unauthorized() : Ok(profile);
    }
}
