using System.ComponentModel.DataAnnotations;

namespace AgriConnect.SupplierWeb.Models
{
    // DTO matching SupplierService's InventoryItem model
    public class InventoryItemDto
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }

        [Required]
        public string ItemName { get; set; } = string.Empty;

        [Required]
        public string Category { get; set; } = string.Empty;

        [Required]
        public string Region { get; set; } = string.Empty;

        [Range(0, int.MaxValue)]
        public int QuantityAvailable { get; set; }

        [Required]
        public string Unit { get; set; } = "kg";

        [Range(0.01, double.MaxValue)]
        public decimal UnitPrice { get; set; }

        public DateTime LastUpdated { get; set; }
    }

    // DTO matching SupplierService's Quotation model
    public class QuotationDto
    {
        public int Id { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int SupplyRequestId { get; set; }

        public int SupplierId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int InventoryItemId { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int QuotedQuantity { get; set; }

        public decimal TotalPrice { get; set; }
        public DateTime EstimatedDeliveryDate { get; set; } = DateTime.UtcNow.AddDays(3);
        public string Status { get; set; } = "Pending";
        public DateTime CreatedAt { get; set; }
    }

    // DTO matching SupplierService's Delivery model
    public class DeliveryDto
    {
        public int Id { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int QuotationId { get; set; }

        public int SupplierId { get; set; }
        public string DeliveryAddress { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public DateTime? DispatchedDate { get; set; }
        public DateTime? DeliveredDate { get; set; }
    }

    // DTO matching SupplierService's RegionalNotification model
    public class RegionalNotificationDto
    {
        public int Id { get; set; }
        public int SupplyRequestId { get; set; }
        public string Region { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public int RequestedQuantity { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // ViewModel for the Supplier Portal Login page
    public class SupplierLoginViewModel
    {
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Enter a valid numeric Supplier ID.")]
        public int SupplierId { get; set; } = 1;

        [Required]
        public string SupplierName { get; set; } = "Lanka Agro Supplies";

        [Required]
        [EmailAddress]
        public string Email { get; set; } = "supplier1@agriconnect.lk";

        [Required]
        public string Region { get; set; } = "Anuradhapura";
    }

    // ViewModel for the Supplier Dashboard summary
    public class DashboardViewModel
    {
        public string SupplierName { get; set; } = string.Empty;
        public string Region { get; set; } = string.Empty;
        public int TotalInventoryItems { get; set; }
        public int LowStockCount { get; set; }
        public int PendingQuotationsCount { get; set; }
        public int AcceptedQuotationsCount { get; set; }
        public int ActiveDeliveriesCount { get; set; }
        public int UnreadNotificationsCount { get; set; }
        public List<RegionalNotificationDto> RecentNotifications { get; set; } = [];
        public List<DeliveryDto> ActiveDeliveries { get; set; } = [];
    }

    // Generic wrapper to return both success status and API error messages to MVC controllers
    public class ApiResult<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? ErrorMessage { get; set; }
    }
}