using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Officer.API.Data;

namespace Officer.API.Controllers;

[ApiController, Authorize(Policy = "FromFarmer"), Route("api/v1/verifications")]
public sealed class DecisionsController(OfficerDbContext db) : ControllerBase
{
    [HttpGet("by-request/{requestId:guid}/decision")]
    public async Task<IActionResult> Get(Guid requestId, int requestVersion, Guid farmerId, Guid officerId, CancellationToken ct)
    {
        var record = await db.Verifications.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId &&
            x.RequestVersion == requestVersion && x.FarmerId == farmerId && x.OfficerId == officerId &&
            (x.Status == "Approved" || x.Status == "Rejected"), ct);
        if (record is null) return NotFound();

        return Ok(new
        {
            VerificationId = record.Id, record.RequestId, record.RequestVersion, record.FarmerId, record.OfficerId,
            record.Status, record.Remarks, record.DecisionAt,
            ApprovedQuotations = await db.Assessments.AsNoTracking().Where(x => x.VerificationId == record.Id && x.Approved)
                .Select(x => new { x.QuotationId, x.QuotationVersion, x.SupplierId }).ToListAsync(ct)
        });
    }
}