using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Officer.API.Data;
using Officer.API.Models;

namespace Officer.API.Controllers;

[ApiController, Route("api/v1/recommendations")]
public sealed class RecommendationsController(OfficerDbContext db) : ControllerBase
{
    [HttpGet, Authorize(Roles = "Officer")]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await db.Recommendations.AsNoTracking().Where(x => ActiveOfficers.Contains(x.OfficerId))
            .OrderByDescending(x => x.PublishedAt).ToListAsync(ct));

    [HttpPost, Authorize(Roles = "Officer")]
    public async Task<IActionResult> Publish(PublishRecommendation input, CancellationToken ct)
    {
        var record = await db.Verifications.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == input.VerificationId && ActiveOfficers.Contains(x.OfficerId), ct);
        if (record is null) return NotFound();
        var advice = new Recommendation
        {
            VerificationId = record.Id, RequestId = record.RequestId, RequestVersion = record.RequestVersion,
            FarmerId = record.FarmerId, OfficerId = record.OfficerId, RegionId = record.RegionId,
            Title = input.Title.Trim(), Advice = input.Advice.Trim()
        };
        db.Recommendations.Add(advice);
        await db.SaveChangesAsync(ct);
        return StatusCode(201, advice);
    }

    [HttpPost("{id:guid}/withdraw"), Authorize(Roles = "Officer")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken ct)
    {
        var advice = await db.Recommendations.SingleOrDefaultAsync(x => x.Id == id && ActiveOfficers.Contains(x.OfficerId), ct);
        if (advice is null) return NotFound();
        advice.Status = "Withdrawn";
        await db.SaveChangesAsync(ct);
        return Ok(advice);
    }

    [HttpGet("farmer/{farmerId:guid}"), Authorize(Policy = "FromFarmer")]
    public async Task<IActionResult> ForFarmer(Guid farmerId, CancellationToken ct) =>
        Ok(await db.Recommendations.AsNoTracking().Where(x => x.FarmerId == farmerId && x.Status == "Published")
            .OrderByDescending(x => x.PublishedAt).ToListAsync(ct));

    private IQueryable<Guid> ActiveOfficers
    {
        get
        {
            var subject = Guid.Parse(User.FindFirst("sub")!.Value);
            return db.Officers.Where(x => x.UserId == subject && x.IsActive).Select(x => x.Id);
        }
    }
}