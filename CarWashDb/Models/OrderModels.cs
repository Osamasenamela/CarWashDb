using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    /// <summary>
    /// WashOrder entity - core table tracking every wash order
    /// </summary>
    [Table("WashOrders")]
    public class WashOrder
    {
        [Key]
        public int OrderID { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Order Number")]
        public string OrderNumber { get; set; }

        public int? VehicleID { get; set; }

        public int? CustomerID { get; set; }

        [Required]
        public int VehicleTypeID { get; set; }

        [Required]
        public int ServiceID { get; set; }

        [Display(Name = "Order Date")]
        public DateTime OrderDate { get; set; } = DateTime.Now;

        [Required]
        [StringLength(20)]
        [Display(Name = "Status")]
        public string OrderStatus { get; set; } = "Waiting";

        [Display(Name = "Assigned Washer")]
        public int? AssignedWasherID { get; set; }

        [Display(Name = "Start Time")]
        public DateTime? StartTime { get; set; }

        [Display(Name = "End Time")]
        public DateTime? EndTime { get; set; }

        [Display(Name = "Service Time (minutes)")]
        public int? ServiceTimeMinutes { get; set; }

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Total Amount")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Discount")]
        public decimal Discount { get; set; } = 0;

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Final Amount")]
        public decimal FinalAmount { get; set; }

        [Required]
        public int CreatedBy { get; set; }

        [StringLength(500)]
        public string Notes { get; set; }

        public bool IsDeleted { get; set; } = false;

        // Computed Properties
        [NotMapped]
        public string StatusBadgeClass
        {
            get
            {
                return OrderStatus switch
                {
                    "Waiting" => "badge bg-warning",
                    "InProgress" => "badge bg-info",
                    "Completed" => "badge bg-success",
                    "Paid" => "badge bg-primary",
                    "Cancelled" => "badge bg-danger",
                    _ => "badge bg-secondary"
                };
            }
        }

        // Navigation Properties
        [ForeignKey("VehicleID")]
        public virtual Vehicle Vehicle { get; set; }

        [ForeignKey("CustomerID")]
        public virtual Customer Customer { get; set; }

        [ForeignKey("VehicleTypeID")]
        public virtual VehicleType VehicleType { get; set; }

        [ForeignKey("ServiceID")]
        public virtual Service Service { get; set; }

        [ForeignKey("AssignedWasherID")]
        public virtual User AssignedWasher { get; set; }

        [ForeignKey("CreatedBy")]
        public virtual User Creator { get; set; }

        public virtual Payment Payment { get; set; }
    }

    /// <summary>
    /// Payment entity - CRITICAL for cash control
    /// </summary>
    [Table("Payments")]
    public class Payment
    {
        [Key]
        public int PaymentID { get; set; }

        [Required]
        public int OrderID { get; set; }

        [Required]
        public int ShiftID { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Payment Method")]
        public string PaymentMethod { get; set; }

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Amount (ZAR)")]
        public decimal Amount { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Cash Received")]
        public decimal? CashReceived { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Change Given")]
        public decimal? ChangeGiven { get; set; }

        [StringLength(100)]
        [Display(Name = "Transaction Reference")]
        public string TransactionReference { get; set; }

        [Display(Name = "Payment Date")]
        public DateTime PaymentDate { get; set; } = DateTime.Now;

        [Required]
        public int ProcessedBy { get; set; }

        [Display(Name = "Voided")]
        public bool IsVoided { get; set; } = false;

        [StringLength(500)]
        [Display(Name = "Void Reason")]
        public string VoidReason { get; set; }

        [Display(Name = "Voided By")]
        public int? VoidedBy { get; set; }

        [Display(Name = "Voided Date")]
        public DateTime? VoidedDate { get; set; }

        // Computed Properties
        [NotMapped]
        public string PaymentMethodBadge
        {
            get
            {
                return PaymentMethod switch
                {
                    "Cash" => "badge bg-success",
                    "Card" => "badge bg-info",
                    "EFT" => "badge bg-primary",
                    "QRCode" => "badge bg-warning",
                    _ => "badge bg-secondary"
                };
            }
        }

        // Navigation Properties
        [ForeignKey("OrderID")]
        public virtual WashOrder WashOrder { get; set; }

        [ForeignKey("ShiftID")]
        public virtual Shift Shift { get; set; }

        [ForeignKey("ProcessedBy")]
        public virtual User Processor { get; set; }

        [ForeignKey("VoidedBy")]
        public virtual User Voider { get; set; }
    }

    /// <summary>
    /// Shift entity - CRITICAL for cash accountability
    /// </summary>
    [Table("Shifts")]
    public class Shift
    {
        [Key]
        public int ShiftID { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Shift Number")]
        public string ShiftNumber { get; set; }

        [Required]
        public int CashierID { get; set; }

        [Required]
        [Display(Name = "Shift Date")]
        [DataType(DataType.Date)]
        public DateTime ShiftDate { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Shift Type")]
        public string ShiftType { get; set; }

        [Display(Name = "Opening Time")]
        public DateTime OpeningTime { get; set; } = DateTime.Now;

        [Display(Name = "Closing Time")]
        public DateTime? ClosingTime { get; set; }

        [Required]
        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Opening Float (ZAR)")]
        public decimal OpeningFloat { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Expected Cash (ZAR)")]
        public decimal? ExpectedCash { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Actual Cash (ZAR)")]
        public decimal? ActualCash { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Variance (ZAR)")]
        public decimal? Variance { get; set; }

        [Display(Name = "Total Orders")]
        public int TotalOrders { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Total Revenue (ZAR)")]
        public decimal TotalRevenue { get; set; } = 0;

        [Display(Name = "Reconciled")]
        public bool IsReconciled { get; set; } = false;

        [Display(Name = "Reconciled By")]
        public int? ReconciledBy { get; set; }

        [Display(Name = "Reconciled Date")]
        public DateTime? ReconciledDate { get; set; }

        // Computed Properties
        [NotMapped]
        [Display(Name = "Is Open")]
        public bool IsOpen => ClosingTime == null;

        [NotMapped]
        public string VarianceStatus
        {
            get
            {
                if (!Variance.HasValue) return "NOT_CLOSED";
                if (Math.Abs(Variance.Value) > 50) return "ALERT";
                if (Math.Abs(Variance.Value) > 20) return "WARNING";
                return "OK";
            }
        }

        [NotMapped]
        public string VarianceBadgeClass
        {
            get
            {
                return VarianceStatus switch
                {
                    "ALERT" => "badge bg-danger",
                    "WARNING" => "badge bg-warning",
                    "OK" => "badge bg-success",
                    _ => "badge bg-secondary"
                };
            }
        }

        // Navigation Properties
        [ForeignKey("CashierID")]
        public virtual User Cashier { get; set; }

        [ForeignKey("ReconciledBy")]
        public virtual User Reconciler { get; set; }

        public virtual ICollection<Payment> Payments { get; set; }
        public virtual ICollection<ShiftCashReconciliation> CashReconciliations { get; set; }
    }

    /// <summary>
    /// ShiftCashReconciliation entity - detailed cash breakdown
    /// </summary>
    [Table("ShiftCashReconciliation")]
    public class ShiftCashReconciliation
    {
        [Key]
        public int ReconciliationID { get; set; }

        [Required]
        public int ShiftID { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Type")]
        public string ReconciliationType { get; set; }

        [Display(Name = "R200 Notes")]
        public int R200_Count { get; set; } = 0;

        [Display(Name = "R100 Notes")]
        public int R100_Count { get; set; } = 0;

        [Display(Name = "R50 Notes")]
        public int R50_Count { get; set; } = 0;

        [Display(Name = "R20 Notes")]
        public int R20_Count { get; set; } = 0;

        [Display(Name = "R10 Notes")]
        public int R10_Count { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "R5 Coins")]
        public decimal R5_Coins { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "R2 Coins")]
        public decimal R2_Coins { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "R1 Coins")]
        public decimal R1_Coins { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Cents Total")]
        public decimal Cents_Total { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        [Display(Name = "Total Cash")]
        public decimal TotalCash { get; set; }

        [Required]
        public int CountedBy { get; set; }

        public int? VerifiedBy { get; set; }

        [Display(Name = "Count Date")]
        public DateTime CountDate { get; set; } = DateTime.Now;

        // Computed Properties
        [NotMapped]
        public decimal CalculatedTotal =>
            (R200_Count * 200) +
            (R100_Count * 100) +
            (R50_Count * 50) +
            (R20_Count * 20) +
            (R10_Count * 10) +
            R5_Coins + R2_Coins + R1_Coins + Cents_Total;

        // Navigation Properties
        [ForeignKey("ShiftID")]
        public virtual Shift Shift { get; set; }

        [ForeignKey("CountedBy")]
        public virtual User Counter { get; set; }

        [ForeignKey("VerifiedBy")]
        public virtual User Verifier { get; set; }
    }
}