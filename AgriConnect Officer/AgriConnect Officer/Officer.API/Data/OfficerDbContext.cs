using Microsoft.EntityFrameworkCore;
using Officer.API.Models;

namespace Officer.API.Data;

public sealed class OfficerDbContext(DbContextOptions<OfficerDbContext> options) : DbContext(options)
{
    public DbSet<OfficerProfile> Officers => Set<OfficerProfile>();
    public DbSet<Verification> Verifications => Set<Verification>();
    public DbSet<QuotationAssessment> Assessments => Set<QuotationAssessment>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<OfficerProfile>().HasIndex(x => x.UserId).IsUnique();
        model.Entity<Verification>().HasIndex(x => new { x.RequestId, x.RequestVersion }).IsUnique();
        model.Entity<QuotationAssessment>().HasIndex(x => new { x.VerificationId, x.QuotationId }).IsUnique();
        model.Entity<Verification>().HasOne<OfficerProfile>().WithMany().HasForeignKey(x => x.OfficerId);
        model.Entity<QuotationAssessment>().HasOne<Verification>().WithMany().HasForeignKey(x => x.VerificationId);
        model.Entity<Recommendation>().HasOne<Verification>().WithMany().HasForeignKey(x => x.VerificationId);
    }
}