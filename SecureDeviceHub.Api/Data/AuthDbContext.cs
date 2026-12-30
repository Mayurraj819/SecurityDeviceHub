using Microsoft.EntityFrameworkCore;

namespace SecureDeviceHub.Api.Data;

public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();
    public DbSet<RefreshTokenRecord> RefreshTokenRecords => Set<RefreshTokenRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<AppUser>();
        user.ToTable("Users");
        user.HasKey(x => x.Id);
        user.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        user.Property(x => x.Email).HasMaxLength(254).IsRequired();
        user.Property(x => x.NormalizedEmail).HasMaxLength(254).IsRequired();
        user.HasIndex(x => x.NormalizedEmail).IsUnique();
        user.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        user.Property(x => x.Role).HasMaxLength(40).IsRequired();

        var session = modelBuilder.Entity<RefreshSession>();
        session.ToTable("RefreshSessions");
        session.HasKey(x => x.Id);
        session.Property(x => x.CurrentTokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        session.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
        session.HasIndex(x => x.UserId);

        var record = modelBuilder.Entity<RefreshTokenRecord>();
        record.ToTable("RefreshTokenRecords");
        record.HasKey(x => x.TokenHash);
        record.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength();
        record.HasOne(x => x.Session).WithMany().HasForeignKey(x => x.SessionId);
    }
}
