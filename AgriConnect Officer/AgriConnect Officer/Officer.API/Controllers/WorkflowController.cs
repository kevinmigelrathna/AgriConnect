using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Officer.API.Data;
using Officer.API.Integrations;
using Officer.API.Models;

namespace Officer.API.Controllers;

[ApiController, Authorize(Roles = "Officer"), Route("api/v1")]
public sealed class WorkflowController(OfficerDbContext db, PeerClient peer) : ControllerBase
{
    [HttpGet("requests")]
    public async Task<IActionResult> Requests(CancellationToken ct)
    {
        var profile = await Profile(ct);
        if (profile is null) return Forbid();
        var rows = await peer.ReadAsync<List<SupplyRequest>>("Farmer", $"api/v1/officer-requests?regionId={profile.RegionId:D}", ct) ?? [];
        return Ok(rows.Where(x => x.RegionId == profile.RegionId && x.AssignedOfficerId == profile.Id));
    }

    [HttpGet("requests/{id:guid}")]
    public async Task<IActionResult> RequestDetail(Guid id, CancellationToken ct)
    {
        var officer = await Profile(ct);
        if (officer is null) return Forbid();
        var request = await ReadRequest(id, ct);
        return request is not null && request.AssignedOfficerId == officer.Id &&
            request.RegionId == officer.RegionId ? Ok(request) : NotFound();
    }

