using Microsoft.EntityFrameworkCore;
using SupplierService.Models;

namespace SupplierService.Data
{
    // Database context managing the dedicated AgriConnect_SupplierDB (Database-per-Service pattern)
    public class SupplierDbContext : DbContext
    {
        // Passes database provider and connection string options to the base DbContext
        public SupplierDbContext(DbContextOptions<SupplierDbContext> options) : base(options)
        {
        }

        public DbSet<RegionalNotification> RegionalNotifications { get; set; }

        // Maps C# model classes to SQL Server database tables
        public DbSet<InventoryItem> InventoryItems { get; set; }
        public DbSet<Quotation> Quotations { get; set; }
        public DbSet<Delivery> Deliveries { get; set; }
    }
}