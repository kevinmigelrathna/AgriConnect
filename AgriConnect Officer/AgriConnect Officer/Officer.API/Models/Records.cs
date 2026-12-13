using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Officer.API.Models;

public sealed class OfficerProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid RegionId { get; set; }
    [MaxLength(150)] public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class Verification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public int RequestVersion { get; set; }
    public Guid FarmerId { get; set; }
    public Guid OfficerId { get; set; }
    public Guid RegionId { get; set; }
    [MaxLength(150)] public string ItemName { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    public bool? ProductSuitable { get; set; }
    public bool? QuantitySuitable { get; set; }
    public bool? StandardsMet { get; set; }
    [MaxLength(1000)] public string? ComplianceNotes { get; set; }
    [MaxLength(500)] public string? Remarks { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DecisionAt { get; set; }
    [ConcurrencyCheck, JsonIgnore] public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class QuotationAssessment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VerificationId { get; set; }
    public Guid QuotationId { get; set; }
    public int QuotationVersion { get; set; }
    public Guid SupplierId { get; set; }
    public bool Eligible { get; set; }
    public bool Approved { get; set; }
    [MaxLength(1000)] public string Remarks { get; set; } = "";
}

public sealed class Recommendation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VerificationId { get; set; }
    public Guid RequestId { get; set; }
    public int RequestVersion { get; set; }
    public Guid FarmerId { get; set; }
    public Guid OfficerId { get; set; }
    public Guid RegionId { get; set; }
    [MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(3000)] public string Advice { get; set; } = "";
    [MaxLength(20), ConcurrencyCheck] public string Status { get; set; } = "Published";
    public DateTimeOffset PublishedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record RegisterOfficer(System.Text.Json.JsonElement UserId, Guid RegionId, [Required, StringLength(150)] string FullName);
public sealed record StartVerification(Guid RequestId, int RequestVersion);
public sealed record ComplianceInput([Required] bool? ProductSuitable, [Required] bool? QuantitySuitable,
    [Required] bool? StandardsMet, [Required, StringLength(1000)] string Notes);
public sealed record AssessmentInput(int QuotationVersion, [Required] bool? Eligible,
    [Required, StringLength(1000)] string Remarks);
public sealed record DecisionInput([Required, StringLength(500)] string Remarks);
public sealed record PublishRecommendation(Guid VerificationId, [Required, StringLength(150)] string Title,
    [Required, StringLength(3000)] string Advice);
public sealed record SupplyRequest(Guid Id, Guid FarmerId, Guid RegionId, Guid? AssignedOfficerId, int Version,
    string Status, string ItemName, decimal Quantity, string Unit, string Description,
    string DeliveryLocation, DateOnly PreferredDate, DateTimeOffset CreatedAt);
public sealed record Quotation(Guid QuotationId, Guid RequestId, int RequestVersion, Guid SupplierId,
    int Version, string Status, decimal TotalPrice, decimal OfferedQuantity, string Unit,
    DateTimeOffset? ValidUntil, DateOnly EstimatedDeliveryDate)
{
    public int SupplierNumber => int.Parse(SupplierId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
    public int QuotationNumber => int.Parse(QuotationId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
}