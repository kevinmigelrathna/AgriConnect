using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupplierService.Data;
using SupplierService.Models;
using SupplierService.Security;

namespace SupplierService.Controllers
{
    [ApiController] // Enables automatic model validation and API-specific behaviors
    [Route("api/[controller]")] // Exposes endpoints at /api/inventory
    [Authorize] // Requires a valid JWT token issued by AdminService for all endpoints
    public class InventoryController : ControllerBase
    {
        private readonly SupplierDbContext _context;

        // Inject SupplierDbContext via Dependency Injection to access AgriConnect_SupplierDB
        public InventoryController(SupplierDbContext context)
        {
            _context = context;
        }

        // GET: api/inventory (Accessible by any authenticated user; supports filtering by supplier, category, or region)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryItem>>> GetAllItems(
            [FromQuery] int? supplierId,
            [FromQuery] string? category,
            [FromQuery] string? region)
        {
            var query = _context.InventoryItems.AsQueryable();

            if (supplierId.HasValue)
                query = query.Where(i => i.SupplierId == supplierId.Value);

            if (!string.IsNullOrWhiteSpace(category))
                query = query.Where(i => i.Category.ToLower() == category.ToLower());

            if (!string.IsNullOrWhiteSpace(region))
                query = query.Where(i => i.Region.ToLower() == region.ToLower());

            return Ok(await query.ToListAsync());
        }

        // GET: api/inventory/{id} (Retrieve a single inventory item by ID)
        [HttpGet("{id}")]
        public async Task<ActionResult<InventoryItem>> GetItemById(int id)
        {
            var item = await _context.InventoryItems.FindAsync(id);

            if (item == null)
                return NotFound(new { message = $"Inventory item with ID {id} not found." });

            return Ok(item);
        }

        // POST: api/inventory (Add a new agricultural product; restricted to Suppliers and Admins)
        [HttpPost]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<ActionResult<InventoryItem>> AddItem(InventoryItem item)
        {
            item.Id = 0;
            if (!User.IsInRole("Admin")) item.SupplierId = User.Id();
            item.LastUpdated = DateTime.UtcNow;

            _context.InventoryItems.Add(item);
            await _context.SaveChangesAsync();

            // Return HTTP 201 Created with the URI of the newly created resource
            return CreatedAtAction(nameof(GetItemById), new { id = item.Id }, item);
        }

        // PUT: api/inventory/{id} (Update product details, region, price, or stock; restricted to Suppliers and Admins)
        [HttpPut("{id}")]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<IActionResult> UpdateItem(int id, InventoryItem updatedItem)
        {
            var existingItem = await _context.InventoryItems.FindAsync(id);
            if (existingItem == null)
                return NotFound(new { message = $"Inventory item with ID {id} not found." });

            if (!User.CanManage(existingItem.SupplierId)) return Forbid();

            // Update editable fields while preserving the primary key and owner
            if (User.IsInRole("Admin")) existingItem.SupplierId = updatedItem.SupplierId;
            existingItem.ItemName = updatedItem.ItemName;
            existingItem.Category = updatedItem.Category;
            existingItem.Region = updatedItem.Region;
            existingItem.QuantityAvailable = updatedItem.QuantityAvailable;
            existingItem.Unit = updatedItem.Unit;
            existingItem.UnitPrice = updatedItem.UnitPrice;
            existingItem.LastUpdated = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return Ok(existingItem);
        }

        // DELETE: api/inventory/{id} (Remove an item from supplier inventory; restricted to Suppliers and Admins)
        [HttpDelete("{id}")]
        [Authorize(Roles = "Supplier,Admin")]
        public async Task<IActionResult> DeleteItem(int id)
        {
            var item = await _context.InventoryItems.FindAsync(id);
            if (item == null)
                return NotFound(new { message = $"Inventory item with ID {id} not found." });

            if (!User.CanManage(item.SupplierId)) return Forbid();

            _context.InventoryItems.Remove(item);
            await _context.SaveChangesAsync();

            return Ok(new { message = $"Inventory item '{item.ItemName}' deleted successfully." });
        }
    }
}