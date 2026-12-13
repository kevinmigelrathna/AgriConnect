using System.Security.Claims;
using AgriConnect.AdminService.Data;
using AgriConnect.AdminService.DTOs;
using AgriConnect.AdminService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgriConnect.AdminService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RegionsController : ControllerBase
    {
        private readonly AdminDbContext _context;

        public RegionsController(AdminDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Public endpoint returning active agricultural regions for registration and filtering dropdowns.
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<Region>>> GetRegions([FromQuery] bool includeInactive = false)
        {
            if (includeInactive && User.Identity?.IsAuthenticated != true) return Unauthorized();
            if (includeInactive && !User.IsInRole("Admin")) return Forbid();
            var query = _context.Regions.AsQueryable();
            if (!includeInactive)
            {
                query = query.Where(r => r.IsActive);
            }

            return Ok(await query.OrderBy(r => r.Name).ToListAsync());
        }

        /// <summary>
        /// Adds a new Sri Lankan agricultural region (Admin only).
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<ActionResult<Region>> CreateRegion([FromBody] RegionDto dto)
        {
            var cleanName = dto.Name.Trim();
            if (await _context.Regions.AnyAsync(r => r.Name.ToLower() == cleanName.ToLower()))
            {
                return Conflict(new { message = $"Region '{cleanName}' already exists." });
            }

            var region = new Region
            {
                Name = cleanName,
                Province = dto.Province.Trim(),
                IsActive = dto.IsActive
            };

            _context.Regions.Add(region);
            await _context.SaveChangesAsync();

            _context.AuditLogs.Add(new AuditLog
            {
                PerformedByUserId = GetAdminId(),
                PerformedByEmail = User.FindFirstValue(ClaimTypes.Email) ?? "unknown",
                Action = "CreateRegion",
                TargetEntity = "Region",
                TargetId = region.Id,
                Details = $"Added region {region.Name} ({region.Province})",
                Timestamp = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetRegions), new { id = region.Id }, region);
        }

        /// <summary>
        /// Updates an existing region's name, province, or active status (Admin only).
        /// </summary>
        [HttpPut("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<ActionResult<Region>> UpdateRegion(int id, [FromBody] RegionDto dto)
        {
            var region = await _context.Regions.FindAsync(id);
            if (region == null) return NotFound(new { message = $"Region #{id} not found." });

            var cleanName = dto.Name.Trim();
            if (await _context.Regions.AnyAsync(r => r.Id != id && r.Name.ToLower() == cleanName.ToLower()))
                return Conflict(new { message = "A district with this name already exists." });
            region.Name = cleanName;
            region.Province = dto.Province.Trim();
            region.IsActive = dto.IsActive;

            _context.AuditLogs.Add(new AuditLog
            {
                PerformedByUserId = GetAdminId(),
                PerformedByEmail = User.FindFirstValue(ClaimTypes.Email) ?? "unknown",
                Action = "UpdateRegion",
                TargetEntity = "Region",
                TargetId = region.Id,
                Details = $"Updated region {region.Name} (Active={region.IsActive})",
                Timestamp = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return Ok(region);
        }

        private int GetAdminId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    }
}