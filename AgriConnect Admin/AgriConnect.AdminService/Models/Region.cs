using System.ComponentModel.DataAnnotations;

namespace AgriConnect.AdminService.Models
{
    /// <summary>
    /// Represents an agricultural operating district/region managed by Administrators.
    /// </summary>
    public class Region
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(80)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(80)]
        public string Province { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }
}