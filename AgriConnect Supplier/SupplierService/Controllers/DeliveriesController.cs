using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupplierService.Data;
using SupplierService.Models;
using SupplierService.Security;

namespace SupplierService.Controllers
{
    [ApiController]
    [Route("api/[controller]")] // Exposes endpoints at /api/deliveries
    [Authorize] // Requires a valid JWT token for all delivery endpoints
    public class DeliveriesController : ControllerBase
    {
        private readonly SupplierDbContext _context;

        public DeliveriesController(SupplierDbContext context)
        {
            _context = context;
        }

        // GET: api/deliveries (Accessible by any authenticated user; filterable by supplierId or status)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Delivery>>> GetAllDeliveries(
            [FromQuery] int? supplierId,
            [FromQuery] string? status)
        {
            var query = _context.Deliveries.AsQueryable();

            if (User.IsInRole("Supplier")) supplierId = User.Id();

            if (supplierId.HasValue)
                query = query.Where(d => d.SupplierId == supplierId.Value);

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(d => d.Status.ToLower() == status.ToLower());

            return Ok(await query.ToListAsync());
        }

        // GET: api/deliveries/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<Delivery>> GetDeliveryById(int id)
        {
            var delivery = await _context.Deliveries.FindAsync(id);

            if (delivery == null)
                return NotFound(new { message = $"Delivery with ID {id} not found." });

            if (User.IsInRole("Supplier") && !User.CanManage(delivery.SupplierId)) return Forbid();

            return Ok(delivery);
        }

        // POST: api/deliveries (Schedule a delivery for an accepted quotation; restricted to Suppliers and Admins)
        [HttpPost]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<ActionResult<Delivery>> CreateDelivery(Delivery delivery)
        {
            // Ensure the delivery is linked to a valid, accepted quotation
            var quotation = await _context.Quotations.FindAsync(delivery.QuotationId);
            if (quotation == null)
                return BadRequest(new { message = $"Quotation ID {delivery.QuotationId} not found." });

            if (quotation.Status != "Accepted")
                return BadRequest(new { message = "Delivery can only be created for an Accepted quotation." });

            if (!User.CanManage(quotation.SupplierId)) return Forbid();

            if (await _context.Deliveries.AnyAsync(d => d.QuotationId == quotation.Id))
                return Conflict(new { message = "A delivery already exists for this quotation." });

            delivery.Id = 0;
            delivery.SupplierId = quotation.SupplierId;
            delivery.Status = "Pending";
            delivery.DispatchedDate = null;
            delivery.DeliveredDate = null;

            _context.Deliveries.Add(delivery);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetDeliveryById), new { id = delivery.Id }, delivery);
        }

        // PATCH: api/deliveries/{id}/status (Update delivery progress; restricted to Suppliers and Admins)
        [HttpPatch("{id}/status")]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<IActionResult> UpdateDeliveryStatus(int id, [FromBody] StatusUpdateRequest request)
        {
            var allowedStatuses = new[] { "Pending", "Dispatched", "Delivered" };
            if (!allowedStatuses.Contains(request.Status))
                return BadRequest(new { message = "Invalid status. Allowed values: Pending, Dispatched, Delivered." });

            var delivery = await _context.Deliveries.FindAsync(id);
            if (delivery == null)
                return NotFound(new { message = $"Delivery with ID {id} not found." });

            if (!User.CanManage(delivery.SupplierId)) return Forbid();

            delivery.Status = request.Status;

            // Automatically record timestamps when the order is dispatched or delivered
            if (request.Status == "Dispatched" && delivery.DispatchedDate == null)
                delivery.DispatchedDate = DateTime.UtcNow;

            if (request.Status == "Delivered")
            {
                delivery.DispatchedDate ??= DateTime.UtcNow;
                delivery.DeliveredDate = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            return Ok(delivery);
        }
    }
}