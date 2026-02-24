using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using CarWashManagement.Data;
using CarWashManagement.Models;
using CarWashManagement.ViewModels;

namespace CarWashManagement.Services
{
    /// <summary>
    /// Service for payment processing (CRITICAL for cash control)
    /// </summary>
    public interface IPaymentService
    {
        Task<(bool Success, string Message, int PaymentID)> ProcessPaymentAsync(ProcessPaymentViewModel model, int processedBy);
        Task<(bool Success, string Message)> VoidPaymentAsync(VoidPaymentViewModel model, int voidedBy);
        Task<Payment> GetPaymentByIdAsync(int paymentID);
    }

    public class PaymentService : IPaymentService
    {
        private readonly CarWashDbContext _context;
        private readonly IAuditService _auditService;

        public PaymentService(CarWashDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        /// <summary>
        /// Processes payment for an order and updates customer totals
        /// </summary>
        public async Task<(bool Success, string Message, int PaymentID)> ProcessPaymentAsync(ProcessPaymentViewModel model, int processedBy)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var order = await _context.WashOrders
                    .Include(o => o.Customer)
                    .FirstOrDefaultAsync(o => o.OrderID == model.OrderID);

                if (order == null)
                {
                    return (false, "Order not found", 0);
                }

                // Validate cash payment
                decimal? changeGiven = null;
                if (model.PaymentMethod == "Cash")
                {
                    if (!model.CashReceived.HasValue || model.CashReceived.Value < model.AmountDue)
                    {
                        return (false, "Cash received must be equal to or greater than amount due", 0);
                    }
                    changeGiven = model.CashReceived.Value - model.AmountDue;
                }

                // Create payment
                var payment = new Payment
                {
                    OrderID = model.OrderID,
                    ShiftID = model.ShiftID,
                    PaymentMethod = model.PaymentMethod,
                    Amount = model.AmountDue,
                    CashReceived = model.CashReceived,
                    ChangeGiven = changeGiven,
                    TransactionReference = model.TransactionReference,
                    PaymentDate = DateTime.Now,
                    ProcessedBy = processedBy,
                    IsVoided = false
                };

                _context.Payments.Add(payment);
                await _context.SaveChangesAsync();

                // Update order status to Paid
                order.OrderStatus = "Paid";
                await _context.SaveChangesAsync();

                // Update customer totals if customer exists
                if (order.CustomerID.HasValue)
                {
                    var loyaltyPointsSetting = await _context.SystemSettings
                        .FirstOrDefaultAsync(s => s.SettingKey == "LoyaltyPointsPerWash");

                    var loyaltyPoints = loyaltyPointsSetting != null ? loyaltyPointsSetting.GetIntValue() : 10;

                    var customer = order.Customer;
                    customer.TotalWashes += 1;
                    customer.TotalSpent += model.AmountDue;
                    customer.LoyaltyPoints += loyaltyPoints;
                    customer.LastVisitDate = DateTime.Now;

                    await _context.SaveChangesAsync();
                }

                // Log action
                await _auditService.LogAsync("INSERT", "Payments", payment.PaymentID.ToString(),
                    null, $"{{\"OrderID\":{model.OrderID},\"Amount\":{model.AmountDue},\"Method\":\"{model.PaymentMethod}\"}}", processedBy);

                await transaction.CommitAsync();

                return (true, "Payment processed successfully", payment.PaymentID);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, $"Error processing payment: {ex.Message}", 0);
            }
        }

        /// <summary>
        /// Voids a payment (requires manager approval) and reverses customer totals
        /// </summary>
        public async Task<(bool Success, string Message)> VoidPaymentAsync(VoidPaymentViewModel model, int voidedBy)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var payment = await _context.Payments
                    .Include(p => p.WashOrder)
                    .ThenInclude(wo => wo.Customer)
                    .FirstOrDefaultAsync(p => p.PaymentID == model.PaymentID);

                if (payment == null)
                {
                    return (false, "Payment not found");
                }

                if (payment.IsVoided)
                {
                    return (false, "Payment is already voided");
                }

                // Check if user has manager role
                var hasManagerRole = await _context.UserRoles
                    .Include(ur => ur.Role)
                    .AnyAsync(ur => ur.UserID == voidedBy &&
                                   (ur.Role.RoleName == "Manager" || ur.Role.RoleName == "Owner"));

                if (!hasManagerRole)
                {
                    return (false, "Only managers can void payments");
                }

                // Update payment
                payment.IsVoided = true;
                payment.VoidReason = model.VoidReason;
                payment.VoidedBy = voidedBy;
                payment.VoidedDate = DateTime.Now;

                // Update order status back to Completed
                payment.WashOrder.OrderStatus = "Completed";

                // Reverse customer totals if exists
                if (payment.WashOrder.CustomerID.HasValue && payment.WashOrder.Customer != null)
                {
                    var loyaltyPointsSetting = await _context.SystemSettings
                        .FirstOrDefaultAsync(s => s.SettingKey == "LoyaltyPointsPerWash");

                    var loyaltyPoints = loyaltyPointsSetting != null ? loyaltyPointsSetting.GetIntValue() : 10;

                    var customer = payment.WashOrder.Customer;
                    customer.TotalWashes = Math.Max(0, customer.TotalWashes - 1);
                    customer.TotalSpent = Math.Max(0, customer.TotalSpent - payment.Amount);
                    customer.LoyaltyPoints = Math.Max(0, customer.LoyaltyPoints - loyaltyPoints);
                }

                await _context.SaveChangesAsync();

                // Log action
                await _auditService.LogAsync("VOID", "Payments", model.PaymentID.ToString(),
                    "{\"IsVoided\":false}",
                    $"{{\"IsVoided\":true,\"VoidReason\":\"{model.VoidReason}\"}}",
                    voidedBy);

                await transaction.CommitAsync();

                return (true, "Payment voided successfully");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, $"Error voiding payment: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets payment by ID with all related data
        /// </summary>
        public async Task<Payment> GetPaymentByIdAsync(int paymentID)
        {
            return await _context.Payments
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Customer)
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Service)
                .Include(p => p.Processor)
                .Include(p => p.Voider)
                .FirstOrDefaultAsync(p => p.PaymentID == paymentID);
        }
    }

    /// <summary>
    /// Service for audit logging
    /// </summary>
    public interface IAuditService
    {
        Task LogAsync(string action, string tableName, string recordID, string oldValues, string newValues, int userID, string ipAddress = null);
    }

    public class AuditService : IAuditService
    {
        private readonly CarWashDbContext _context;

        public AuditService(CarWashDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Logs an action to the audit trail
        /// </summary>
        public async Task LogAsync(string action, string tableName, string recordID,
                                   string oldValues, string newValues, int userID, string ipAddress = null)
        {
            try
            {
                var log = new AuditLog
                {
                    Action = action,
                    TableName = tableName,
                    RecordID = recordID,
                    OldValues = oldValues,
                    NewValues = newValues,
                    UserID = userID,
                    Timestamp = DateTime.Now,
                    IPAddress = ipAddress
                };

                _context.AuditLogs.Add(log);
                await _context.SaveChangesAsync();
            }
            catch
            {
                // Audit logging should not break the main operation
                // Log error to separate error log in production
            }
        }
    }

    /// <summary>
    /// Service for reporting and analytics
    /// </summary>
    public interface IReportService
    {
        Task<DashboardViewModel> GetDashboardDataAsync(DateTime date);
        Task<DailyRevenueReportViewModel> GetDailyRevenueReportAsync(DateTime date);
    }

    public class ReportService : IReportService
    {
        private readonly CarWashDbContext _context;

        public ReportService(CarWashDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Gets dashboard data for the specified date
        /// </summary>
        public async Task<DashboardViewModel> GetDashboardDataAsync(DateTime date)
        {
            var startOfDay = date.Date;
            var endOfDay = startOfDay.AddDays(1);

            var model = new DashboardViewModel
            {
                TodayOrders = await _context.WashOrders
                    .CountAsync(o => o.OrderDate >= startOfDay && o.OrderDate < endOfDay),

                TodayRevenue = await _context.Payments
                    .Where(p => p.PaymentDate >= startOfDay && p.PaymentDate < endOfDay && !p.IsVoided)
                    .SumAsync(p => (decimal?)p.Amount) ?? 0,

                TodayCarsWaiting = await _context.WashOrders
                    .CountAsync(o => o.OrderStatus == "Waiting" && o.OrderDate >= startOfDay && o.OrderDate < endOfDay),

                TodayCarsWashing = await _context.WashOrders
                    .CountAsync(o => o.OrderStatus == "InProgress" && o.OrderDate >= startOfDay && o.OrderDate < endOfDay),

                WaitingOrders = await _context.WashOrders
                    .Include(o => o.Customer)
                    .Include(o => o.Vehicle)
                    .Include(o => o.Service)
                    .Where(o => o.OrderStatus == "Waiting" && o.OrderDate >= startOfDay && o.OrderDate < endOfDay)
                    .OrderBy(o => o.OrderDate)
                    .Take(10)
                    .ToListAsync(),

                InProgressOrders = await _context.WashOrders
                    .Include(o => o.Customer)
                    .Include(o => o.AssignedWasher)
                    .Include(o => o.Service)
                    .Where(o => o.OrderStatus == "InProgress" && o.OrderDate >= startOfDay && o.OrderDate < endOfDay)
                    .ToListAsync(),

                RecentPayments = await _context.Payments
                    .Include(p => p.WashOrder)
                    .ThenInclude(wo => wo.Customer)
                    .Where(p => p.PaymentDate >= startOfDay && p.PaymentDate < endOfDay && !p.IsVoided)
                    .OrderByDescending(p => p.PaymentDate)
                    .Take(10)
                    .ToListAsync(),

                Alerts = new System.Collections.Generic.List<string>()
            };

            // Check for unclosed shifts
            var openShifts = await _context.Shifts
                .Where(s => s.ClosingTime == null && s.ShiftDate < date.Date)
                .CountAsync();

            if (openShifts > 0)
            {
                model.Alerts.Add($"{openShifts} shift(s) from previous days still open");
            }

            return model;
        }

        /// <summary>
        /// Gets detailed daily revenue report
        /// </summary>
        public async Task<DailyRevenueReportViewModel> GetDailyRevenueReportAsync(DateTime date)
        {
            var startOfDay = date.Date;
            var endOfDay = startOfDay.AddDays(1);

            var payments = await _context.Payments
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Service)
                .Where(p => p.PaymentDate >= startOfDay && p.PaymentDate < endOfDay && !p.IsVoided)
                .ToListAsync();

            return new DailyRevenueReportViewModel
            {
                ReportDate = date,
                TotalOrders = payments.Count,
                TotalRevenue = payments.Sum(p => p.Amount),
                CashRevenue = payments.Where(p => p.PaymentMethod == "Cash").Sum(p => p.Amount),
                CardRevenue = payments.Where(p => p.PaymentMethod == "Card").Sum(p => p.Amount),
                EFTRevenue = payments.Where(p => p.PaymentMethod == "EFT").Sum(p => p.Amount),
                QRCodeRevenue = payments.Where(p => p.PaymentMethod == "QRCode").Sum(p => p.Amount),
                AverageOrderValue = payments.Any() ? payments.Average(p => p.Amount) : 0,
                UniqueCustomers = payments.Select(p => p.WashOrder.CustomerID).Distinct().Count(),
                AllPayments = payments
            };
        }
    }
}