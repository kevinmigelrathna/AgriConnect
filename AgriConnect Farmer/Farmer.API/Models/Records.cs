using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Farmer.API.Models;

public sealed class FarmerProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid RegionId { get; set; }
    [MaxLength(150)] public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class SupplyRequest
{
    public int SupplierRequestId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    public Guid RegionId { get; set; }
    public Guid? AssignedOfficerId { get; set; }
    [MaxLength(150)] public string ItemName { get; set; } = "";
    [MaxLength(500)] public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    [MaxLength(30)] public string Unit { get; set; } = "";
    [MaxLength(300)] public string DeliveryLocation { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    [MaxLength(25), ConcurrencyCheck] public string Status { get; set; } = "PendingNotification";
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CropListing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FarmerId { get; set; }
    [MaxLength(150)] public string CropName { get; set; } = "";
    [MaxLength(100)] public string Category { get; set; } = "";
    [MaxLength(150)] public string Location { get; set; } = "";
    [MaxLength(100)] public string PublicContact { get; set; } = "";
    public decimal Quantity { get; set; }
    [MaxLength(30)] public string Unit { get; set; } = "";
    public decimal PricePerUnit { get; set; }
    [MaxLength(12)] public string Status { get; set; } = "Active";
    public string Currency => "LKR";
    public decimal TotalValue => Quantity * PricePerUnit;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SupplyOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid FarmerId { get; set; }
    public Guid QuotationId { get; set; }
    public Guid SupplierId { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsConfirmed { get; set; }
    public string Status => IsConfirmed ? "Confirmed" : "AwaitingSupplier";
}

public sealed record SupplyInput([Required, StringLength(100)] string ItemName,
    [Range(typeof(decimal), "1", "2147483647")] decimal Quantity,
    [Required, StringLength(20)] string Unit, [Required, StringLength(200)] string DeliveryLocation,
    DateOnly PreferredDate, [StringLength(500)] string? Description);
public sealed record CropInput([Required, StringLength(150)] string CropName,
    [Required, StringLength(100)] string Category, [Required, StringLength(150)] string Location,
    [Required, StringLength(100)] string PublicContact,
    [Range(typeof(decimal), "0.001", "999999999999999.999")] decimal Quantity,
    [Required, StringLength(30)] string Unit,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal PricePerUnit);
public sealed record RegisterFarmer([Required, StringLength(150)] string FullName, Guid RegionId);
public sealed record SubmitRequest(Guid OfficerId, int Version);
public sealed record ConfirmOrder(Guid QuotationId);
public sealed record OfficerLookup(Guid Id, Guid RegionId, bool IsActive, string FullName);
public sealed record Quotation(Guid QuotationId, Guid RequestId, int RequestVersion, Guid SupplierId,
    int Version, string Status, decimal TotalPrice, decimal OfferedQuantity, string Unit,
    DateTimeOffset? ValidUntil, DateOnly EstimatedDeliveryDate)
{
    public int SupplierNumber => int.Parse(SupplierId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
    public int QuotationNumber => int.Parse(QuotationId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
}
public sealed record Decision(Guid VerificationId, Guid RequestId, int RequestVersion, Guid FarmerId,
    Guid OfficerId, string Status, IReadOnlyList<ApprovedQuotation> ApprovedQuotations,
    string? Remarks, DateTimeOffset? DecisionAt);
public sealed record ApprovedQuotation(Guid QuotationId, int QuotationVersion, Guid SupplierId);