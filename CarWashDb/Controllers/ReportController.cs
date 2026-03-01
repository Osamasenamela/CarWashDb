using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Services;

namespace CarWashManagement.Controllers
{
    /// <summary>
    /// Controller for reports and analytics
    /// </summary>
    [Authorize(Roles = "Owner,Manager")]
    public class ReportController : Controller
    {
        private readonly CarWashDbContext _context;
        private readonly IReportService _reportService;

        public ReportController(CarWashDbContext context, IReportService reportService)
        {
            _context = context;
            _reportService = reportService;
        }

        /// <summary>
        /// Reports menu/index
        /// </summary>
        public IActionResult Index()
        {
            return View();
        }

        /// <summary>
        /// Daily revenue report
        /// </summary>
        public async Task<IActionResult> DailyRevenue(DateTime? date)
        {
            var targetDate = date ?? DateTime.Today;
            ViewBag.SelectedDate = targetDate.ToString("yyyy-MM-dd");

            // Get orders for the day
            var dailyOrders = await _context.WashOrders
                .Include(o => o.Payment)
                .Include(o => o.Customer)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Where(o => o.OrderDate.Date == targetDate.Date && (o.OrderStatus == "Completed" || o.OrderStatus == "Paid"))
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            // Calculate metrics
            var totalRevenue = dailyOrders.Where(o => o.Payment != null).Sum(o => o.Payment.Amount);
            var totalOrders = dailyOrders.Count;
            var outstanding = dailyOrders.Where(o => o.Payment == null).Sum(o => o.FinalAmount);

            // Payment breakdown
            var cashRev = dailyOrders.Where(o => o.Payment != null && o.Payment.PaymentMethod == "Cash").Sum(o => o.Payment.Amount);
            var cardRev = dailyOrders.Where(o => o.Payment != null && o.Payment.PaymentMethod == "Card").Sum(o => o.Payment.Amount);
            var eftRev = dailyOrders.Where(o => o.Payment != null && o.Payment.PaymentMethod == "EFT").Sum(o => o.Payment.Amount);

            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.TotalOrders = totalOrders;
            ViewBag.Outstanding = outstanding;
            ViewBag.CashRev = cashRev;
            ViewBag.CardRev = cardRev;
            ViewBag.EFTRev = eftRev;

            return View(dailyOrders);
        }

        /// <summary>
        /// Staff productivity report
        /// </summary>
        public async Task<IActionResult> StaffProductivity(DateTime? startDate, DateTime? endDate)
        {
            startDate ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            endDate ??= DateTime.Today;

            var productivity = await _context.Users
                .Where(u => u.IsActive && u.UserRoles.Any(ur => ur.Role.RoleName == "Washer" || ur.Role.RoleName == "Manager" || ur.Role.RoleName == "Owner"))
                .Select(u => new
                {
                    StaffId = u.UserID,
                    StaffName = u.FullName,
                    Role = u.UserRoles.FirstOrDefault().Role.RoleName,
                    TotalOrders = _context.WashOrders.Count(o => o.AssignedWasherID == u.UserID && o.OrderDate.Date >= startDate.Value.Date && o.OrderDate.Date <= endDate.Value.Date && (o.OrderStatus == "Completed" || o.OrderStatus == "Paid")),
                    TotalRevenue = _context.WashOrders.Where(o => o.AssignedWasherID == u.UserID && o.OrderDate.Date >= startDate.Value.Date && o.OrderDate.Date <= endDate.Value.Date && (o.OrderStatus == "Completed" || o.OrderStatus == "Paid")).Sum(o => o.FinalAmount),
                    AvgServiceTime = _context.WashOrders.Where(o => o.AssignedWasherID == u.UserID && o.OrderDate.Date >= startDate.Value.Date && o.OrderDate.Date <= endDate.Value.Date && o.ServiceTimeMinutes.HasValue).Average(o => (double?)o.ServiceTimeMinutes) ?? 0
                })
                .Where(p => p.TotalOrders > 0)
                .OrderByDescending(p => p.TotalOrders)
                .ToListAsync();

            ViewBag.StartDate = startDate.Value;
            ViewBag.EndDate = endDate.Value;
            
            return View(productivity);
        }

