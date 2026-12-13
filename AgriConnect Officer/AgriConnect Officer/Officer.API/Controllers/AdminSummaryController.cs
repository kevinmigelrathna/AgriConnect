using Officer.API.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Officer.API.Controllers;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/summary")]
public sealed class AdminSummaryController(OfficerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(new { officers = await db.Officers.CountAsync(ct), verifications = await db.Verifications.CountAsync(ct), assessments = await db.Assessments.CountAsync(ct), recommendations = await db.Recommendations.CountAsync(ct) });
}
