using Farmer.API.Data;
using Farmer.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Authorize(Roles = "Farmer"), Route("api/v1/farmers")]
public sealed class FarmersController(FarmerDbContext db) : ControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        var farmer = await db.Farmers.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == subject && x.IsActive, ct);
        return farmer is null ? NotFound() : Ok(farmer);
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterFarmer input, CancellationToken ct)
    {
        if (input.RegionId == Guid.Empty) return BadRequest("A region is required.");
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        if (await db.Farmers.AnyAsync(x => x.UserId == subject, ct)) return Conflict();
        var farmer = new FarmerProfile { UserId = subject, FullName = input.FullName.Trim(), RegionId = input.RegionId };
        db.Farmers.Add(farmer);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Me), farmer);
    }
}