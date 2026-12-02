using Farmer.API.Data;
using Farmer.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Farmer.API.Controllers;

[ApiController, Route("api/v1/crops")]
public sealed class CropsController(FarmerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Browse(string? search, CancellationToken ct)
    {
        search = search?.Trim() ?? "";
        if (search.Length > 150) return BadRequest();
        return Ok(await db.Crops.AsNoTracking().Where(x => x.Status == "Active" &&
            (x.CropName.Contains(search) || x.Category.Contains(search) || x.Location.Contains(search)))
            .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var row = await db.Crops.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Status == "Active", ct);
        return row is null ? NotFound() : Ok(row);
    }

    [Authorize(Roles = "Farmer"), HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await OwnCrops().AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync(ct));

    [Authorize(Roles = "Farmer"), HttpPost]
    public async Task<IActionResult> Publish(CropInput input, CancellationToken ct)
    {
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        var owner = await db.Farmers.SingleOrDefaultAsync(x => x.UserId == subject && x.IsActive, ct);
        if (owner is null) return Forbid();
        var row = new CropListing { FarmerId = owner.Id };
        Apply(row, input);
        db.Crops.Add(row);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = row.Id }, row);
    }

    [Authorize(Roles = "Farmer"), HttpPut("{id:guid}")]
    public async Task<IActionResult> Edit(Guid id, CropInput input, CancellationToken ct)
    {
        var row = await OwnCrops().SingleOrDefaultAsync(x => x.Id == id && x.Status == "Active", ct);
        if (row is null) return NotFound();
        Apply(row, input);
        await db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [Authorize(Roles = "Farmer"), HttpPatch("{id:guid}/sold")]
    public async Task<IActionResult> MarkSold(Guid id, CancellationToken ct)
    {
        var row = await OwnCrops().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return NotFound();
        row.Status = "Sold";
        await db.SaveChangesAsync(ct);
        return Ok(row);
    }

    private IQueryable<CropListing> OwnCrops()
    {
        var subject = Guid.Parse(User.FindFirst("sub")!.Value);
        return db.Crops.Where(x => db.Farmers.Any(f => f.Id == x.FarmerId && f.UserId == subject && f.IsActive));
    }

    private static void Apply(CropListing row, CropInput input)
    {
        row.CropName = input.CropName.Trim();
        row.Category = input.Category.Trim();
        row.Unit = input.Unit.Trim();
        row.Location = input.Location.Trim();
        row.Quantity = input.Quantity;
        row.PricePerUnit = input.PricePerUnit;
        row.PublicContact = input.PublicContact.Trim();
    }
}