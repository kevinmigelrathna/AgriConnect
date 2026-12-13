using SupplierService.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace SupplierService.Controllers;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/summary")]
public sealed class AdminSummaryController(SupplierDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(new { inventoryItems = await db.InventoryItems.CountAsync(ct), quotations = await db.Quotations.CountAsync(ct), deliveries = await db.Deliveries.CountAsync(ct) });
}
