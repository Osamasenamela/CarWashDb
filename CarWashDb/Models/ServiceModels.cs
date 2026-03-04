using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    /// <summary>
    /// Service entity - defines available wash services
    /// </summary>
    [Table("Services")]
    public class Service
    {
        [Key]
        public int ServiceID { get; set; }

        [Required]
        [StringLength(100)]
        [Display(Name = "Service Name")]
        public string ServiceName { get; set; }

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Base Price (ZAR)")]
        [Range(0, 10000)]
        public decimal BasePrice { get; set; }

        [Required]
        [Display(Name = "Estimated Duration (minutes)")]
        [Range(1, 480)]
        public int EstimatedMinutes { get; set; }

        [StringLength(500)]
        public string Description { get; set; }

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Commission Amount (ZAR)")]
        public decimal CommissionAmount { get; set; } = 0;

        public bool IsDeleted { get; set; } = false;

        // Computed Properties
        [NotMapped]
        [Display(Name = "Duration Display")]
        public string DurationDisplay => $"{EstimatedMinutes} min";

        // Navigation Properties
        public virtual ICollection<ServicePricing> ServicePricings { get; set; }
        public virtual ICollection<WashOrder> WashOrders { get; set; }
    }

    /// <summary>
    /// ServicePricing entity - stores prices for service-vehicle type combinations
    /// </summary>
    [Table("ServicePricing")]
    public class ServicePricing
    {
        [Key]
        public int ServicePricingID { get; set; }

        [Required]
        public int ServiceID { get; set; }

        [Required]
        public int VehicleTypeID { get; set; }

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Price (ZAR)")]
        [Range(0, 10000)]
        public decimal Price { get; set; }

        // Navigation Properties
        [ForeignKey("ServiceID")]
        public virtual Service Service { get; set; }

        [ForeignKey("VehicleTypeID")]
        public virtual VehicleType VehicleType { get; set; }
    }
}