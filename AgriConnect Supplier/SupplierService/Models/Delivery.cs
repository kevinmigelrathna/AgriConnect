using System.ComponentModel.DataAnnotations;

namespace SupplierService.Models
{
    // Tracks the dispatch and delivery lifecycle of an accepted quotation
    public class Delivery
    {
        [Key] // Primary key for the Deliveries table
        public int Id { get; set; }

        [Required] // Links this delivery to the accepted Quotation
        public int QuotationId { get; set; }

        [Required] // ID of the supplier fulfilling the delivery
        public int SupplierId { get; set; }

        [Required]
        [MaxLength(200)] // Destination farm or collection point address
        public string DeliveryAddress { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)] // Delivery progress: "Pending", "Dispatched", or "Delivered"
        public string Status { get; set; } = "Pending";

        // Nullable timestamp recorded when the order leaves the supplier warehouse
        public DateTime? DispatchedDate { get; set; }

        // Nullable timestamp recorded when the farmer receives the order
        public DateTime? DeliveredDate { get; set; }
    }
}