using System.ComponentModel.DataAnnotations;

namespace AgriConnect.AdminService.Models
{
    /// <summary>
    /// Records administrative actions (e.g., approving suppliers, suspending users,
    /// adding regions) for system accountability and traceability.
    /// </summary>
    public class AuditLog
    {
        [Key]
        public int Id { get; set; }

        public int PerformedByUserId { get; set; }

        [Required]
        [MaxLength(120)]
        public string PerformedByEmail { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Action { get; set; } = string.Empty;

        [Required]
        [MaxLength(60)]
        public string TargetEntity { get; set; } = string.Empty;

        public int? TargetId { get; set; }

        [MaxLength(500)]
        public string Details { get; set; } = string.Empty;

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}