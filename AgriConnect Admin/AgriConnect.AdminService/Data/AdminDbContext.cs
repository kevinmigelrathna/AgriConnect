using AgriConnect.AdminService.Models;
using Microsoft.EntityFrameworkCore;

namespace AgriConnect.AdminService.Data
{
    /// <summary>
    /// Entity Framework Core database context for the AdminService microservice.
    /// Manages Users, Regions, and AuditLogs in an isolated database.
    /// </summary>
    public class AdminDbContext : DbContext
    {
        public AdminDbContext(DbContextOptions<AdminDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Region> Regions { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Enforce unique email addresses at the database level
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Enforce unique region names
            modelBuilder.Entity<Region>()
                .HasIndex(r => r.Name)
                .IsUnique();

            // Seed default Sri Lankan agricultural operating districts
            modelBuilder.Entity<Region>().HasData(
                new Region { Id = 1, Name = "Anuradhapura", Province = "North Central", IsActive = true },
                new Region { Id = 2, Name = "Polonnaruwa", Province = "North Central", IsActive = true },
                new Region { Id = 3, Name = "Kandy", Province = "Central", IsActive = true },
                new Region { Id = 4, Name = "Matale", Province = "Central", IsActive = true },
                new Region { Id = 5, Name = "Nuwara Eliya", Province = "Central", IsActive = true },
                new Region { Id = 6, Name = "Kurunegala", Province = "North Western", IsActive = true },
                new Region { Id = 7, Name = "Hambantota", Province = "Southern", IsActive = true },
                new Region { Id = 8, Name = "Badulla", Province = "Uva", IsActive = true },
                new Region { Id = 9, Name = "Gampaha", Province = "Western", IsActive = true },
                new Region { Id = 10, Name = "Colombo", Province = "Western", IsActive = true }
            );
        }
    }
}