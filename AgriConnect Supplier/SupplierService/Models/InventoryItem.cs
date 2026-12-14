using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SupplierService.Models
{
    // Represents an agricultural product stocked by a supplier
    public class InventoryItem
    {
        [Key] // Primary key for the InventoryItems table
        public int Id { get; set; }

        [Required] // Identifies which supplier owns this inventory item
        public int SupplierId { get; set; }

        [Required]
        [MaxLength(100)] // Product name (e.g., "Urea Fertilizer", "Hybrid Paddy Seeds")
        public string ItemName { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)] // Product category (e.g., "Fertilizer", "Seeds", "Equipment")
        public string Category { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)] // Supplier's operating district/region (e.g., "Anuradhapura", "Kandy")
        public string Region { get; set; } = string.Empty;

        [Range(0, int.MaxValue)] // Prevents negative stock quantities
        public int QuantityAvailable { get; set; }

        [Required]
        [MaxLength(20)] // Measurement unit (e.g., "kg", "bags", "units")
        public string Unit { get; set; } = string.Empty;

        [Range(0.01, double.MaxValue, ErrorMessage = "Unit price must be greater than zero.")]
        [Column(TypeName = "decimal(18,2)")] // Sets exact SQL precision for currency values
        public decimal UnitPrice { get; set; }

        // Tracks when the stock record was last modified
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    }
}