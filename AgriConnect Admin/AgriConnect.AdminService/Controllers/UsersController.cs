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
    [Authorize(Roles = "Admin")]
    public class UsersController : ControllerBase
    {
        private readonly AdminDbContext _context;

        public UsersController(AdminDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Lists all platform users with optional filtering by role, region, or pending approval status.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<UserResponseDto>>> GetAllUsers(
            [FromQuery] string? role = null,
            [FromQuery] string? region = null,
            [FromQuery] bool? pendingOnly = null)
        {
            var query = _context.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(role))
                query = query.Where(u => u.Role.ToLower() == role.Trim().ToLower());

            if (!string.IsNullOrWhiteSpace(region))
                query = query.Where(u => u.Region.ToLower() == region.Trim().ToLower());

            if (pendingOnly == true)
                query = query.Where(u => !u.IsApproved);

            var users = await query
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new UserResponseDto
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Email = u.Email,
                    Role = u.Role,
                    Region = u.Region,
                    PhoneNumber = u.PhoneNumber,
                    IsApproved = u.IsApproved,
                    IsActive = u.IsActive,
                    CreatedAt = u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        /// <summary>
        /// Retrieves a single user profile by ID.
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<UserResponseDto>> GetUserById(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound(new { message = $"User #{id} not found." });

            return Ok(new UserResponseDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role,
                Region = user.Region,
                PhoneNumber = user.PhoneNumber,
                IsApproved = user.IsApproved,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }

        /// <summary>
        /// Approves, rejects, suspends, or reactivates a user account and logs the admin action.
        /// </summary>
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult<UserResponseDto>> UpdateUserStatus(int id, [FromBody] UpdateUserStatusDto dto)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound(new { message = $"User #{id} not found." });

            // Prevent an admin from accidentally suspending their own active account
            var currentAdminId = GetCurrentAdminId();
            if (user.Role == "Admin" && (dto.IsActive == false || dto.IsApproved == false))
            {
                return BadRequest(new { message = "Administrator accounts cannot be suspended or unapproved through this endpoint." });
            }

            var changes = new List<string>();
            if (dto.IsApproved.HasValue && user.IsApproved != dto.IsApproved.Value)
            {
                user.IsApproved = dto.IsApproved.Value;
                changes.Add($"IsApproved={user.IsApproved}");
            }

            if (dto.IsActive.HasValue && user.IsActive != dto.IsActive.Value)
            {
                user.IsActive = dto.IsActive.Value;
                changes.Add($"IsActive={user.IsActive}");
            }

            if (changes.Any())
            {
                _context.AuditLogs.Add(new AuditLog
                {
                    PerformedByUserId = currentAdminId,
                    PerformedByEmail = User.FindFirstValue(ClaimTypes.Email) ?? "unknown",
                    Action = "UpdateUserStatus",
                    TargetEntity = "User",
                    TargetId = user.Id,
                    Details = $"Updated {user.Email} ({user.Role}): {string.Join(", ", changes)}",
                    Timestamp = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
            }

            return Ok(new UserResponseDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role,
                Region = user.Region,
                PhoneNumber = user.PhoneNumber,
                IsApproved = user.IsApproved,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            });
        }

        /// <summary>
        /// Returns aggregated counts for the Admin Dashboard KPI cards.
        /// </summary>
        [HttpGet("dashboard-summary")]
        public async Task<ActionResult<AdminDashboardSummaryDto>> GetDashboardSummary()
        {
            var summary = new AdminDashboardSummaryDto
            {
                TotalUsers = await _context.Users.CountAsync(),
                TotalFarmers = await _context.Users.CountAsync(u => u.Role == "Farmer"),
                TotalSuppliers = await _context.Users.CountAsync(u => u.Role == "Supplier"),
                TotalOfficers = await _context.Users.CountAsync(u => u.Role == "Officer"),
                PendingApprovals = await _context.Users.CountAsync(u => !u.IsApproved),
                ActiveRegions = await _context.Regions.CountAsync(r => r.IsActive)
            };

            return Ok(summary);
        }

        /// <summary>
        /// Permanently deletes a non-admin user account and records an audit entry.
        /// </summary>
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound(new { message = $"User #{id} not found." });

            if (user.Role == "Admin" || user.Id == GetCurrentAdminId())
            {
                return BadRequest(new { message = "Administrator accounts cannot be deleted through this endpoint." });
            }

            _context.Users.Remove(user);
            _context.AuditLogs.Add(new AuditLog
            {
                PerformedByUserId = GetCurrentAdminId(),
                PerformedByEmail = User.FindFirstValue(ClaimTypes.Email) ?? "unknown",
                Action = "DeleteUser",
                TargetEntity = "User",
                TargetId = user.Id,
                Details = $"Deleted user account {user.Email} ({user.Role})",
                Timestamp = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return NoContent();
        }

        private int GetCurrentAdminId()
        {
            return int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
        }
    }
}