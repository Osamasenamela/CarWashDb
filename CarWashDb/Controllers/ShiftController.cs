using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Models;
using CarWashManagement.Services;
using CarWashManagement.ViewModels;

namespace CarWashManagement.Controllers
{
    /// <summary>
    /// Controller for shift management (CRITICAL for cash control)
    /// </summary>
    [Authorize]
    public class ShiftController : Controller
    {
        private readonly CarWashDbContext _context;
        private readonly IShiftService _shiftService;

        public ShiftController(CarWashDbContext context, IShiftService shiftService)
        {
            _context = context;
            _shiftService = shiftService;
        }

        /// <summary>
        /// Get current user ID from claims
        /// </summary>
        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out int userId) ? userId : 0;
        }

        /// <summary>
        /// Display list of all shifts
        /// </summary>
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> Index()
        {
            var shifts = await _context.Shifts
                .Include(s => s.Cashier)
                .Include(s => s.Reconciler)
                .OrderByDescending(s => s.ShiftDate)
                .ThenByDescending(s => s.OpeningTime)
                .Take(50)
                .ToListAsync();

            return View(shifts);
        }

        /// <summary>
        /// Display all shifts — Owner/Manager management view
        /// </summary>
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> AllShifts()
        {
            var shifts = await _context.Shifts
                .Include(s => s.Cashier)
                .Include(s => s.Reconciler)
                .OrderByDescending(s => s.ShiftDate)
                .ThenByDescending(s => s.OpeningTime)
                .ToListAsync();

            return View(shifts);
        }

        /// <summary>
        /// Show details of a specific shift
        /// </summary>
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> Details(int id)
        {
            var shift = await _shiftService.GetShiftByIdAsync(id);

            if (shift == null)
            {
                return NotFound();
            }

            var cashReconciliations = await _context.ShiftCashReconciliations
                .Include(r => r.Counter)
                .Include(r => r.Verifier)
                .Where(r => r.ShiftID == id)
                .ToListAsync();

            ViewBag.CashReconciliations = cashReconciliations;

            return View(shift);
        }

        /// <summary>
        /// Display form to open a new shift
        /// </summary>
        [Authorize(Roles = "Cashier,Manager,Owner")]
        [HttpGet]
        public async Task<IActionResult> OpenShift()
        {
            var userId = GetCurrentUserId();

            // Check if user already has an open shift
            var hasOpenShift = await _shiftService.HasOpenShiftAsync(userId);
            if (hasOpenShift)
            {
                TempData["Error"] = "You already have an open shift. Please close it first.";
                return RedirectToAction(nameof(MyShift));
            }

            // Get default opening float from settings
            var defaultFloatSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.SettingKey == "DefaultOpeningFloat");

            var model = new OpenShiftViewModel
            {
                CashierID = userId,
                OpeningFloat = defaultFloatSetting != null ? defaultFloatSetting.GetDecimalValue() : 200
            };

            return View(model);
        }

        /// <summary>
        /// Process opening a new shift
        /// </summary>
        [Authorize(Roles = "Cashier,Manager,Owner")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OpenShift(OpenShiftViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = GetCurrentUserId();
            model.CashierID = userId;

            var (success, message, shiftID) = await _shiftService.OpenShiftAsync(model, userId);

            if (success)
            {
                TempData["Success"] = message;
                return RedirectToAction(nameof(MyShift));
            }
            else
            {
                TempData["Error"] = message;
                return View(model);
            }
        }

        /// <summary>
        /// Display current user's active shift
        /// </summary>
        [Authorize(Roles = "Cashier,Manager,Owner")]
        public async Task<IActionResult> MyShift()
        {
            var userId = GetCurrentUserId();
            var shift = await _shiftService.GetCurrentShiftAsync(userId);

            if (shift == null)
            {
                TempData["Info"] = "You don't have an active shift. Please open a new shift to begin.";
                return RedirectToAction(nameof(OpenShift));
            }

            // Get today's transactions for this shift
            var payments = await _context.Payments
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Customer)
                .Where(p => p.ShiftID == shift.ShiftID && !p.IsVoided)
                .OrderByDescending(p => p.PaymentDate)
                .ToListAsync();

            ViewBag.Payments = payments;
            ViewBag.CashRevenue = payments.Where(p => p.PaymentMethod == "Cash").Sum(p => p.Amount);
            ViewBag.CardRevenue = payments.Where(p => p.PaymentMethod == "Card").Sum(p => p.Amount);
            ViewBag.EFTRevenue = payments.Where(p => p.PaymentMethod == "EFT").Sum(p => p.Amount);

            return View(shift);
        }

       

        ///// <summary>
        ///// Process closing a shift with cash reconciliation
        ///// </summary>
        //[Authorize(Roles = "Cashier,Manager,Owner")]
        //[HttpPost]
        //[ValidateAntiForgeryToken]
        //public async Task<IActionResult> CloseShift(CloseShiftViewModel model)
        //{
        //    if (!ModelState.IsValid)
        //    {
        //        return View(model);
        //    }

        //    // Calculate actual cash from denominations
        //    model.ActualCash = (model.R200_Count * 200) +
        //                      (model.R100_Count * 100) +
        //                      (model.R50_Count * 50) +
        //                      (model.R20_Count * 20) +
        //                      (model.R10_Count * 10) +
        //                      model.R5_Coins + model.R2_Coins + model.R1_Coins + model.Cents_Total;

        //    model.Variance = model.ActualCash - model.ExpectedCash;

        //    var userId = GetCurrentUserId();
        //    var (success, message) = await _shiftService.CloseShiftAsync(model, userId);

        //    if (success)
        //    {
        //        TempData["Success"] = message;
        //        return RedirectToAction(nameof(Details), new { id = model.ShiftID });
        //    }
        //    else
        //    {
        //        TempData["Error"] = message;
        //        return View(model);
        //    }
        //}

        /// <summary>
        /// Reconcile shift (manager approval)
        /// </summary>
        [Authorize(Roles = "Manager,Owner")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReconcileShift(int id)
        {
            var shift = await _context.Shifts.FindAsync(id);

            if (shift == null)
            {
                return NotFound();
            }

            if (!shift.ClosingTime.HasValue)
            {
                TempData["Error"] = "Cannot reconcile a shift that is still open.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (shift.IsReconciled)
            {
                TempData["Error"] = "This shift has already been reconciled.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var userId = GetCurrentUserId();
            shift.IsReconciled = true;
            shift.ReconciledBy = userId;
            shift.ReconciledDate = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Shift {shift.ShiftNumber} has been reconciled.";
            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>
        /// Export shift report to PDF (placeholder - implement PDF generation)
        /// </summary>
        [Authorize(Roles = "Manager,Owner")]
        public async Task<IActionResult> ExportShift(int id)
        {
            var shift = await _shiftService.GetShiftByIdAsync(id);

            if (shift == null)
            {
                return NotFound();
            }

            // TODO: Implement PDF generation using iTextSharp or similar library
            TempData["Info"] = "PDF export feature coming soon.";
            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>
        /// Display shift variance report
        /// </summary>
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> VarianceReport(DateTime? startDate, DateTime? endDate)
        {
            startDate ??= DateTime.Today.AddDays(-30);
            endDate ??= DateTime.Today;

            var shifts = await _context.Shifts
                .Include(s => s.Cashier)
                .Where(s => s.ShiftDate >= startDate && s.ShiftDate <= endDate && s.ClosingTime != null)
                .OrderByDescending(s => s.ShiftDate)
                .ToListAsync();

            ViewBag.StartDate = startDate.Value.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate.Value.ToString("yyyy-MM-dd");
            ViewBag.TotalShifts = shifts.Count;
            ViewBag.TotalVariance = shifts.Sum(s => s.Variance ?? 0);
            ViewBag.AlertCount = shifts.Count(s => Math.Abs(s.Variance ?? 0) > 50);

            return View(shifts);
        }

        /// <summary>
        /// Display form to close shift
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> CloseShift(int? shiftId)
        {
            var userId = GetCurrentUserId();

            // Get current open shift if no ID provided
            var shift = shiftId.HasValue
                ? await _context.Shifts.FindAsync(shiftId.Value)
                : await _shiftService.GetCurrentShiftAsync(userId);

            if (shift == null)
            {
                TempData["Error"] = "No open shift found.";
                return RedirectToAction("MyShift");
            }

            // Calculate expected cash
            var cashPayments = await _context.Payments
                .Where(p => p.ShiftID == shift.ShiftID && p.PaymentMethod == "Cash" && !p.IsVoided)
                .SumAsync(p => p.Amount);

            var model = new CloseShiftViewModel
            {
                ShiftID = shift.ShiftID,
                ShiftNumber = shift.ShiftNumber,
                OpeningFloat = shift.OpeningFloat,
                ExpectedCash = shift.OpeningFloat + cashPayments,
                TotalOrders = shift.TotalOrders,
               
            };

            return View(model);
        }

        /// <summary>
        /// Process shift closing
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloseShift(CloseShiftViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = GetCurrentUserId();
            var (success, message) = await _shiftService.CloseShiftAsync(model, userId);

            if (success)
            {
                TempData["Success"] = message;
                return RedirectToAction("Index", "Home");
            }
            else
            {
                TempData["Error"] = message;
                return View(model);
            }
        }


    }
}