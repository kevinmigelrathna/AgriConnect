using System.ComponentModel.DataAnnotations;

namespace AgriConnect.AdminService.Models
{
    /// <summary>
    /// Represents a registered platform user across all AgriConnect roles
    /// (Admin, Farmer, Officer, and Supplier).
    /// </summary>
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(120)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        // Stores the BCrypt salted hash — plain-text passwords are never saved
        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        // Valid roles: "Admin", "Farmer", "Officer", "Supplier"
        [Required]
        [MaxLength(30)]
        public string Role { get; set; } = "Farmer";

        // Operating Sri Lankan district/region (used for regional alerts and filtering)
        [Required]
        [MaxLength(80)]
        public string Region { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? PhoneNumber { get; set; }

        // Farmers are auto-approved; Suppliers and Officers require Admin verification
        public bool IsApproved { get; set; } = true;

        // Allows Admins to suspend or reactivate accounts without deleting history
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}