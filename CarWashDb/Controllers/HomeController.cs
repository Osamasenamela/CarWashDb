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
    /// Home controller with dashboard and landing pages
    /// </summary>
    public class HomeController : Controller
    {
        private readonly CarWashDbContext _context;
        private readonly IReportService _reportService;
        private readonly IShiftService _shiftService;

        public HomeController(CarWashDbContext context, IReportService reportService, IShiftService shiftService)
        {
            _context = context;
            _reportService = reportService;
            _shiftService = shiftService;
        }

        /// <summary>
        /// Landing page - redirects based on authentication
        /// </summary>
        public IActionResult Index()
        {
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction(nameof(Dashboard));
            }
            return RedirectToAction("Login", "Account");
        }

        /// <summary>
        /// Main dashboard with today's statistics
        /// </summary>
        [Authorize]
        public async Task<IActionResult> Dashboard()
        {
            if (!User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Login", "Account");
            }

            var today = DateTime.Today;

            // Get queue orders (Waiting + InProgress)
            var queueOrders = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Include(o => o.AssignedWasher)
                .Where(o => o.OrderDate.Date == today &&
                           (o.OrderStatus == "Waiting" || o.OrderStatus == "InProgress"))
                .OrderBy(o => o.OrderDate)
                .ToListAsync();

            // Create ViewModel with real data
            var model = new DashboardViewModel
            {
                Date = today,
                QueueOrders = queueOrders,
                WaitingCount = queueOrders.Count(o => o.OrderStatus == "Waiting"),
                InProgressCount = queueOrders.Count(o => o.OrderStatus == "InProgress"),
                CompletedCount = await _context.WashOrders
                    .CountAsync(o => o.OrderDate.Date == today && o.OrderStatus == "Completed"),
                TodayRevenue = await _context.Payments
                    .Where(p => p.PaymentDate.Date == today && !p.IsVoided)
                    .SumAsync(p => (decimal?)p.Amount) ?? 0,
                UnpaidCount = await _context.WashOrders
                    .CountAsync(o => o.OrderDate.Date == today &&
                                   o.OrderStatus == "Completed" &&
                                   o.Payment == null)
            };

            // Stats for ViewBag (for backward compatibility)
            ViewBag.WaitingCount = model.WaitingCount;
            ViewBag.InProgressCount = model.InProgressCount;
            ViewBag.CompletedCount = model.CompletedCount;
            ViewBag.TodayRevenue = model.TodayRevenue;

            // Check if cashier needs to open shift
            if (User.IsInRole("Cashier") && !User.IsInRole("Manager") && !User.IsInRole("Owner"))
            {
                var userId = GetCurrentUserId();
                var hasOpenShift = await _shiftService.HasOpenShiftAsync(userId);

                if (!hasOpenShift)
                {
                    TempData["Warning"] = "You need to open a shift before processing orders.";
                    ViewBag.NeedsShift = true;
                }
            }

            return View(model);
        }


        /// <summary>
        /// About page
        /// </summary>
        public IActionResult About()
        {
            return View();
        }

        /// <summary>
        /// Privacy policy page
        /// </summary>
        public IActionResult Privacy()
        {
            return View();
        }

        /// <summary>
        /// Error page
        /// </summary>
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View();
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out int userId) ? userId : 0;
        }
    }
}
