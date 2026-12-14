using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupplierService.Data;
using SupplierService.Models;
using SupplierService.Security;

namespace SupplierService.Controllers
{
    [ApiController]
    [Route("api/[controller]")] // Exposes endpoints at /api/quotations
    [Authorize] // Requires a valid JWT token for all quotation endpoints
    public class QuotationsController : ControllerBase
    {
        private readonly SupplierDbContext _context;
        private readonly IConfiguration _config;

        // Stops two simultaneous requests from both deducting stock.
        private static readonly SemaphoreSlim StatusChanges = new(1, 1);

        public QuotationsController(SupplierDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        // GET: api/quotations (Accessible by any authenticated user; filterable by supplierId or supplyRequestId)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Quotation>>> GetAllQuotations(
            [FromQuery] int? supplierId,
            [FromQuery] int? supplyRequestId)
        {
            var query = _context.Quotations.AsQueryable();

            // A supplier sees only their own quotations, whatever the query string says
            if (User.IsInRole("Supplier")) supplierId = User.Id();

            if (supplierId.HasValue)
                query = query.Where(q => q.SupplierId == supplierId.Value);

            if (supplyRequestId.HasValue)
                query = query.Where(q => q.SupplyRequestId == supplyRequestId.Value);

            return Ok(await query.ToListAsync());
        }

        // GET: api/quotations/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<Quotation>> GetQuotationById(int id)
        {
            var quotation = await _context.Quotations.FindAsync(id);

            if (quotation == null)
                return NotFound(new { message = $"Quotation with ID {id} not found." });

            if (User.IsInRole("Supplier") && !User.CanManage(quotation.SupplierId)) return Forbid();

            return Ok(quotation);
        }

        // POST: api/quotations (Submit a quotation for a farmer's supply request; restricted to Suppliers and Admins)
        [HttpPost]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<ActionResult<Quotation>> CreateQuotation(Quotation quotation)
        {
            // Verify that the referenced inventory item exists in the supplier's stock
            var item = await _context.InventoryItems.FindAsync(quotation.InventoryItemId);
            if (item == null)
                return BadRequest(new { message = $"Inventory item ID {quotation.InventoryItemId} does not exist." });

            quotation.Id = 0;
            if (!User.IsInRole("Admin")) quotation.SupplierId = User.Id();
            if (item.SupplierId != quotation.SupplierId)
                return BadRequest(new { message = "You can only quote items from your own inventory." });

            // Validate that sufficient stock is available to fulfill the quoted quantity
            if (item.QuantityAvailable < quotation.QuotedQuantity)
                return BadRequest(new { message = $"Insufficient stock. Available: {item.QuantityAvailable} {item.Unit}." });

            // Automatically calculate total price if not explicitly provided
            if (quotation.TotalPrice <= 0)
                quotation.TotalPrice = item.UnitPrice * quotation.QuotedQuantity;

            quotation.Status = "Pending";
            quotation.CreatedAt = DateTime.UtcNow;

            _context.Quotations.Add(quotation);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetQuotationById), new { id = quotation.Id }, quotation);
        }

        // PATCH: api/quotations/{id}/status
        // Only Farmer.API (after officer approval) or an Admin may accept or reject.
        [HttpPatch("{id}/status")]
        [Authorize(Roles = "Farmer,Admin")]
        public async Task<IActionResult> UpdateQuotationStatus(int id, [FromBody] StatusUpdateRequest request)
        {
            if (!User.IsInRole("Admin") && !Request.IsFromFarmerApi(_config)) return Forbid();

            var allowedStatuses = new[] { "Accepted", "Rejected" };
            if (!allowedStatuses.Contains(request.Status))
                return BadRequest(new { message = "Invalid status. Allowed values: Accepted, Rejected." });

            await StatusChanges.WaitAsync();
            try
            {
                var quotation = await _context.Quotations.FindAsync(id);
                if (quotation == null)
                    return NotFound(new { message = $"Quotation with ID {id} not found." });

                // Repeating the same decision is harmless (safe to retry)
                if (quotation.Status == request.Status) return Ok(quotation);

                // Accepted and Rejected are final, so stock can only be deducted once
                if (quotation.Status != "Pending")
                    return BadRequest(new { message = $"Quotation is already {quotation.Status} and cannot be changed." });

                if (request.Status == "Accepted")
                {
                    var item = await _context.InventoryItems.FindAsync(quotation.InventoryItemId);
                    if (item == null || item.QuantityAvailable < quotation.QuotedQuantity)
                        return BadRequest(new { message = "Cannot accept quotation due to insufficient inventory stock." });

                    item.QuantityAvailable -= quotation.QuotedQuantity;
                    item.LastUpdated = DateTime.UtcNow;
                }

                quotation.Status = request.Status;
                await _context.SaveChangesAsync();

                return Ok(quotation);
            }
            finally
            {
                StatusChanges.Release();
            }
        }
    }

    // Shared DTO used by QuotationsController and DeliveriesController for HTTP PATCH status updates
    public class StatusUpdateRequest
    {
        public string Status { get; set; } = string.Empty;
    }
}