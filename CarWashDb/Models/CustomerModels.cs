using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    /// <summary>
    /// Customer entity - stores customer information for loyalty tracking
    /// </summary>
    [Table("Customers")]
    public class Customer
    {
        [Key]
        public int CustomerID { get; set; }

        [Required]
        [StringLength(50)]
        [Display(Name = "First Name")]
        public string FirstName { get; set; }

        [Required]
        [StringLength(50)]
        [Display(Name = "Last Name")]
        public string LastName { get; set; }

        [Required]
        [StringLength(20)]
        [Phone]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; }

        [StringLength(100)]
        [EmailAddress]
        public string Email { get; set; }

        [Display(Name = "Total Washes")]
        public int TotalWashes { get; set; } = 0;

        [Display(Name = "Total Spent")]
        [Column(TypeName = "decimal(10,2)")]
        public decimal TotalSpent { get; set; } = 0;

        [Display(Name = "Loyalty Points")]
        public int LoyaltyPoints { get; set; } = 0;

        [Display(Name = "Registered Date")]
        public DateTime RegisteredDate { get; set; } = DateTime.Now;

        [Display(Name = "Last Visit")]
        public DateTime? LastVisitDate { get; set; }

        public bool IsDeleted { get; set; } = false;

        // Computed Properties
        [NotMapped]
        [Display(Name = "Full Name")]
        public string FullName => $"{FirstName} {LastName}";

        [NotMapped]
        [Display(Name = "Loyalty Tier")]
        public string LoyaltyTier
        {
            get
            {
                if (TotalWashes >= 50) return "VIP";
                if (TotalWashes >= 20) return "Gold";
                if (TotalWashes >= 10) return "Silver";
                if (TotalWashes >= 5) return "Bronze";
                return "New";
            }
        }

        // Navigation Properties
        public virtual ICollection<Vehicle> Vehicles { get; set; }
        public virtual ICollection<WashOrder> WashOrders { get; set; }
    }

    /// <summary>
    /// VehicleType entity - defines vehicle categories with pricing multipliers
    /// </summary>
    [Table("VehicleTypes")]
    public class VehicleType
    {
        [Key]
        public int VehicleTypeID { get; set; }

        [Required]
        [StringLength(50)]
        [Display(Name = "Vehicle Type")]
        public string TypeName { get; set; }

        [Required]
        [Column(TypeName = "decimal(3,2)")]
        [Display(Name = "Price Multiplier")]
        [Range(0.1, 5.0)]
        public decimal PriceMultiplier { get; set; } = 1.00M;

        [StringLength(200)]
        public string Description { get; set; }

        // Navigation Properties
        public virtual ICollection<Vehicle> Vehicles { get; set; }
        public virtual ICollection<ServicePricing> ServicePricings { get; set; }
        public virtual ICollection<WashOrder> WashOrders { get; set; }
    }

    /// <summary>
    /// Vehicle entity - stores vehicle information for repeat customers
    /// </summary>
    [Table("Vehicles")]
    public class Vehicle
    {
        [Key]
        public int VehicleID { get; set; }

        [Required]
        public int CustomerID { get; set; }

        [Required]
        public int VehicleTypeID { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "License Plate")]
        public string NumberPlate { get; set; }

        [StringLength(50)]
        public string Make { get; set; }

        [StringLength(50)]
        public string Model { get; set; }

        [StringLength(30)]
        public string Color { get; set; }

        [Range(1900, 2100)]
        public int? Year { get; set; }

        public bool IsDeleted { get; set; } = false;

        // Computed Properties
        [NotMapped]
        [Display(Name = "Vehicle Description")]
        public string VehicleDescription
        {
            get
            {
                var parts = new List<string>();
                if (Year.HasValue) parts.Add(Year.ToString());
                if (!string.IsNullOrEmpty(Make)) parts.Add(Make);
                if (!string.IsNullOrEmpty(Model)) parts.Add(Model);
                if (!string.IsNullOrEmpty(Color)) parts.Add($"({Color})");
                return string.Join(" ", parts);
            }
        }

        // Navigation Properties
        [ForeignKey("CustomerID")]
        public virtual Customer Customer { get; set; }

        [ForeignKey("VehicleTypeID")]
        public virtual VehicleType VehicleType { get; set; }

        public virtual ICollection<WashOrder> WashOrders { get; set; }
    }
}