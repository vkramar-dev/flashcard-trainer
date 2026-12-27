using KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace KramarDev.FlashcardTrainer.DAL.Auth.Database;

internal sealed class AuthDbContext : IdentityDbContext<IdentityUser>
{
    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityRole>()
            .HasData(
                new IdentityRole
                {
                    Id = "7B4E9D6D-41C3-4E22-9B28-111111111111",
                    Name = RoleNames.User,
                    NormalizedName = RoleNames.User.ToUpperInvariant(),
                    ConcurrencyStamp = "A1C7E8D4-1111-4444-8888-111111111111"
                },
                new IdentityRole
                {
                    Id = "8C5F0E7E-52D4-5F33-AB39-222222222222",
                    Name = RoleNames.PowerUser,
                    NormalizedName = RoleNames.PowerUser.ToUpperInvariant(),
                    ConcurrencyStamp = "B2D8F9E5-2222-5555-9999-222222222222"
                }
            );

        builder.Entity<RegisteringUser>(entity =>
        {
            entity.ToTable("RegisteringUsers");

            entity.Property(e => e.Email)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(e => e.Code)
                .HasMaxLength(3)
                .IsFixedLength()
                .IsUnicode(false)
                .IsRequired();

            entity.Property(e => e.IpAddress)
                .HasMaxLength(45)
                .IsUnicode(false)
                .IsRequired();

            entity.Property(e => e.FailCount)
                .HasColumnType("tinyint")
                .IsRequired();

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.Property(e => e.CodeExpAt)
                .IsRequired();

            entity.Property(e => e.IsCompleted)
                .IsRequired();

            entity.HasIndex(e => new { e.Email, e.Id });
            entity.HasIndex(e => new { e.IpAddress, e.CreatedAt });
        });

        builder.Entity<PasswordResetEmail>(entity =>
        {
            entity.ToTable("PasswordResetEmails");
            entity.Property(e => e.EmailHash).HasMaxLength(64).IsUnicode(false).IsRequired();
            entity.Property(e => e.IpAddress).HasMaxLength(45).IsUnicode(false).IsRequired();
            entity.Property(e => e.SentAt).IsRequired();
            entity.HasIndex(e => new { e.EmailHash, e.SentAt });
            entity.HasIndex(e => new { e.IpAddress, e.SentAt });
            entity.HasIndex(e => e.SentAt);
        });

        builder.Entity<BlockedIpAddress>(entity =>
        {
            entity.ToTable("BlockedIpAddress");
            entity.HasKey(e => new { e.ExpAt, e.IpAddress });

            entity.Property(e => e.ExpAt)
                .IsRequired();

            entity.Property(e => e.IpAddress)
                .HasMaxLength(45)
                .IsUnicode(false)
                .IsRequired();
        });

        builder.Entity<UserTokenRevocation>(entity =>
        {
            entity.ToTable("UserTokenRevocations");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasMaxLength(450).IsRequired();
            entity.Property(e => e.RevokedAtUtc).HasColumnType("datetime2(0)").IsRequired();

            // No foreign key: the row must outlive a deleted account, whose tokens are still valid for a day.
        });
    }

    public DbSet<RegisteringUser> RegisteringUsers { get; set; }

    public DbSet<PasswordResetEmail> PasswordResetEmails { get; set; }

    public DbSet<BlockedIpAddress> BlockedIpAddresses { get; set; }

    public DbSet<UserTokenRevocation> UserTokenRevocations { get; set; }
}
