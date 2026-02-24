using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using CarWashManagement.Models;

namespace CarWashManagement.ViewModels
{
    /// <summary>
    /// ViewModel for opening a new shift
    /// </summary>
    public class OpenShiftViewModel
    {
        [Required]
        [Display(Name = "Cashier")]
        public int CashierID { get; set; }

        [Required]
        [Display(Name = "Shift Type")]
        public string ShiftType { get; set; }

        [Required]
        [Display(Name = "Opening Float (ZAR)")]
        [Range(0, 10000)]
        public decimal OpeningFloat { get; set; } = 200;

        // Cash denomination breakdown
        [Display(Name = "R200 Notes")]
        public int R200_Count { get; set; }

        [Display(Name = "R100 Notes")]
        public int R100_Count { get; set; }

        [Display(Name = "R50 Notes")]
        public int R50_Count { get; set; }

        [Display(Name = "R20 Notes")]
        public int R20_Count { get; set; }

        [Display(Name = "R10 Notes")]
        public int R10_Count { get; set; }

        [Display(Name = "R5 Coins")]
        public decimal R5_Coins { get; set; }

        [Display(Name = "R2 Coins")]
        public decimal R2_Coins { get; set; }

        [Display(Name = "R1 Coins")]
        public decimal R1_Coins { get; set; }

        [Display(Name = "Cents")]
        public decimal Cents_Total { get; set; }

        public List<string> ShiftTypes => new() { "Morning", "Afternoon", "Evening", "Night" };
    }

    /// <summary>
    /// ViewModel for closing a shift
    /// </summary>
    public class CloseShiftViewModel
    {
        public int ShiftID { get; set; }

        [Display(Name = "Shift Number")]
        public string ShiftNumber { get; set; }

        [Display(Name = "Cashier")]
        public string CashierName { get; set; }

        [Display(Name = "Opening Float")]
        public decimal OpeningFloat { get; set; }

        [Display(Name = "Total Orders")]
        public int TotalOrders { get; set; }

        [Display(Name = "Total Revenue")]
        public decimal TotalRevenue { get; set; }

        [Display(Name = "Expected Cash")]
        public decimal ExpectedCash { get; set; }

        // Cash denomination breakdown for closing
        [Required]
        [Display(Name = "R200 Notes")]
        public int R200_Count { get; set; }

        [Required]
        [Display(Name = "R100 Notes")]
        public int R100_Count { get; set; }

        [Required]
        [Display(Name = "R50 Notes")]
        public int R50_Count { get; set; }

        [Required]
        [Display(Name = "R20 Notes")]
        public int R20_Count { get; set; }

        [Required]
        [Display(Name = "R10 Notes")]
        public int R10_Count { get; set; }

        [Required]
        [Display(Name = "R5 Coins")]
        public decimal R5_Coins { get; set; }

        [Required]
        [Display(Name = "R2 Coins")]
        public decimal R2_Coins { get; set; }

        [Required]
        [Display(Name = "R1 Coins")]
        public decimal R1_Coins { get; set; }

        [Required]
        [Display(Name = "Cents")]
        public decimal Cents_Total { get; set; }

        [Display(Name = "Actual Cash Counted")]
        public decimal ActualCash { get; set; }

        [Display(Name = "Variance")]
        public decimal Variance { get; set; }
    }

    /// <summary>
    /// ViewModel for creating a new wash order
    /// </summary>
    public class CreateOrderViewModel
    {
        [Display(Name = "Customer Phone Number")]
        [Phone]
        public string CustomerPhoneNumber { get; set; }

        [Display(Name = "Vehicle License Plate")]
        public string VehicleNumberPlate { get; set; }

        [Display(Name = "Is Walk-in Customer?")]
        public bool IsWalkIn { get; set; } = false;

        [Required]
        [Display(Name = "Vehicle Type")]
        public int VehicleTypeID { get; set; }

        [Required]
        [Display(Name = "Service")]
        public int ServiceID { get; set; }

        [Display(Name = "Discount (ZAR)")]
        [Range(0, 1000)]
        public decimal Discount { get; set; } = 0;

        [Display(Name = "Notes")]
        [StringLength(500)]
        public string Notes { get; set; }

        // Customer information for new registration
        [Display(Name = "First Name")]
        public string FirstName { get; set; }

        [Display(Name = "Last Name")]
        public string LastName { get; set; }

        [Display(Name = "Email")]
        [EmailAddress]
        public string Email { get; set; }

        // Vehicle information for new registration
        [Display(Name = "Make")]
        public string VehicleMake { get; set; }

        [Display(Name = "Model")]
        public string VehicleModel { get; set; }

        [Display(Name = "Color")]
        public string VehicleColor { get; set; }

        [Display(Name = "Year")]
        [Range(1900, 2100)]
        public int? VehicleYear { get; set; }

        // Calculated fields
        public decimal TotalAmount { get; set; }
        public decimal FinalAmount { get; set; }
    }

    /// <summary>
    /// ViewModel for processing payment
    /// </summary>
    public class ProcessPaymentViewModel
    {
        [Required]
        public int OrderID { get; set; }

        [Display(Name = "Order Number")]
        public string OrderNumber { get; set; }

