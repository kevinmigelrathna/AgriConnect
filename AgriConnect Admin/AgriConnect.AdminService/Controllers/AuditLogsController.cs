using AgriConnect.AdminService.Data;
using AgriConnect.AdminService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgriConnect.AdminService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class AuditLogsController : ControllerBase
    {
        private readonly AdminDbContext _context;

        public AuditLogsController(AdminDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Returns the most recent administrative audit trail entries.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<AuditLog>>> GetAuditLogs([FromQuery] int take = 50)
        {
            var limit = Math.Clamp(take, 1, 200);
            var logs = await _context.AuditLogs
                .OrderByDescending(l => l.Timestamp)
                .Take(limit)
                .ToListAsync();

            return Ok(logs);
        }
    }
}