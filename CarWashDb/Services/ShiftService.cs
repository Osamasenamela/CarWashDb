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
    /// Service for shift management and cash control operations (CRITICAL)
    /// </summary>
    public interface IShiftService
    {
        Task<(bool Success, string Message, int ShiftID)> OpenShiftAsync(OpenShiftViewModel model, int cashierID);
        Task<(bool Success, string Message)> CloseShiftAsync(CloseShiftViewModel model, int cashierID);
        Task<Shift> GetCurrentShiftAsync(int cashierID);
        Task<Shift> GetShiftByIdAsync(int shiftID);
        Task<bool> HasOpenShiftAsync(int cashierID);
        Task<CloseShiftViewModel> GetCloseShiftDataAsync(int shiftID);
    }

    public class ShiftService : IShiftService
    {
        private readonly CarWashDbContext _context;
        private readonly IAuditService _auditService;

        public ShiftService(CarWashDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        /// <summary>
        /// Opens a new shift with cash denomination tracking
        /// </summary>
        public async Task<(bool Success, string Message, int ShiftID)> OpenShiftAsync(OpenShiftViewModel model, int cashierID)
        {
            try
            {
                // Check if cashier already has an open shift
                var hasOpenShift = await HasOpenShiftAsync(cashierID);
                if (hasOpenShift)
                {
                    return (false, "You already have an open shift. Please close it first.", 0);
                }

                // Generate shift number
                var shiftDate = DateTime.Today;
                var nextNumber = await _context.Shifts
                    .Where(s => s.ShiftDate == shiftDate)
                    .CountAsync() + 1;

                var shiftNumber = $"SH{shiftDate:yyyyMMdd}{nextNumber:000}";

                // Create shift
                var shift = new Shift
                {
                    ShiftNumber = shiftNumber,
                    CashierID = cashierID,
                    ShiftDate = shiftDate,
                    ShiftType = model.ShiftType,
                    OpeningTime = DateTime.Now,
                    OpeningFloat = model.OpeningFloat,
                    IsReconciled = false
                };

                _context.Shifts.Add(shift);
                await _context.SaveChangesAsync();

                // Record opening cash denomination
                var openingRecon = new ShiftCashReconciliation
                {
                    ShiftID = shift.ShiftID,
                    ReconciliationType = "Opening",
                    R200_Count = model.R200_Count,
                    R100_Count = model.R100_Count,
                    R50_Count = model.R50_Count,
                    R20_Count = model.R20_Count,
                    R10_Count = model.R10_Count,
                    R5_Coins = model.R5_Coins,
                    R2_Coins = model.R2_Coins,
                    R1_Coins = model.R1_Coins,
                    Cents_Total = model.Cents_Total,
                    TotalCash = model.OpeningFloat,
                    CountedBy = cashierID,
                    CountDate = DateTime.Now
                };

                _context.ShiftCashReconciliations.Add(openingRecon);
                await _context.SaveChangesAsync();

                // Log action
                await _auditService.LogAsync("INSERT", "Shifts", shift.ShiftID.ToString(),
                    null, $"{{\"ShiftNumber\":\"{shiftNumber}\",\"OpeningFloat\":{model.OpeningFloat}}}", cashierID);

                return (true, $"Shift {shiftNumber} opened successfully", shift.ShiftID);
            }
            catch (Exception ex)
            {
                return (false, $"Error opening shift: {ex.Message}", 0);
            }
        }

        /// <summary>
        /// Closes shift with cash reconciliation and variance calculation
        /// </summary>
        public async Task<(bool Success, string Message)> CloseShiftAsync(CloseShiftViewModel model, int cashierID)
        {
            try
            {
                var shift = await _context.Shifts
                    .Include(s => s.Cashier)
                    .FirstOrDefaultAsync(s => s.ShiftID == model.ShiftID);

                if (shift == null)
                {
                    return (false, "Shift not found");
                }

                if (shift.CashierID != cashierID)
                {
                    return (false, "This shift does not belong to you");
                }

                if (shift.ClosingTime.HasValue)
                {
                    return (false, "This shift is already closed");
                }

                // Calculate expected cash
                var cashPayments = await _context.Payments
                    .Where(p => p.ShiftID == shift.ShiftID && p.PaymentMethod == "Cash" && !p.IsVoided)
                    .SumAsync(p => p.Amount);

                var expectedCash = shift.OpeningFloat + cashPayments;

                // Calculate actual cash from denominations
                var actualCash = (model.R200_Count * 200) +
                                (model.R100_Count * 100) +
                                (model.R50_Count * 50) +
                                (model.R20_Count * 20) +
                                (model.R10_Count * 10) +
                                model.R5_Coins + model.R2_Coins + model.R1_Coins + model.Cents_Total;

                var variance = actualCash - expectedCash;

                // Update shift
                shift.ClosingTime = DateTime.Now;
                shift.ExpectedCash = expectedCash;
                shift.ActualCash = actualCash;
                shift.Variance = variance;
                shift.TotalOrders = await _context.Payments
                    .Where(p => p.ShiftID == shift.ShiftID && !p.IsVoided)
                    .CountAsync();
                shift.TotalRevenue = await _context.Payments
                    .Where(p => p.ShiftID == shift.ShiftID && !p.IsVoided)
                    .SumAsync(p => p.Amount);

                // Record closing cash denomination
                var closingRecon = new ShiftCashReconciliation
                {
                    ShiftID = shift.ShiftID,
                    ReconciliationType = "Closing",
                    R200_Count = model.R200_Count,
                    R100_Count = model.R100_Count,
                    R50_Count = model.R50_Count,
                    R20_Count = model.R20_Count,
                    R10_Count = model.R10_Count,
                    R5_Coins = model.R5_Coins,
                    R2_Coins = model.R2_Coins,
                    R1_Coins = model.R1_Coins,
                    Cents_Total = model.Cents_Total,
                    TotalCash = actualCash,
                    CountedBy = cashierID,
                    CountDate = DateTime.Now
                };

                _context.ShiftCashReconciliations.Add(closingRecon);
                await _context.SaveChangesAsync();

                // Log action
                await _auditService.LogAsync("UPDATE", "Shifts", shift.ShiftID.ToString(),
                    null, $"{{\"ClosingTime\":\"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\",\"Variance\":{variance}}}", cashierID);

                // Check variance threshold
                var maxVarianceSetting = await _context.SystemSettings
                    .FirstOrDefaultAsync(s => s.SettingKey == "MaxVarianceAlertAmount");

                var maxVariance = maxVarianceSetting != null ? maxVarianceSetting.GetDecimalValue() : 50;

                if (Math.Abs(variance) > maxVariance)
                {
                    var alertMessage = variance < 0
                        ? $"ALERT: Cash shortage of R{Math.Abs(variance):N2} detected in shift {shift.ShiftNumber}!"
                        : $"ALERT: Cash overage of R{variance:N2} detected in shift {shift.ShiftNumber}!";

                    // Here you would send SMS/Email to owner
                    // await _notificationService.SendAlertAsync(alertMessage);

                    return (true, $"Shift closed. {alertMessage}");
                }

                return (true, $"Shift {shift.ShiftNumber} closed successfully. Variance: R{variance:N2}");
            }
            catch (Exception ex)
            {
                return (false, $"Error closing shift: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the current open shift for a cashier
        /// </summary>
        public async Task<Shift> GetCurrentShiftAsync(int cashierID)
        {
            return await _context.Shifts
                .Include(s => s.Cashier)
                .FirstOrDefaultAsync(s => s.CashierID == cashierID && s.ClosingTime == null);
        }

        /// <summary>
        /// Gets shift by ID
        /// </summary>
        public async Task<Shift> GetShiftByIdAsync(int shiftID)
        {
            return await _context.Shifts
                .Include(s => s.Cashier)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.ShiftID == shiftID);
        }

        /// <summary>
        /// Checks if cashier has an open shift
        /// </summary>
        public async Task<bool> HasOpenShiftAsync(int cashierID)
        {
            return await _context.Shifts
                .AnyAsync(s => s.CashierID == cashierID && s.ClosingTime == null);
        }

        /// <summary>
        /// Prepares data for closing shift screen
        /// </summary>
        public async Task<CloseShiftViewModel> GetCloseShiftDataAsync(int shiftID)
        {
            var shift = await GetShiftByIdAsync(shiftID);
            if (shift == null) return null;

            var cashPayments = await _context.Payments
                .Where(p => p.ShiftID == shiftID && p.PaymentMethod == "Cash" && !p.IsVoided)
                .SumAsync(p => p.Amount);

            var expectedCash = shift.OpeningFloat + cashPayments;

            var orderCount = await _context.Payments
                .Where(p => p.ShiftID == shiftID && !p.IsVoided)
                .CountAsync();

            var totalRevenue = await _context.Payments
                .Where(p => p.ShiftID == shiftID && !p.IsVoided)
                .SumAsync(p => p.Amount);

            return new CloseShiftViewModel
            {
                ShiftID = shift.ShiftID,
                ShiftNumber = shift.ShiftNumber,
                CashierName = shift.Cashier.FullName,
                OpeningFloat = shift.OpeningFloat,
                TotalOrders = orderCount,
                TotalRevenue = totalRevenue,
                ExpectedCash = expectedCash
            };
        }
    }
}