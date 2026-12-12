using System.ComponentModel.DataAnnotations;

namespace AgriConnect.AdminService.DTOs
{
    // Request payload for registering a new user account
    public class RegisterRequestDto
    {
        [Required]
        [MaxLength(120)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters long.")]
        public string Password { get; set; } = string.Empty;

        // Allowed self-registration roles: Farmer, Supplier, Officer
        [Required]
        public string Role { get; set; } = "Farmer";

        [Required]
        [MaxLength(80)]
        public string Region { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? PhoneNumber { get; set; }
    }

    // Request payload for email/password login
    public class LoginRequestDto
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    // Returned upon successful login with the signed JWT token and user profile
    public class AuthResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public UserResponseDto User { get; set; } = new();
    }

    // Safe user projection that omits PasswordHash
    public class UserResponseDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Region { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public bool IsApproved { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // Used by Admins to approve/reject or suspend/reactivate accounts
    public class UpdateUserStatusDto
    {
        public bool? IsApproved { get; set; }
        public bool? IsActive { get; set; }
    }

    // Used by Admins to create or update agricultural regions
    public class RegionDto
    {
        [Required]
        [MaxLength(80)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(80)]
        public string Province { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }

    // Aggregated summary metrics for the Admin Dashboard
    public class AdminDashboardSummaryDto
    {
        public int TotalUsers { get; set; }
        public int TotalFarmers { get; set; }
        public int TotalSuppliers { get; set; }
        public int TotalOfficers { get; set; }
        public int PendingApprovals { get; set; }
        public int ActiveRegions { get; set; }
    }
}