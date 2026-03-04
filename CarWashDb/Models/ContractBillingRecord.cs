using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    [Table("ContractBillingRecords")]
    public class ContractBillingRecord
    {
        [Key]
        public int RecordID { get; set; }
        
        [Required]
        public int ContractID { get; set; }
        
        [Required]
        public int BillingYear { get; set; } // e.g., 2026
        
        [Required]
        public int BillingMonth { get; set; } // e.g., 3 for March
        
        public int WashesAllowed { get; set; }
        public int WashesUsed { get; set; }
        
        [Column(TypeName = "decimal(10,2)")]
        public decimal BilledAmount { get; set; }
        
        public DateTime ProcessedDate { get; set; } = DateTime.Now;
        
        [ForeignKey("ContractID")]
        public virtual Contract Contract { get; set; }
    }
}
