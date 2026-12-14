using Farmer.API.Data;
using Farmer.API.Integrations;
using Farmer.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Authorize(Roles = "Farmer"), Route("api/v1/requests")]
public sealed class RequestsController(FarmerDbContext db, PeerClient peers, SupplierClient supplier, ILogger<RequestsController> logger) : ControllerBase
{
    private string Bearer => Request.Headers.Authorization.ToString();
    private static readonly SemaphoreSlim SupplierWrites = new(1, 1);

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
        if (input.Quantity != decimal.Truncate(input.Quantity)) return BadRequest("Supplier quantities must be whole numbers.");
        if (await supplier.Region(profile.RegionId, ct) is not { Length: > 0 and <= 50 }) return BadRequest("This region has no configured supplier district.");
        var row = new SupplyRequest
        {
            FarmerId = profile.Id, RegionId = profile.RegionId, ItemName = input.ItemName.Trim(),
            Quantity = input.Quantity, Unit = input.Unit.Trim(), DeliveryLocation = input.DeliveryLocation.Trim(),
            Description = input.Description?.Trim() ?? "", PreferredDate = input.PreferredDate
        };
        await SupplierWrites.WaitAsync(ct);
        try
        {
            db.Requests.Add(row);
            await db.SaveChangesAsync(ct);
            // Persist before calling the external service. If notification fails, keep the request retryable.
            try { await Notify(row, ct); }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException ||
                ex is OperationCanceledException && !ct.IsCancellationRequested)
            { logger.LogWarning(ex, "Supplier notification not confirmed for request {RequestId}", row.Id); }
        }
        finally { SupplierWrites.Release(); }
        return CreatedAtAction(nameof(Get), new { id = row.Id }, row);
    }

    [HttpPost("{id:guid}/notify-suppliers")]
    public async Task<IActionResult> RetryNotification(Guid id, CancellationToken ct)
    {
        await SupplierWrites.WaitAsync(ct);
        try
        {
            var row = await Find(id, ct);
            if (row is null) return NotFound();
            if (row.Status == "PendingNotification") await Notify(row, ct);
            return Ok(row);
        }
        finally { SupplierWrites.Release(); }
    }

    private async Task Notify(SupplyRequest row, CancellationToken ct)
    {
        await supplier.Notify(row, Bearer, ct);
        row.Status = "PendingQuotations";
        await db.SaveChangesAsync(ct);
    }

    [HttpGet("{id:guid}/quotations")]
    public async Task<IActionResult> PendingQuotes(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null) return NotFound();
        if (row.Status != "PendingQuotations") return Conflict();
        return Ok(await Quotations(row, ct));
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
        if (row is null || row.Status is not ("Approved" or "Rejected" or "Ordered" or "ConfirmingOrder")) return NotFound();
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
        await SupplierWrites.WaitAsync(ct);
        try
        {
            var row = await Find(id, ct);
            if (row is null) return NotFound();
            var existing = await db.Orders.SingleOrDefaultAsync(x => x.RequestId == id, ct);
            if (existing is not null && existing.QuotationId != input.QuotationId) return Conflict("Retry the same selected quotation.");
            if (row.Status == "Ordered" && existing is { IsConfirmed: true }) return Ok(existing);
            if (row.Status is not ("Approved" or "ConfirmingOrder")) return Conflict();
            var quotation = (await Approved(row, ct, existing is not null)).SingleOrDefault(x => x.QuotationId == input.QuotationId);
            if (quotation is null) return Conflict("Choose a current approved quotation or reconcile the pending order.");
            var order = existing ?? new SupplyOrder
            {
                RequestId = id, FarmerId = row.FarmerId, SupplierId = quotation.SupplierId,
                QuotationId = quotation.QuotationId, TotalPrice = quotation.TotalPrice
            };
            if (existing is null)
            {
                db.Orders.Add(order);
                row.Status = "ConfirmingOrder";
                await db.SaveChangesAsync(ct); // Reserve a single selection before changing remote stock.
            }
            if (order.TotalPrice != quotation.TotalPrice || order.SupplierId != quotation.SupplierId) return Conflict();
            try { await supplier.Accept(row, quotation, Bearer, ct); }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest)
            {
                // Supplier explicitly rejected the PATCH (e.g. stock no longer sufficient).
                // Unlike a timeout, this is a known unsuccessful update; permit a new selection.
                db.Orders.Remove(order);
                row.Status = "Approved";
                await db.SaveChangesAsync(ct);
                return Conflict("Supplier rejected the quotation acceptance. Refresh and choose an available quotation.");
            }
            order.IsConfirmed = true;
            row.Status = "Ordered";
            await db.SaveChangesAsync(ct);
            return Ok(order);
        }
        finally { SupplierWrites.Release(); }
    }

    [HttpGet("{id:guid}/pending-order")]
    public async Task<IActionResult> PendingOrder(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null || row.Status != "ConfirmingOrder") return NotFound();
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == id, ct);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpGet("{id:guid}/deliveries")]
    public async Task<IActionResult> Deliveries(Guid id, CancellationToken ct)
    {
        var row = await Find(id, ct);
        if (row is null || row.Status != "Ordered") return NotFound();
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == id && x.IsConfirmed, ct);
        return order is null ? NotFound() : Ok(await supplier.Deliveries(order, Bearer, ct));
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

    private async Task<List<Quotation>> Approved(SupplyRequest row, CancellationToken ct, bool includeAccepted = false)
    {
        var decision = await ReadDecision(row, ct);
        if (decision?.Status != "Approved") return [];
        return (await supplier.Quotations(row, Bearer, ct, includeAccepted)).Where(q => decision.ApprovedQuotations.Any(a =>
            a.QuotationId == q.QuotationId && a.QuotationVersion == q.Version && a.SupplierId == q.SupplierId))
            .OrderBy(q => q.TotalPrice).ToList();
    }

    private Task<List<Quotation>> Quotations(SupplyRequest row, CancellationToken ct) =>
        supplier.Quotations(row, Bearer, ct);
}
