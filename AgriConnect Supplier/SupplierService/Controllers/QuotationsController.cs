using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupplierService.Data;
using SupplierService.Models;

namespace SupplierService.Controllers
{
    [ApiController]
    [Route("api/[controller]")] // Exposes endpoints at /api/quotations
    [Authorize] // Requires a valid JWT token for all quotation endpoints
    public class QuotationsController : ControllerBase
    {
        private readonly SupplierDbContext _context;

        public QuotationsController(SupplierDbContext context)
        {
            _context = context;
        }

        // GET: api/quotations (Accessible by any authenticated user; filterable by supplierId or supplyRequestId)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Quotation>>> GetAllQuotations(
            [FromQuery] int? supplierId,
            [FromQuery] int? supplyRequestId)
        {
            var query = _context.Quotations.AsQueryable();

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

        // PATCH: api/quotations/{id}/status (Accept or Reject quotation; restricted to Farmers, Officers, and Admins)
        [HttpPatch("{id}/status")]
        [Authorize(Roles = "Farmer,Officer,Admin")]
        public async Task<IActionResult> UpdateQuotationStatus(int id, [FromBody] StatusUpdateRequest request)
        {
            var allowedStatuses = new[] { "Pending", "Accepted", "Rejected" };
            if (!allowedStatuses.Contains(request.Status))
                return BadRequest(new { message = "Invalid status. Allowed values: Pending, Accepted, Rejected." });

            var quotation = await _context.Quotations.FindAsync(id);
            if (quotation == null)
                return NotFound(new { message = $"Quotation with ID {id} not found." });

            // If transitioning to Accepted, deduct the quoted quantity from supplier inventory
            if (request.Status == "Accepted" && quotation.Status != "Accepted")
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
    }

    // Shared DTO used by QuotationsController and DeliveriesController for HTTP PATCH status updates
    public class StatusUpdateRequest
    {
        public string Status { get; set; } = string.Empty;
    }
}