        /// <summary>
        /// Service performance report
        /// </summary>
        public async Task<IActionResult> ServicePerformance(DateTime? startDate, DateTime? endDate)
        {
            var start = startDate ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var end = endDate ?? DateTime.Today;

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");

            var orders = await _context.WashOrders
                .Include(o => o.Service)
                .Include(o => o.Payment)
                .Where(o => o.OrderDate.Date >= start.Date && o.OrderDate.Date <= end.Date && o.Payment != null)
                .ToListAsync();

            var totalRevenue = orders.Sum(o => o.Payment.Amount);

            var performance = orders
                .GroupBy(o => o.Service.ServiceName)
                .Select(g => new
                {
                    ServiceName = g.Key,
                    TimesOrdered = g.Count(),
                    TotalRevenue = g.Sum(o => o.Payment.Amount),
                    AvgPrice = g.Average(o => o.Payment.Amount),
                    Percentage = totalRevenue > 0 ? (g.Sum(o => o.Payment.Amount) / totalRevenue) * 100 : 0
                })
                .OrderByDescending(x => x.TotalRevenue)
                .ToList();

            ViewBag.TotalRevenue = totalRevenue;

            return View(performance);
        }

        /// <summary>
        /// Display unpaid transactions report
        /// </summary>
        public async Task<IActionResult> UnpaidTransactions()
        {
            var unpaidOrders = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Service)
                .Include(o => o.VehicleType)
                .Where(o => o.OrderStatus == "Completed" && o.Payment == null)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(unpaidOrders);
        }

        /// <summary>
        /// End of day report
        /// </summary>
        public async Task<IActionResult> EndOfDay(DateTime? date)
        {
            date ??= DateTime.Today;

            var orders = await _context.WashOrders
                .Include(o => o.Service)
                .Include(o => o.Payment)
                .Where(o => o.OrderDate.Date == date.Value.Date)
                .ToListAsync();

            var payments = await _context.Payments
                .Where(p => p.PaymentDate.Date == date.Value.Date && !p.IsVoided)
                .ToListAsync();

            ViewBag.Date = date.Value;
            ViewBag.TotalOrders = orders.Count;
            ViewBag.CompletedOrders = orders.Count(o => o.OrderStatus == "Completed" || o.OrderStatus == "Paid");
            ViewBag.TotalRevenue = payments.Sum(p => p.Amount);
            ViewBag.CashRevenue = payments.Where(p => p.PaymentMethod == "Cash").Sum(p => p.Amount);
            ViewBag.CardRevenue = payments.Where(p => p.PaymentMethod == "Card").Sum(p => p.Amount);
            ViewBag.EFTRevenue = payments.Where(p => p.PaymentMethod == "EFT").Sum(p => p.Amount);
            ViewBag.UnpaidOrders = orders.Count(o => o.Payment == null && o.OrderStatus == "Completed");
            ViewBag.MostPopularService = orders.Any() 
                ? orders.GroupBy(o => o.Service?.ServiceName)
                        .OrderByDescending(g => g.Count())
                        .Select(g => g.Key)
                        .FirstOrDefault() ?? "N/A"
                : "N/A";
            ViewBag.PeakHour = orders.Any()
                ? orders.GroupBy(o => o.OrderDate.Hour)
                        .OrderByDescending(g => g.Count())
                        .Select(g => g.Key)
                        .FirstOrDefault()
                : 0;

            return View(orders);
        }

        /// <summary>
        /// Export orders to Excel
        /// </summary>
        public async Task<IActionResult> ExportToExcel(DateTime? startDate, DateTime? endDate)
        {
            startDate ??= DateTime.Today;
            endDate ??= DateTime.Today;

            var orders = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Service)
                .Include(o => o.VehicleType)
                .Include(o => o.Payment)
                .Where(o => o.OrderDate.Date >= startDate.Value.Date && o.OrderDate.Date <= endDate.Value.Date)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            // Set EPPlus license context
            ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial;

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Orders");

