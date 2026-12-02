using Farmer.API.Data;
using Farmer.API.Integrations;
using Farmer.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Authorize(Roles = "Farmer"), Route("api/v1/requests")]
public sealed class RequestsController(FarmerDbContext db, PeerClient peers) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await Owned.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync(ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        return row is null ? NotFound() : Ok(row);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SupplyInput input, CancellationToken ct)
    {
        if (input.PreferredDate < DateOnly.FromDateTime(DateTime.UtcNow)) return BadRequest("Provide a future delivery date.");
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        var profile = await db.Farmers.SingleOrDefaultAsync(x => x.UserId == subject && x.IsActive, ct);
        if (profile is null) return Forbid();
        var row = new SupplyRequest
        {
            FarmerId = profile.Id, RegionId = profile.RegionId, ItemName = input.ItemName.Trim(),
            Quantity = input.Quantity, Unit = input.Unit.Trim(), DeliveryLocation = input.DeliveryLocation.Trim(),
            Description = input.Description?.Trim() ?? "", PreferredDate = input.PreferredDate
        };
        db.Requests.Add(row);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = row.Id }, row);
    }

    [HttpGet("{id:guid}/regional-officers")]
    public async Task<IActionResult> Officers(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null) return NotFound();
        return Ok(await peers.ReadAsync<List<OfficerLookup>>("Officer", $"api/v1/officers?regionId={row.RegionId:D}", ct) ?? []);
    }

    [HttpPost("{id:guid}/submit-verification")]
    public async Task<IActionResult> Submit(Guid id, SubmitRequest input, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null) return NotFound();
        if (row.Status != "PendingQuotations" || row.Version != input.Version) return Conflict();
        var officers = await peers.ReadAsync<List<OfficerLookup>>("Officer", $"api/v1/officers?regionId={row.RegionId:D}", ct) ?? [];
        if (!officers.Any(x => x.Id == input.OfficerId && x.RegionId == row.RegionId && x.IsActive))
            return BadRequest("Select an active regional officer.");
        if ((await Quotations(row, ct)).Count == 0) return Conflict("A current supplier quotation is required.");

        row.AssignedOfficerId = input.OfficerId;
        row.Status = "UnderVerification";
        await db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [HttpPost("{id:guid}/verification-result")]
    public async Task<IActionResult> Synchronize(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null) return NotFound();
        if (row.Status is "Approved" or "Rejected" or "Ordered") return Ok(row);
        if (row.Status != "UnderVerification") return Conflict();
        var decision = await ReadDecision(row, ct);
        if (decision is null) return NotFound();
        row.Status = decision.Status;
        await db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [HttpGet("{id:guid}/verification-result")]
    public async Task<IActionResult> VerificationResult(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null || row.Status is not ("Approved" or "Rejected" or "Ordered")) return NotFound();
        var decision = await ReadDecision(row, ct);
        return decision is null ? NotFound() : Ok(decision);
    }

    [HttpGet("{id:guid}/approved-quotations")]
    public async Task<IActionResult> Compare(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null) return NotFound();
        if (row.Status != "Approved") return Conflict();
        return Ok(await Approved(row, ct));
    }

    [HttpPost("{id:guid}/order")]
    public async Task<IActionResult> Order(Guid id, ConfirmOrder input, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null) return NotFound();
        if (row.Status == "Ordered")
        {
            var existing = await db.Orders.SingleAsync(x => x.RequestId == id, ct);
            return existing.QuotationId == input.QuotationId ? Ok(existing) : Conflict();
        }
        if (row.Status != "Approved") return Conflict();
        var quotation = (await Approved(row, ct)).SingleOrDefault(x => x.QuotationId == input.QuotationId);
        if (quotation is null) return Conflict("Choose a current approved quotation.");
        var order = new SupplyOrder
        {
            RequestId = id, FarmerId = row.FarmerId, SupplierId = quotation.SupplierId,
            QuotationId = quotation.QuotationId, TotalPrice = quotation.TotalPrice
        };
        db.Orders.Add(order);
        row.Status = "Ordered";
        await db.SaveChangesAsync(ct);
        return Ok(order);
    }

    private IQueryable<SupplyRequest> Owned
    {
        get
        {
            var subject = Guid.Parse(User.FindFirst("sub")!.Value);
            return db.Requests.Where(r => db.Farmers.Any(f => f.Id == r.FarmerId && f.UserId == subject && f.IsActive));
        }
    }

    private Task<SupplyRequest?> Find(Guid id, CancellationToken ct) =>
        Owned.SingleOrDefaultAsync(x => x.Id == id, ct);

    private async Task<Decision?> ReadDecision(SupplyRequest row, CancellationToken ct)
    {
        var result = await peers.ReadAsync<Decision>("Officer", $"api/v1/verifications/by-request/{row.Id:D}/decision?requestVersion={row.Version}&farmerId={row.FarmerId:D}&officerId={row.AssignedOfficerId:D}", ct);
        if (result is not null && (result.RequestId != row.Id || result.FarmerId != row.FarmerId ||
            result.OfficerId != row.AssignedOfficerId || result.RequestVersion != row.Version ||
            result.Status is not ("Approved" or "Rejected") || result.ApprovedQuotations is null ||
            result.Status == "Approved" && result.ApprovedQuotations.Count == 0))
            throw new System.Text.Json.JsonException("Inconsistent verification decision.");
        return result;
    }

    private async Task<List<Quotation>> Approved(SupplyRequest row, CancellationToken ct)
    {
        var decision = await ReadDecision(row, ct);
        if (decision?.Status != "Approved") return [];
        return (await Quotations(row, ct)).Where(q => decision.ApprovedQuotations.Any(a =>
            a.QuotationId == q.QuotationId && a.QuotationVersion == q.Version && a.SupplierId == q.SupplierId))
            .OrderBy(q => q.TotalPrice).ToList();
    }

    private async Task<List<Quotation>> Quotations(SupplyRequest row, CancellationToken ct)
    {
        var quotes = await peers.ReadAsync<List<Quotation>>("Supplier", $"api/v1/quotations?requestId={row.Id:D}", ct) ?? [];
        if (quotes.Any(q => q is null || q.RequestId != row.Id) || quotes.Select(q => q.QuotationId).Distinct().Count() != quotes.Count)
            throw new System.Text.Json.JsonException("Inconsistent supplier quotation data.");
        return quotes.Where(q => q.Status == "Submitted" && q.RequestVersion == row.Version && q.Version > 0 &&
            q.QuotationId != Guid.Empty && q.SupplierId != Guid.Empty && q.TotalPrice > 0 &&
            q.OfferedQuantity >= row.Quantity && q.Unit.Equals(row.Unit, StringComparison.OrdinalIgnoreCase) &&
            q.ValidUntil > DateTimeOffset.UtcNow).ToList();
    }
}