    [HttpGet("verifications")]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await Own().AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync(ct));

    [HttpGet("verifications/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var record = await Find(id, ct);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpPost("verifications")]
    public async Task<IActionResult> Start(StartVerification input, CancellationToken ct)
    {
        var officer = await Profile(ct);
        if (officer is null) return Forbid();
        var request = await ReadRequest(input.RequestId, ct);
        if (request is null || request.AssignedOfficerId != officer.Id || request.RegionId != officer.RegionId)
            return NotFound();
        if (request.Version != input.RequestVersion || request.Status != "UnderVerification") return Conflict();

        var existing = await Own().SingleOrDefaultAsync(x =>
            x.RequestId == request.Id && x.RequestVersion == request.Version, ct);
        if (existing is not null) return Ok(existing);
        var record = new Verification
        {
            RequestId = request.Id, RequestVersion = request.Version, FarmerId = request.FarmerId,
            RegionId = request.RegionId, OfficerId = officer.Id, ItemName = request.ItemName
        };
        db.Verifications.Add(record);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = record.Id }, record);
    }

    [HttpPut("verifications/{id:guid}/compliance")]
    public async Task<IActionResult> Check(Guid id, ComplianceInput input, CancellationToken ct)
    {
        var record = await Find(id, ct);
        if (record is null) return NotFound();
        if (await CurrentRequest(record, ct) is null) return Conflict();
        record.ProductSuitable = input.ProductSuitable;
        record.QuantitySuitable = input.QuantitySuitable;
        record.StandardsMet = input.StandardsMet;
        record.ComplianceNotes = input.Notes.Trim();
        await Save(record, ct);
        return Ok(record);
    }

    [HttpGet("verifications/{id:guid}/quotations")]
    public async Task<IActionResult> Quotations(Guid id, CancellationToken ct)
    {
        var record = await Find(id, ct);
        if (record is null) return NotFound();
        var request = await CurrentRequest(record, ct);
        if (request is null) return Conflict();
        return Ok(await ValidQuotations(request, ct));
    }

    [HttpPut("verifications/{id:guid}/assessments/{quotationId:guid}")]
    public async Task<IActionResult> Assess(Guid id, Guid quotationId, AssessmentInput input, CancellationToken ct)
    {
        var record = await Find(id, ct);
        if (record is null) return NotFound();
        var request = await CurrentRequest(record, ct);
        if (request is null) return Conflict();
        var quote = (await ValidQuotations(request, ct)).SingleOrDefault(q =>
            q.QuotationId == quotationId && q.Version == input.QuotationVersion);
        if (quote is null) return Conflict("The quotation is unavailable or has changed.");
        var assessment = await db.Assessments.SingleOrDefaultAsync(x =>
            x.VerificationId == id && x.QuotationId == quotationId, ct);
        if (assessment is null)
        {
            assessment = new QuotationAssessment { VerificationId = id, QuotationId = quotationId };
            db.Assessments.Add(assessment);
        }
        assessment.QuotationVersion = quote.Version;
        assessment.SupplierId = quote.SupplierId;
        assessment.Eligible = input.Eligible!.Value;
        assessment.Remarks = input.Remarks.Trim();
        await Save(record, ct);
        return Ok(assessment);
    }

    [HttpPost("verifications/{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, DecisionInput input, CancellationToken ct) => Decide(id, input, true, ct);

    [HttpPost("verifications/{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, DecisionInput input, CancellationToken ct) => Decide(id, input, false, ct);

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var officer = await Profile(ct);
        if (officer is null) return Forbid();
        var rows = await Own().AsNoTracking().GroupBy(x => x.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() }).ToListAsync(ct);
        return Ok(new
        {
            OfficerId = officer.Id, OfficerName = officer.FullName, officer.RegionId,
            PendingVerifications = rows.SingleOrDefault(x => x.Status == "Pending")?.Count ?? 0,
            ApprovedVerifications = rows.SingleOrDefault(x => x.Status == "Approved")?.Count ?? 0,
            RejectedVerifications = rows.SingleOrDefault(x => x.Status == "Rejected")?.Count ?? 0,
            PublishedRecommendations = await db.Recommendations.CountAsync(x => x.OfficerId == officer.Id && x.Status == "Published", ct)
        });
    }

    private async Task<IActionResult> Decide(Guid id, DecisionInput input, bool approve, CancellationToken ct)
    {
        var record = await Find(id, ct);
        if (record is null) return NotFound();
        var request = await CurrentRequest(record, ct);
        if (request is null) return Conflict();
        if (record.ProductSuitable is null || record.QuantitySuitable is null || record.StandardsMet is null)
            return Conflict("Complete the compliance checks first.");
        if (approve)
        {
            if (!(record.ProductSuitable.Value && record.QuantitySuitable.Value && record.StandardsMet.Value))
                return Conflict("Every compliance check must pass.");
            var quotes = await ValidQuotations(request, ct);
            var assessed = await db.Assessments.Where(a => a.VerificationId == id && a.Eligible).ToListAsync(ct);
            var eligible = assessed.Where(a => quotes.Any(q =>
                q.QuotationId == a.QuotationId && q.Version == a.QuotationVersion && q.SupplierId == a.SupplierId)).ToList();
            if (eligible.Count == 0) return Conflict("At least one current eligible quotation is required.");
            foreach (var assessment in eligible) assessment.Approved = true;
        }
        record.Status = approve ? "Approved" : "Rejected";
        record.Remarks = input.Remarks.Trim();
        record.DecisionAt = DateTimeOffset.UtcNow;
        await Save(record, ct);
        return Ok(record);
    }

    private Guid Subject => Guid.Parse(User.FindFirst("sub")!.Value);
    private Task<OfficerProfile?> Profile(CancellationToken ct) =>
        db.Officers.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == Subject && x.IsActive, ct);
    private IQueryable<Verification> Own() => db.Verifications.Where(v =>
        db.Officers.Any(o => o.Id == v.OfficerId && o.UserId == Subject && o.IsActive));
    private Task<Verification?> Find(Guid id, CancellationToken ct) => Own().SingleOrDefaultAsync(x => x.Id == id, ct);

    private Task<SupplyRequest?> ReadRequest(Guid id, CancellationToken ct) =>
        peer.ReadAsync<SupplyRequest>("Farmer", $"api/v1/officer-requests/{id:D}", ct);

    private async Task<SupplyRequest?> CurrentRequest(Verification row, CancellationToken ct)
    {
        if (row.Status != "Pending") return null;
        var r = await ReadRequest(row.RequestId, ct);
        return r is not null && r.Id == row.RequestId && r.Version == row.RequestVersion &&
            r.FarmerId == row.FarmerId && r.RegionId == row.RegionId &&
            r.AssignedOfficerId == row.OfficerId && r.Status == "UnderVerification" ? r : null;
    }

    private async Task<List<Quotation>> ValidQuotations(SupplyRequest request, CancellationToken ct)
    {
        var quotes = await peer.ReadAsync<List<Quotation>>("Farmer", $"api/v1/officer-requests/{request.Id:D}/quotations", ct, Request.Headers.Authorization.ToString()) ?? [];
        if (quotes.Any(q => q is null || q.RequestId != request.Id) || quotes.Select(q => q.QuotationId).Distinct().Count() != quotes.Count)
            throw new JsonException("Inconsistent quotation response.");
        return quotes.Where(q => q.RequestVersion == request.Version && q.Status == "Submitted" && q.Version > 0 &&
            q.QuotationId != Guid.Empty && q.SupplierId != Guid.Empty && q.TotalPrice > 0 &&
            q.OfferedQuantity >= request.Quantity && string.Equals(q.Unit, request.Unit, StringComparison.OrdinalIgnoreCase) &&
            (q.ValidUntil is null || q.ValidUntil > DateTimeOffset.UtcNow)).ToList();
    }

    private Task Save(Verification row, CancellationToken ct)
    {
        row.Revision = Guid.NewGuid();
        return db.SaveChangesAsync(ct);
    }
}