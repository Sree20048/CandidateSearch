using CandidateSearch.API.Models;
using Microsoft.EntityFrameworkCore;

namespace CandidateSearch.API.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Candidate> Candidates => Set<Candidate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("tenants");
            entity.HasKey(tenant => tenant.Id);
            entity.Property(tenant => tenant.Name).HasMaxLength(100).IsRequired();
            entity.Property(tenant => tenant.IsActive).HasDefaultValue(true);
            entity.Property(tenant => tenant.CreatedAt).HasColumnName("created_at");
            entity.HasData(
                new Tenant
                {
                    Id = 1,
                    Name = "Default",
                    IsActive = true,
                    CreatedAt = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc)
                },
                new Tenant
                {
                    Id = 2,
                    Name = "Tenant Two",
                    IsActive = true,
                    CreatedAt = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc)
                });
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.HasAlternateKey(user => new { user.Id, user.TenantId });
            entity.Property(user => user.Email).HasMaxLength(254).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(512).IsRequired();
            entity.Property(user => user.CreatedAt).HasColumnName("created_at");
            entity.HasIndex(user => user.Email).IsUnique();
            entity.HasOne(user => user.Tenant)
                .WithMany(tenant => tenant.Users)
                .HasForeignKey(user => user.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Candidate>(entity =>
        {
            entity.ToTable("candidates");
            entity.HasKey(candidate => candidate.Id);
            entity.Property(candidate => candidate.Name).HasMaxLength(150);
            entity.Property(candidate => candidate.Gender).HasMaxLength(30);
            entity.Property(candidate => candidate.Location).HasMaxLength(150);
            entity.Property(candidate => candidate.Education).HasMaxLength(100);
            entity.Property(candidate => candidate.CreatedAt).HasColumnName("created_at");
            entity.Property(candidate => candidate.LastLoginAt).HasColumnName("last_login_at");
            entity.HasIndex(candidate => new { candidate.TenantId, candidate.Location });
            entity.HasIndex(candidate => new { candidate.TenantId, candidate.CreatedAt });
            entity.HasIndex(candidate => new { candidate.TenantId, candidate.LastLoginAt });
            entity.HasOne(candidate => candidate.Tenant)
                .WithMany(tenant => tenant.Candidates)
                .HasForeignKey(candidate => candidate.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(candidate => candidate.User)
                .WithOne(user => user.Candidate)
                .HasForeignKey<Candidate>(candidate => new { candidate.UserId, candidate.TenantId })
                .HasPrincipalKey<User>(user => new { user.Id, user.TenantId })
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
