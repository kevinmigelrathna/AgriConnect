using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupplierService.Data;
using SupplierService.Models;

namespace SupplierService.Controllers
{
    [ApiController]
    [Route("api/[controller]")] // Exposes endpoints at /api/notifications
    [Authorize] // Requires a valid JWT token for all notification endpoints
    public class NotificationsController : ControllerBase
    {
        private readonly SupplierDbContext _context;

        public NotificationsController(SupplierDbContext context)
        {
            _context = context;
        }

        // GET: api/notifications?region=Anuradhapura (Regional suppliers fetch supply requests for their district)
        [HttpGet]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<ActionResult<IEnumerable<RegionalNotification>>> GetRegionalNotifications(
            [FromQuery] string? region,
            [FromQuery] bool? unreadOnly)
        {
            var query = _context.RegionalNotifications.AsQueryable();

            if (!string.IsNullOrWhiteSpace(region))
                query = query.Where(n => n.Region.ToLower() == region.ToLower());

            if (unreadOnly == true)
                query = query.Where(n => !n.IsRead);

            // Return newest regional alerts first
            return Ok(await query.OrderByDescending(n => n.CreatedAt).ToListAsync());
        }

        // POST: api/notifications/regional (Called when a Farmer posts a supply request to alert regional suppliers)
        [HttpPost("regional")]
        [Authorize(Roles = "Farmer,Admin")]
        public async Task<ActionResult<RegionalNotification>> CreateRegionalNotification(RegionalNotification notification)
        {
            notification.IsRead = false;
            notification.CreatedAt = DateTime.UtcNow;

            // Auto-generate a descriptive alert message if the caller leaves it blank
            if (string.IsNullOrWhiteSpace(notification.Message))
            {
                notification.Message = $"New supply request in {notification.Region}: {notification.RequestedQuantity} of {notification.ItemName}.";
            }

            _context.RegionalNotifications.Add(notification);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetRegionalNotifications), new { region = notification.Region }, notification);
        }

        // PATCH: api/notifications/{id}/read (Marks a regional notification as read by a supplier)
        [HttpPatch("{id}/read")]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var notification = await _context.RegionalNotifications.FindAsync(id);
            if (notification == null)
                return NotFound(new { message = $"Notification with ID {id} not found." });

            notification.IsRead = true;
            await _context.SaveChangesAsync();

            return Ok(notification);
        }
    }
}