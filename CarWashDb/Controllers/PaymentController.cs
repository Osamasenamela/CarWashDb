using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Services;
using CarWashManagement.ViewModels;

namespace CarWashManagement.Controllers
{
    /// <summary>
    /// Controller for payment processing (CRITICAL)
    /// </summary>
    [Authorize(Roles = "Owner,Manager,Cashier")]
    public class PaymentController : Controller
    {
        private readonly CarWashDbContext _context;
        private readonly IPaymentService _paymentService;
        private readonly IShiftService _shiftService;

        public PaymentController(CarWashDbContext context, IPaymentService paymentService, IShiftService shiftService)
        {
            _context = context;
            _paymentService = paymentService;
            _shiftService = shiftService;
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out int userId) ? userId : 0;
        }

        /// <summary>
        /// Display all payments for today
        /// </summary>
        public async Task<IActionResult> Index()
        {
            var today = DateTime.Today;
            var payments = await _context.Payments
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Customer)
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Service)
                .Include(p => p.Processor)
                .Where(p => p.PaymentDate >= today)
                .OrderByDescending(p => p.PaymentDate)
                .ToListAsync();

            return View(payments);
        }

        /// <summary>
        /// Display payment details
        /// </summary>
        public async Task<IActionResult> Details(int id)
        {
            var payment = await _paymentService.GetPaymentByIdAsync(id);

            if (payment == null)
            {
                return NotFound();
            }

            return View(payment);
        }

        /// <summary>
        /// Display form to process payment for an order
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Process(int id)
        {
            var userId = GetCurrentUserId();

            // Check if user has open shift
            var currentShift = await _shiftService.GetCurrentShiftAsync(userId);
            if (currentShift == null && !User.IsInRole("Manager") && !User.IsInRole("Owner"))
            {
                TempData["Error"] = "You must have an open shift to process payments.";
                return RedirectToAction("OpenShift", "Shift");
            }

            var order = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.Service)
                .Include(o => o.VehicleType)
                .FirstOrDefaultAsync(o => o.OrderID == id);

            if (order == null)
            {
                return NotFound();
            }

            if (order.OrderStatus == "Paid")
            {
                TempData["Error"] = "This order has already been paid.";
                return RedirectToAction("Details", "Order", new { id = id });
            }

            if (order.OrderStatus != "Completed")
            {
                TempData["Warning"] = "Order is not marked as completed yet. Processing payment anyway.";
            }

            var model = new ProcessPaymentViewModel
            {
                OrderID = order.OrderID,
                OrderNumber = order.OrderNumber,
                CustomerName = order.Customer != null ? order.Customer.FullName : "Walk-in",
                VehicleDescription = order.Vehicle?.VehicleDescription ?? order.VehicleType.TypeName,
                ServiceName = order.Service.ServiceName,
                AmountDue = order.FinalAmount,
                ShiftID = currentShift?.ShiftID ?? 0
            };

            return View(model);
        }

        /// <summary>
        /// Process payment submission
        /// </summary>
        /// <summary>
        /// Process payment submission - FOR EXTERNAL CARD MACHINES
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Process(ProcessPaymentViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Validate cash payment ONLY
            if (model.PaymentMethod == "Cash")
            {
                if (!model.CashReceived.HasValue || model.CashReceived.Value < model.AmountDue)
                {
                    ModelState.AddModelError("CashReceived", "Cash received must be equal to or greater than amount due.");
                    return View(model);
                }
                model.ChangeGiven = model.CashReceived.Value - model.AmountDue;
            }
            else if (model.PaymentMethod == "Card" || model.PaymentMethod == "EFT")
            {
                // For card/EFT, ask for transaction reference from external machine
                if (string.IsNullOrEmpty(model.TransactionReference))
                {
                    ModelState.AddModelError("TransactionReference",
                        "Please enter the approval code from your card machine");
                    return View(model);
                }

                // No change for card payments
                model.CashReceived = null;
                model.ChangeGiven = null;
            }

            var userId = GetCurrentUserId();

            // ✅ PROCESS PAYMENT - This marks order as PAID immediately
            var (success, message, paymentID) = await _paymentService.ProcessPaymentAsync(model, userId);

            if (success)
            {
                // ✅ SUCCESS MESSAGE
                TempData["PaymentSuccess"] = $"Payment of R {model.AmountDue:N2} processed successfully! Order #{model.OrderNumber}";
                TempData["Success"] = "✅ PAYMENT COMPLETED";

                // ✅ Auto-print receipt
                TempData["PrintReceiptOrderID"] = model.OrderID;

                // ✅ REDIRECT TO DASHBOARD
                return RedirectToAction("Dashboard", "Home");
            }
            else
            {
                TempData["Error"] = message;
                return View(model);
            }
        }


        /// <summary>
        /// Display form to void a payment (manager only)
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> Void(int id)
        {
            var payment = await _paymentService.GetPaymentByIdAsync(id);

            if (payment == null)
            {
                return NotFound();
            }

            if (payment.IsVoided)
            {
                TempData["Error"] = "This payment has already been voided.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var model = new VoidPaymentViewModel
            {
                PaymentID = payment.PaymentID,
                OrderID = payment.OrderID,
                OrderNumber = payment.WashOrder.OrderNumber,
                PaymentDate = payment.PaymentDate,
                Amount = payment.Amount,
                PaymentMethod = payment.PaymentMethod,
                CustomerName = payment.WashOrder.Customer?.FullName ?? "Walk-in"
            };

            return View(model);
        }

        /// <summary>
        /// Process payment void (manager only)
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> Void(VoidPaymentViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Verify manager password (in production, use proper authentication)
            // For now, we'll skip password verification and use role-based auth

            var userId = GetCurrentUserId();
            var (success, message) = await _paymentService.VoidPaymentAsync(model, userId);

            if (success)
            {
                TempData["Success"] = message;
                return RedirectToAction(nameof(Details), new { id = model.PaymentID });
            }
            else
            {
                TempData["Error"] = message;
                return View(model);
            }
        }

        /// <summary>
        /// Display voided payments report
        /// </summary>
        [Authorize(Roles = "Owner,Manager")]
        public async Task<IActionResult> VoidedPayments(DateTime? startDate, DateTime? endDate)
        {
            startDate ??= DateTime.Today.AddDays(-30);
            endDate ??= DateTime.Today;

            var payments = await _context.Payments
                .Include(p => p.WashOrder)
                .ThenInclude(wo => wo.Customer)
                .Include(p => p.Processor)
                .Include(p => p.Voider)
                .Where(p => p.IsVoided && p.VoidedDate >= startDate && p.VoidedDate <= endDate)
                .OrderByDescending(p => p.VoidedDate)
                .ToListAsync();

            ViewBag.StartDate = startDate.Value.ToString("yyyy-MM-dd");
            ViewBag.EndDate = endDate.Value.ToString("yyyy-MM-dd");

            return View(payments);
        }
    }
}