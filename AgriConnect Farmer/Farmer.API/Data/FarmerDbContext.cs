using Farmer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Data;

public sealed class FarmerDbContext(DbContextOptions<FarmerDbContext> options) : DbContext(options)
{
    public DbSet<FarmerProfile> Farmers => Set<FarmerProfile>();
    public DbSet<SupplyRequest> Requests => Set<SupplyRequest>();
    public DbSet<CropListing> Crops => Set<CropListing>();
    public DbSet<SupplyOrder> Orders => Set<SupplyOrder>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<FarmerProfile>().HasIndex(x => x.UserId).IsUnique();
        model.Entity<SupplyRequest>().Property(x => x.Quantity).HasPrecision(18, 3);
        model.Entity<SupplyRequest>().Property(x => x.SupplierRequestId).UseIdentityColumn();
        model.Entity<SupplyRequest>().HasIndex(x => x.SupplierRequestId).IsUnique();
        model.Entity<CropListing>().Property(x => x.Quantity).HasPrecision(18, 3);
        model.Entity<CropListing>().Property(x => x.PricePerUnit).HasPrecision(18, 2);
        model.Entity<SupplyOrder>().Property(x => x.TotalPrice).HasPrecision(18, 2);
        model.Entity<SupplyOrder>().HasIndex(x => x.RequestId).IsUnique();
        model.Entity<SupplyRequest>().HasOne<FarmerProfile>().WithMany().HasForeignKey(x => x.FarmerId);
        model.Entity<CropListing>().HasOne<FarmerProfile>().WithMany().HasForeignKey(x => x.FarmerId);
        model.Entity<SupplyOrder>().HasOne<SupplyRequest>().WithMany().HasForeignKey(x => x.RequestId);
    }
}