using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Officer.API.Data;
using Officer.API.Models;
using Officer.API.Security;

namespace Officer.API.Controllers;

[ApiController, Route("api/v1/officers")]
public sealed class OfficersController(OfficerDbContext db) : ControllerBase
{
    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Register(RegisterOfficer input, CancellationToken ct)
    {
        if (!UserIdentity.TryNormalize(input.UserId.ToString(), out var userId) || input.RegionId == Guid.Empty) return BadRequest();
        if (await db.Officers.AnyAsync(x => x.UserId == userId, ct)) return Conflict();
        var profile = new OfficerProfile { UserId = userId, RegionId = input.RegionId, FullName = input.FullName.Trim() };
        db.Officers.Add(profile);
        await db.SaveChangesAsync(ct);
        return StatusCode(201, profile);
    }

    [HttpGet("me"), Authorize(Roles = "Officer")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        var profile = await db.Officers.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == subject && x.IsActive, ct);
        return profile is null ? NotFound() : Ok(profile);
    }

    [HttpGet, Authorize(Policy = "FromFarmer")]
    public async Task<IActionResult> Regional(Guid regionId, CancellationToken ct)
    {
        if (regionId == Guid.Empty) return BadRequest();
        return Ok(await db.Officers.AsNoTracking().Where(x => x.RegionId == regionId && x.IsActive)
            .OrderBy(x => x.FullName).Select(x => new { x.Id, x.RegionId, x.FullName, x.IsActive }).ToListAsync(ct));
    }
}