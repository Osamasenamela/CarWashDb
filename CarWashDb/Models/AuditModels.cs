using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    /// <summary>
    /// AuditLog entity - complete audit trail for security and compliance
    /// </summary>
    [Table("AuditLogs")]
    public class AuditLog
    {
        [Key]
        public long LogID { get; set; }

        [Required]
        [StringLength(50)]
        public string Action { get; set; }

        [Required]
        [StringLength(100)]
        [Display(Name = "Table Name")]
        public string TableName { get; set; }

        [StringLength(50)]
        [Display(Name = "Record ID")]
        public string RecordID { get; set; }

        [Display(Name = "Old Values")]
        public string OldValues { get; set; }

        [Display(Name = "New Values")]
        public string NewValues { get; set; }

        [Required]
        public int UserID { get; set; }

        public DateTime Timestamp { get; set; } = DateTime.Now;

        [StringLength(50)]
        [Display(Name = "IP Address")]
        public string IPAddress { get; set; }

        [StringLength(100)]
        [Display(Name = "Session ID")]
        public string SessionID { get; set; }

        // Computed Properties
        [NotMapped]
        public string ActionBadgeClass
        {
            get
            {
                return Action switch
                {
                    "INSERT" => "badge bg-success",
                    "UPDATE" => "badge bg-info",
                    "DELETE" => "badge bg-danger",
                    "VOID" => "badge bg-warning",
                    "LOGIN" => "badge bg-primary",
                    "LOGOUT" => "badge bg-secondary",
                    _ => "badge bg-light"
                };
            }
        }

        // Navigation Properties
        [ForeignKey("UserID")]
        public virtual User User { get; set; }
    }

    /// <summary>
    /// SystemSetting entity - configurable business parameters
    /// </summary>
    [Table("SystemSettings")]
    public class SystemSetting
    {
        [Key]
        public int SettingID { get; set; }

        [Required]
        [StringLength(100)]
        [Display(Name = "Setting Key")]
        public string SettingKey { get; set; }

        [Required]
        [StringLength(500)]
        [Display(Name = "Setting Value")]
        public string SettingValue { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Data Type")]
        public string DataType { get; set; }

        [StringLength(500)]
        public string Description { get; set; }

        [Display(Name = "Last Modified By")]
        public int? LastModifiedBy { get; set; }

        [Display(Name = "Last Modified Date")]
        public DateTime? LastModifiedDate { get; set; }

        // Helper Methods
        public int GetIntValue() => int.Parse(SettingValue);
        public decimal GetDecimalValue() => decimal.Parse(SettingValue, System.Globalization.CultureInfo.InvariantCulture);
        public bool GetBoolValue() => bool.Parse(SettingValue);

        // Navigation Properties
        [ForeignKey("LastModifiedBy")]
        public virtual User LastModifier { get; set; }
    }
}