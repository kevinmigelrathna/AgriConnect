using System.Text.Json;
using Farmer.API.Data;
using Farmer.API.Integrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Authorize(Roles = "Farmer"), Route("api/v1")]
public sealed class DashboardController(FarmerDbContext db, PeerClient peers) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var farmerId = await FarmerId(ct);
        if (farmerId is null) return Forbid();
        return Ok(new
        {
            FarmerId = farmerId,
            Requests = await db.Requests.CountAsync(x => x.FarmerId == farmerId, ct),
            ActiveCrops = await db.Crops.CountAsync(x => x.FarmerId == farmerId && x.Status == "Active", ct),
            Orders = await db.Orders.CountAsync(x => x.FarmerId == farmerId && x.IsConfirmed, ct)
        });
    }

    [HttpGet("orders")]
    public async Task<IActionResult> Orders(CancellationToken ct)
    {
        var farmerId = await FarmerId(ct);
        if (farmerId is null) return Forbid();
        return Ok(await db.Orders.AsNoTracking().Where(x => x.FarmerId == farmerId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(ct));
    }

    [HttpGet("recommendations")]
    public async Task<IActionResult> Recommendations(CancellationToken ct)
    {
        var farmerId = await FarmerId(ct);
        if (farmerId is null) return Forbid();
        return Ok(await peers.ReadAsync<List<JsonElement>>("Officer", $"api/v1/recommendations/farmer/{farmerId:D}", ct) ?? []);
    }

    private Task<Guid?> FarmerId(CancellationToken ct)
    {
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        return db.Farmers.Where(x => x.UserId == subject && x.IsActive).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
    }
}