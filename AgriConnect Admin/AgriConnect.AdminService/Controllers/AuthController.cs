using System.Security.Claims;
using AgriConnect.AdminService.Data;
using AgriConnect.AdminService.DTOs;
using AgriConnect.AdminService.Models;
using AgriConnect.AdminService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgriConnect.AdminService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AdminDbContext _context;
        private readonly JwtTokenService _jwtService;

        // Roles allowed via public self-registration (Admin accounts are seeded/created internally)
        private static readonly HashSet<string> AllowedSelfRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Farmer", "Supplier", "Officer"
        };

        public AuthController(AdminDbContext context, JwtTokenService jwtService)
        {
            _context = context;
            _jwtService = jwtService;
        }

        /// <summary>
        /// Registers a new Farmer, Supplier, or Agricultural Officer account.
        /// Farmers are auto-approved; Suppliers and Officers await Admin approval.
        /// </summary>
        [HttpPost("register")]
        [AllowAnonymous]
        public async Task<ActionResult<UserResponseDto>> Register([FromBody] RegisterRequestDto dto)
        {
            if (!AllowedSelfRoles.Contains(dto.Role))
            {
                return BadRequest(new { message = "Invalid role. Allowed roles are Farmer, Supplier, or Officer." });
            }

            var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
            if (await _context.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
            {
                return Conflict(new { message = "An account with this email address already exists." });
            }

            // Normalize role casing (e.g., "supplier" -> "Supplier")
            var normalizedRole = AllowedSelfRoles.First(r => r.Equals(dto.Role, StringComparison.OrdinalIgnoreCase));

            var region = await _context.Regions.FirstOrDefaultAsync(r => r.IsActive && r.Name.ToLower() == dto.Region.Trim().ToLower());
            if (region == null) return BadRequest(new { message = "Choose an active agricultural district." });
            var user = new User
            {
                FullName = dto.FullName.Trim(),
                Email = normalizedEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                Role = normalizedRole,
                Region = region.Name,
                PhoneNumber = dto.PhoneNumber?.Trim(),
                // Farmers can log in immediately; Suppliers & Officers require Admin verification
                IsApproved = normalizedRole.Equals("Farmer", StringComparison.OrdinalIgnoreCase),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetCurrentUser), new { }, MapToDto(user));
        }

        /// <summary>
        /// Authenticates a user with email/password and returns a signed JWT Bearer token.
        /// </summary>
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequestDto dto)
        {
            var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
            {
                return Unauthorized(new { message = "Invalid email or password." });
            }

            if (!user.IsActive)
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "This account has been suspended by an administrator." });
            }

            if (!user.IsApproved)
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Your account is pending administrator approval." });
            }

            var (token, expiresAt) = _jwtService.GenerateToken(user);

            return Ok(new AuthResponseDto
            {
                Token = token,
                ExpiresAt = expiresAt,
                User = MapToDto(user)
            });
        }

        /// <summary>
        /// Returns the profile of the currently authenticated user based on their JWT token.
        /// </summary>
        [HttpGet("me")]
        [Authorize]
        public async Task<ActionResult<UserResponseDto>> GetCurrentUser()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdClaim, out var userId))
            {
                return Unauthorized();
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return NotFound(new { message = "User account not found." });
            }

            return Ok(MapToDto(user));
        }

        private static UserResponseDto MapToDto(User u) => new()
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
        };
    }
}