using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SupplierService.Models
{
    // Represents a price and delivery quote sent by a supplier for a farmer's supply request
    public class Quotation
    {
        [Key] // Primary key for the Quotations table
        public int Id { get; set; }

        [Required] // Loose reference to the Farmer's SupplyRequest ID (stored in FarmerService DB)
        public int SupplyRequestId { get; set; }

        [Required] // ID of the supplier submitting this quotation
        public int SupplierId { get; set; }

        [Required] // References the InventoryItem being quoted
        public int InventoryItemId { get; set; }

        [Range(1, int.MaxValue)] // Quantity offered in the quotation
        public int QuotedQuantity { get; set; }

        [Column(TypeName = "decimal(18,2)")] // Total quoted price in LKR
        public decimal TotalPrice { get; set; }

        // Expected date the supplier can deliver the items
        public DateTime EstimatedDeliveryDate { get; set; }

        [Required]
        [MaxLength(30)] // Tracks approval state: "Pending", "Accepted", or "Rejected"
        public string Status { get; set; } = "Pending";

        // Timestamp when the quotation was created
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}