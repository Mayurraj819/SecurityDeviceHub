using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SecureDeviceHub.Api.Data;
using SecureDeviceHub.Api.Models;

namespace SecureDeviceHub.Api.Services;

public enum RegisterResult { Created, DuplicateEmail, InvalidInput }

public sealed class AuthenticationService(
    AuthDbContext db, IPasswordHasher<AppUser> hasher, TokenService tokens, JwtOptions options)
{
    public async Task<RegisterResult> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var name = request.FullName.Trim();
        var email = request.Email.Trim();
        var normalized = Normalize(email);
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 12)
            return RegisterResult.InvalidInput;

        if (await db.Users.AnyAsync(x => x.NormalizedEmail == normalized, ct))
            return RegisterResult.DuplicateEmail;

        var user = new AppUser
        {
            FullName = name, Email = email, NormalizedEmail = normalized, Role = "Student"
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
            return RegisterResult.Created;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Unique database index also protects concurrent registrations.
            return RegisterResult.DuplicateEmail;
        }
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var normalized = Normalize(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == normalized, ct);
        if (user is null) return null;
        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed) return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, request.Password);

        var token = TokenService.NewRefreshToken();
        var hash = TokenService.HashRefreshToken(token);
        var session = new RefreshSession
        {
            UserId = user.Id, CurrentTokenHash = hash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(options.RefreshTokenDays)
        };
        db.RefreshSessions.Add(session);
        db.RefreshTokenRecords.Add(new RefreshTokenRecord { TokenHash = hash, SessionId = session.Id });
        var response = tokens.CreateResponse(user, token);
        await db.SaveChangesAsync(ct);
        return response;
    }

    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var record = await db.RefreshTokenRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (record is null) return null;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var session = await LockSessionAsync(record.SessionId, ct);
        if (session is null || session.RevokedAtUtc is not null ||
            session.ExpiresAtUtc <= DateTime.UtcNow) return null;

        if (!string.Equals(session.CurrentTokenHash, hash, StringComparison.Ordinal))
        {
            // A previously rotated refresh token was reused. Revoke its session.
            session.RevokedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return null;
        }

        var user = await db.Users.SingleAsync(x => x.Id == session.UserId, ct);
        var newToken = TokenService.NewRefreshToken();
        var newHash = TokenService.HashRefreshToken(newToken);
        session.CurrentTokenHash = newHash;
        db.RefreshTokenRecords.Add(new RefreshTokenRecord { TokenHash = newHash, SessionId = session.Id });

        var response = tokens.CreateResponse(user, newToken);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken);
        var record = await db.RefreshTokenRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (record is null) return;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var session = await LockSessionAsync(record.SessionId, ct);
        if (session is not null && session.RevokedAtUtc is null)
        {
            session.RevokedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    // SQL Server update lock serializes refresh and logout for the same session.
    // Interpolated EF SQL is parameterized; no user input is concatenated into SQL.
    private Task<RefreshSession?> LockSessionAsync(Guid sessionId, CancellationToken ct)
        => db.RefreshSessions
            .FromSqlInterpolated($"SELECT * FROM [RefreshSessions] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {sessionId}")
            .SingleOrDefaultAsync(ct);

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
