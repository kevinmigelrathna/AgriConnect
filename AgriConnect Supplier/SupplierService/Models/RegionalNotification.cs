using System.ComponentModel.DataAnnotations;

namespace SupplierService.Models
{
    // Stores notifications sent to regional suppliers when a farmer submits a supply request
    public class RegionalNotification
    {
        [Key] // Primary key for the RegionalNotifications table
        public int Id { get; set; }

        [Required] // Loose reference to the SupplyRequest ID from FarmerService
        public int SupplyRequestId { get; set; }

        [Required]
        [MaxLength(50)] // Target district/region to notify matching suppliers
        public string Region { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)] // Requested agricultural item name
        public string ItemName { get; set; } = string.Empty;

        [Range(1, int.MaxValue)] // Quantity requested by the farmer
        public int RequestedQuantity { get; set; }

        [Required]
        [MaxLength(250)] // Summary message displayed on the Supplier Dashboard
        public string Message { get; set; } = string.Empty;

        // Tracks whether a supplier has reviewed the notification
        public bool IsRead { get; set; } = false;

        // Timestamp when the regional alert was created
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}