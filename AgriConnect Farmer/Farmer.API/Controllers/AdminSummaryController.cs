using Farmer.API.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/summary")]
public sealed class AdminSummaryController(FarmerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(new { farmers = await db.Farmers.CountAsync(ct), supplyRequests = await db.Requests.CountAsync(ct), orders = await db.Orders.CountAsync(ct), cropListings = await db.Crops.CountAsync(ct) });
}
