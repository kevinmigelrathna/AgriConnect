using System.ComponentModel.DataAnnotations;

namespace AgriConnect.SupplierWeb.Models
{
    /// <summary>
    /// View model for real Supplier email/password authentication via AdminService.
    /// </summary>
    public class RealLoginViewModel
    {
        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>
    /// View model for registering a new Supplier account via AdminService.
    /// </summary>
    public class SupplierRegisterViewModel
    {
        [Required(ErrorMessage = "Business or supplier name is required.")]
        [MaxLength(120)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email address is required.")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your password.")]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Operating district/region is required.")]
        public string Region { get; set; } = "Anuradhapura";

        [MaxLength(20)]
        public string? PhoneNumber { get; set; }
    }

    // Matches AuthResponseDto returned by AdminService POST /api/auth/login
    public class AuthApiResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public AuthUserDto User { get; set; } = new();
    }

    public class AuthUserDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Region { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public bool IsApproved { get; set; }
        public bool IsActive { get; set; }
    }

    public class RegionItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Province { get; set; } = string.Empty;
    }

    // Parses { "message": "..." } error responses returned by AdminService
    public class ApiErrorResponseDto
    {
        public string? Message { get; set; }
    }
}