        [Display(Name = "Customer")]
        public string CustomerName { get; set; }

        [Display(Name = "Vehicle")]
        public string VehicleDescription { get; set; }

        [Display(Name = "Service")]
        public string ServiceName { get; set; }

        [Display(Name = "Amount Due")]
        public decimal AmountDue { get; set; }

        [Required]
        [Display(Name = "Payment Method")]
        public string PaymentMethod { get; set; }

        [Display(Name = "Cash Received (ZAR)")]
        public decimal? CashReceived { get; set; }

        [Display(Name = "Change Given")]
        public decimal? ChangeGiven { get; set; }

        [Display(Name = "Transaction Reference")]
        [StringLength(100)]
        public string TransactionReference { get; set; }

        [Required]
        public int ShiftID { get; set; }

        public List<string> PaymentMethods => new() { "Cash", "Card", "EFT", "QRCode" };
    }

    /// <summary>
    /// ViewModel for dashboard statistics
    /// </summary>
    public class DashboardViewModel
    {
        // Today's Stats
        public int TodayOrders { get; set; }
        public decimal TodayRevenue { get; set; }
        public int TodayCarsWashing { get; set; }
        public int TodayCarsWaiting { get; set; }

        // Current Shift
        public Shift CurrentShift { get; set; }
        public decimal CurrentShiftRevenue { get; set; }
        public int CurrentShiftOrders { get; set; }

        // Queue Status
        public List<WashOrder> WaitingOrders { get; set; }
        public List<WashOrder> InProgressOrders { get; set; }
        public List<WashOrder> CompletedOrders { get; set; }

        // Staff Performance Today
        public List<StaffPerformanceViewModel> StaffPerformance { get; set; }

        // Top Services Today
        public List<ServicePerformanceViewModel> TopServices { get; set; }

        // Recent Transactions
        public List<Payment> RecentPayments { get; set; }

        // Alerts
        public List<string> Alerts { get; set; }

        public DateTime Date { get; set; } = DateTime.Today;
        public int TotalOrders { get; set; }
        public int WaitingCount { get; set; }
        public int InProgressCount { get; set; }
        public int CompletedCount { get; set; }
       
        public List<WashOrder> QueueOrders { get; set; } = new List<WashOrder>();
        public List<WashOrder> RecentOrders { get; set; } = new List<WashOrder>();
        public int UnpaidCount { get; set; }

    }

    /// <summary>
    /// ViewModel for staff performance metrics
    /// </summary>
    public class StaffPerformanceViewModel
    {
        public string WasherName { get; set; }
        public int CarsWashed { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal TotalCommission { get; set; }
        public int AvgTimeMinutes { get; set; }
    }

    /// <summary>
    /// ViewModel for service performance metrics
    /// </summary>
    public class ServicePerformanceViewModel
    {
        public string ServiceName { get; set; }
        public int TimesOrdered { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal AvgPrice { get; set; }
    }

    /// <summary>
    /// ViewModel for daily revenue report
    /// </summary>
    public class DailyRevenueReportViewModel
    {
        public DateTime ReportDate { get; set; }
        public int TotalOrders { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal CashRevenue { get; set; }
        public decimal CardRevenue { get; set; }
        public decimal EFTRevenue { get; set; }
        public decimal QRCodeRevenue { get; set; }
        public decimal AverageOrderValue { get; set; }
        public int UniqueCustomers { get; set; }

        public List<ServicePerformanceViewModel> ServiceBreakdown { get; set; }
        public List<VehicleTypeRevenueViewModel> VehicleTypeBreakdown { get; set; }
        public List<Payment> AllPayments { get; set; }
    }

    /// <summary>
    /// ViewModel for vehicle type revenue distribution
    /// </summary>
    public class VehicleTypeRevenueViewModel
    {
        public string VehicleType { get; set; }
        public int TotalOrders { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal Percentage { get; set; }
    }

    /// <summary>
    /// ViewModel for customer loyalty report
    /// </summary>
    public class CustomerLoyaltyViewModel
    {
        public List<Customer> VIPCustomers { get; set; }
        public List<Customer> AtRiskCustomers { get; set; }
        public List<Customer> NewCustomers { get; set; }
        public int TotalCustomers { get; set; }
        public int ActiveCustomers { get; set; }
        public int InactiveCustomers { get; set; }
    }

    /// <summary>
    /// ViewModel for void payment
    /// </summary>
    public class VoidPaymentViewModel
    {
        [Required]
        public int PaymentID { get; set; }

        public int OrderID { get; set; }

        [Display(Name = "Order Number")]
        public string OrderNumber { get; set; }

        [Display(Name = "Payment Date")]
        public DateTime PaymentDate { get; set; }

        [Display(Name = "Amount")]
        public decimal Amount { get; set; }

        [Display(Name = "Payment Method")]
        public string PaymentMethod { get; set; }

        [Display(Name = "Customer")]
        public string CustomerName { get; set; }

        [Required]
        [Display(Name = "Void Reason")]
        [StringLength(500)]
        public string VoidReason { get; set; }

        [Display(Name = "Manager Password")]
        [Required]
        [DataType(DataType.Password)]
        public string ManagerPassword { get; set; }
    }
}