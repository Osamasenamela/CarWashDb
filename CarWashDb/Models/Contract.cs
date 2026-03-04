using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    /// <summary>
    /// Corporate/Fleet wash contract
    /// </summary>
    [Table("Contracts")]
    public class Contract
    {
        [Key]
        public int ContractID { get; set; }

        [Required]
        [StringLength(50)]
        public string ContractNumber { get; set; } // e.g., CT2026001

        [Required]
        [StringLength(200)]
        public string CompanyName { get; set; }

        [Required]
        [StringLength(100)]
        public string ContactPerson { get; set; }

        [Required]
        [StringLength(20)]
        public string ContactPhone { get; set; }

        [StringLength(100)]
        public string ContactEmail { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        [Required]
        public int NumberOfVehicles { get; set; }

        [Required]
        public int WashesPerMonth { get; set; } // Total washes allowed per month

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        public decimal MonthlyAmount { get; set; }

        [Required]
        [StringLength(20)]
        public string Status { get; set; } // Active, Pending, Expired, Cancelled

        [StringLength(500)]
        public string Notes { get; set; }

        // Soft Delete
        public bool IsDeleted { get; set; } = false;

        // Tracking
        public int UsedWashesThisMonth { get; set; } = 0;
        public DateTime? LastWashDate { get; set; }
        
        // Timestamps
        public DateTime CreatedDate { get; set; } = DateTime.Now;
        public int CreatedBy { get; set; }
        
        // Navigation
        [ForeignKey("CreatedBy")]
        public virtual User Creator { get; set; }

        public virtual ICollection<ContractVehicle> RegisteredVehicles { get; set; }
    }
}