                // Headers
                worksheet.Cells[1, 1].Value = "Order Number";
                worksheet.Cells[1, 2].Value = "Date";
                worksheet.Cells[1, 3].Value = "Customer";
                worksheet.Cells[1, 4].Value = "Phone";
                worksheet.Cells[1, 5].Value = "Vehicle Type";
                worksheet.Cells[1, 6].Value = "Service";
                worksheet.Cells[1, 7].Value = "Amount";
                worksheet.Cells[1, 8].Value = "Payment Method";
                worksheet.Cells[1, 9].Value = "Status";

                // Style headers
                using (var range = worksheet.Cells[1, 1, 1, 9])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                // Data
                int row = 2;
                foreach (var order in orders)
                {
                    worksheet.Cells[row, 1].Value = order.OrderNumber;
                    worksheet.Cells[row, 2].Value = order.OrderDate.ToString("yyyy-MM-dd HH:mm");
                    worksheet.Cells[row, 3].Value = order.Customer?.FullName ?? "Walk-in";
                    worksheet.Cells[row, 4].Value = order.Customer?.PhoneNumber ?? "";
                    worksheet.Cells[row, 5].Value = order.VehicleType?.TypeName;
                    worksheet.Cells[row, 6].Value = order.Service?.ServiceName;
                    worksheet.Cells[row, 7].Value = order.FinalAmount;
                    worksheet.Cells[row, 8].Value = order.Payment?.PaymentMethod ?? "Unpaid";
                    worksheet.Cells[row, 9].Value = order.OrderStatus;
                    row++;
                }

                // Auto-fit columns
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                // Add totals
                if (row > 2)
                {
                    worksheet.Cells[row, 6].Value = "TOTAL:";
                    worksheet.Cells[row, 7].Formula = $"SUM(G2:G{row - 1})";
                    worksheet.Cells[row, 6, row, 7].Style.Font.Bold = true;
                }

                var stream = new MemoryStream(package.GetAsByteArray());
                var fileName = $"CarWash_Orders_{startDate.Value:yyyyMMdd}_to_{endDate.Value:yyyyMMdd}.xlsx";

                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        /// <summary>
        /// Monthly summary report
        /// </summary>
        public async Task<IActionResult> MonthlySummary(int? year, int? month)
        {
            year ??= DateTime.Today.Year;
            month ??= DateTime.Today.Month;

            var startDate = new DateTime(year.Value, month.Value, 1);
            var endDate = startDate.AddMonths(1);

            var orders = await _context.WashOrders
                .Include(o => o.Payment)
                .Where(o => o.OrderDate >= startDate && o.OrderDate < endDate &&
                           (o.OrderStatus == "Completed" || o.OrderStatus == "Paid"))
                .ToListAsync();

            var payments = await _context.Payments
                .Where(p => p.PaymentDate >= startDate && p.PaymentDate < endDate && !p.IsVoided)
                .ToListAsync();

            ViewBag.Year = year.Value;
            ViewBag.Month = month.Value;
            ViewBag.MonthName = startDate.ToString("MMMM yyyy");
            ViewBag.TotalOrders = orders.Count;
            ViewBag.TotalRevenue = payments.Sum(p => p.Amount);
            ViewBag.CashRevenue = payments.Where(p => p.PaymentMethod == "Cash").Sum(p => p.Amount);
            ViewBag.CardRevenue = payments.Where(p => p.PaymentMethod == "Card").Sum(p => p.Amount);
            ViewBag.EFTRevenue = payments.Where(p => p.PaymentMethod == "EFT").Sum(p => p.Amount);
            ViewBag.AvgOrderValue = orders.Any() ? orders.Average(o => o.FinalAmount) : 0;
            ViewBag.UniqueCustomers = orders.Where(o => o.CustomerID.HasValue).Select(o => o.CustomerID).Distinct().Count();

            return View(orders);
        }
    }
}
