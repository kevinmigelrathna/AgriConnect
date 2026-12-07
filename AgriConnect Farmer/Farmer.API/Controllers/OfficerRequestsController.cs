using Farmer.API.Data;
using Farmer.API.Integrations;
using Farmer.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Authorize(Policy = "FromOfficer"), Route("api/v1/officer-requests")]
public sealed class OfficerRequestsController(FarmerDbContext db, SupplierClient supplier) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(Guid regionId, CancellationToken ct)
    {
        if (regionId == Guid.Empty) return BadRequest();
        return Ok(await db.Requests.AsNoTracking().Where(x => x.RegionId == regionId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var row = await db.Requests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? NotFound() : Ok(row);
    }

    [HttpGet("{id:guid}/quotations")]
    public async Task<IActionResult> Quotations(Guid id, CancellationToken ct)
    {
        var delegated = await HttpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        if (!delegated.Succeeded || delegated.Principal?.IsInRole("Officer") != true) return Unauthorized();
        var row = await db.Requests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Status == "UnderVerification", ct);
        if (row is null) return NotFound();
        return Ok(await supplier.Quotations(row, Request.Headers.Authorization.ToString(), ct));
    }
}