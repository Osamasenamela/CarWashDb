using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    /// <summary>
    /// User entity - represents system users (Owner, Manager, Cashier, Washer)
    /// </summary>
    [Table("Users")]
    public class User
    {
        [Key]
        public int UserID { get; set; }

        [Required]
        [StringLength(50)]
        public string Username { get; set; }

        [Required]
        [StringLength(256)]
        public string PasswordHash { get; set; }

        [Required]
        [StringLength(100)]
        public string FullName { get; set; }

        [StringLength(100)]
        [EmailAddress]
        public string Email { get; set; }

        [StringLength(20)]
        [Phone]
        public string PhoneNumber { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedDate { get; set; } = DateTime.Now;

        public DateTime? LastLoginDate { get; set; }

        public int? CreatedBy { get; set; }

        // Navigation Properties
        [ForeignKey("CreatedBy")]
        public virtual User Creator { get; set; }

        public virtual ICollection<UserRole> UserRoles { get; set; }
        public virtual ICollection<WashOrder> CreatedOrders { get; set; }
        public virtual ICollection<WashOrder> AssignedOrders { get; set; }
        public virtual ICollection<Payment> ProcessedPayments { get; set; }
        public virtual ICollection<Shift> CashierShifts { get; set; }
        public virtual ICollection<AuditLog> AuditLogs { get; set; }
    }

    /// <summary>
    /// Role entity - defines user roles for access control
    /// </summary>
    [Table("Roles")]
    public class Role
    {
        [Key]
        public int RoleID { get; set; }

        [Required]
        [StringLength(50)]
        public string RoleName { get; set; }

        [StringLength(200)]
        public string Description { get; set; }

        // Navigation Properties
        public virtual ICollection<UserRole> UserRoles { get; set; }
    }

    /// <summary>
    /// UserRole entity - junction table for many-to-many User-Role relationship
    /// </summary>
    [Table("UserRoles")]
    public class UserRole
    {
        [Key]
        public int UserRoleID { get; set; }

        [Required]
        public int UserID { get; set; }

        [Required]
        public int RoleID { get; set; }

        public DateTime AssignedDate { get; set; } = DateTime.Now;

        // Navigation Properties
        [ForeignKey("UserID")]
        public virtual User User { get; set; }

        [ForeignKey("RoleID")]
        public virtual Role Role { get; set; }
    }
}