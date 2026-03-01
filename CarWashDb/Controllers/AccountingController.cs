using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Models;
using System.Collections.Generic;

namespace CarWashManagement.Controllers
{
    [Authorize(Roles = "Owner,Manager")]
    public class AccountingController : Controller
    {
        private readonly CarWashDbContext _context;

        public AccountingController(CarWashDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(DateTime? startDate, DateTime? endDate)
        {
            // Set default date range to current month if not provided
            var start = startDate ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var end = endDate ?? DateTime.Now.Date.AddDays(1).AddTicks(-1); // End of current day

            ViewBag.StartDate = start.ToString("yyyy-MM-dd");
            ViewBag.EndDate = end.ToString("yyyy-MM-dd");

            // Base queries
            var ordersInPeriod = _context.WashOrders
                .Include(o => o.Payment)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Where(o => o.OrderDate >= start && o.OrderDate <= end && o.OrderStatus != "Cancelled");

            var paymentsInPeriod = _context.Payments
                .Include(p => p.WashOrder)
                .Where(p => p.PaymentDate >= start && p.PaymentDate <= end);

            // 1. Revenue Summary
            var totalRevenue = await paymentsInPeriod.SumAsync(p => p.Amount);
            var totalOrders = await ordersInPeriod.CountAsync();
            var totalDiscounts = await ordersInPeriod.SumAsync(o => o.Discount);
            
            // Outstanding unpaid completed orders
            var outstanding = await _context.WashOrders
                .Where(o => o.OrderDate >= start && o.OrderDate <= end && o.OrderStatus == "Completed" && o.Payment == null)
                .SumAsync(o => o.FinalAmount);

            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.TotalOrders = totalOrders;
            ViewBag.AvgOrderValue = totalOrders > 0 ? totalRevenue / totalOrders : 0;
            ViewBag.Outstanding = outstanding;
            ViewBag.TotalDiscounts = totalDiscounts;

            // 2. Payment Methods
            var cashRev = await paymentsInPeriod.Where(p => p.PaymentMethod == "Cash").SumAsync(p => p.Amount);
            var cardRev = await paymentsInPeriod.Where(p => p.PaymentMethod == "Card").SumAsync(p => p.Amount);
            var eftRev = await paymentsInPeriod.Where(p => p.PaymentMethod == "EFT").SumAsync(p => p.Amount);

            ViewBag.CashRevenue = cashRev;
            ViewBag.CardRevenue = cardRev;
            ViewBag.EFTRevenue = eftRev;

            // Walk-in vs Contract
            // Assuming Walk-in is anything not tagged to a formal commercial contract.
            // Simplified: All revenue is Walk-in for now until Contract billing is fully isolated.
            ViewBag.ContractRevenue = 0m;
            ViewBag.WalkInRevenue = totalRevenue; 

            // fetch orders to memory for grouping so we don't hit EF Core translation limits
            var completedOrdersData = await ordersInPeriod.Where(o => o.Payment != null).ToListAsync();

            // 3. Vehicle Type Stats
            var vStats = completedOrdersData
                .GroupBy(o => o.VehicleType.TypeName)
                .Select(g => new
                {
                    TypeName = g.Key,
                    Count = g.Count(),
                    Revenue = g.Sum(o => o.Payment.Amount),
                    AvgPrice = g.Average(o => o.Payment.Amount),
                    Percentage = totalRevenue > 0 ? (g.Sum(o => o.Payment.Amount) / totalRevenue) * 100 : 0
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();
            ViewBag.VehicleTypeStats = vStats;

            // 4. Service Stats
            var sStats = completedOrdersData
                .GroupBy(o => o.Service.ServiceName)
                .Select(g => new
                {
                    ServiceName = g.Key,
                    TimesOrdered = g.Count(),
                    Revenue = g.Sum(o => o.Payment.Amount),
                    AvgPrice = g.Average(o => o.Payment.Amount),
                    Percentage = totalRevenue > 0 ? (g.Sum(o => o.Payment.Amount) / totalRevenue) * 100 : 0
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();
            ViewBag.ServiceStats = sStats;

            // 5. Customer Metrics
            var totalCustomers = await _context.Customers.CountAsync();
            var newCustomers = await _context.Customers
                .Where(c => c.RegisteredDate >= start && c.RegisteredDate <= end)
                .CountAsync();

            var uniqueCustomersThisPeriod = completedOrdersData
                .Where(o => o.CustomerID.HasValue)
                .Select(o => o.CustomerID.Value)
                .Distinct()
                .Count();
                
            // Very roughly: repeat rate of customers in this period who have > 1 visit total
            var repeatCustomers = completedOrdersData
                .Where(o => o.CustomerID.HasValue && o.Customer != null && o.Customer.TotalWashes > 1)
                .Select(o => o.CustomerID.Value)
                .Distinct()
                .Count();

            ViewBag.TotalCustomers = totalCustomers;
            ViewBag.NewCustomers = newCustomers;
            ViewBag.RepeatRate = uniqueCustomersThisPeriod > 0 ? (repeatCustomers * 100.0 / uniqueCustomersThisPeriod) : 0;

            // 6. Operational Metrics
            var totalDays = (end - start).TotalDays;
            if (totalDays < 1) totalDays = 1;

            var avgServiceTime = completedOrdersData
                .Where(o => o.ServiceTimeMinutes.HasValue)
                .Select(o => o.ServiceTimeMinutes.Value)
                .DefaultIfEmpty(0)
                .Average();

            var peakHour = completedOrdersData
                .GroupBy(o => o.OrderDate.Hour)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();

            ViewBag.AvgServiceTime = Math.Round(avgServiceTime, 1);
            ViewBag.DailyAverage = Math.Round(totalOrders / totalDays, 1);
            ViewBag.PeakHour = totalOrders > 0 ? peakHour : 8;

            // 7. Monthly Comparison (Last 6 Months)
            var sixMonthsAgo = DateTime.Now.AddMonths(-5);
            sixMonthsAgo = new DateTime(sixMonthsAgo.Year, sixMonthsAgo.Month, 1);
            
            var historicalData = await _context.WashOrders
                .Include(o => o.Payment)
                .Where(o => o.OrderDate >= sixMonthsAgo && o.Payment != null)
                .ToListAsync();

            var monthlyStats = historicalData
                .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month })
                .Select(g => new
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    MonthName = new DateTime(g.Key.Year, g.Key.Month, 1).ToString("MMM yyyy"),
                    Orders = g.Count(),
                    Revenue = g.Sum(o => o.Payment.Amount),
                    AvgValue = g.Average(o => o.Payment.Amount)
                })
                .OrderBy(m => m.Year).ThenBy(m => m.Month)
                .ToList();

            // Calculate Growth
            var finalMonthlyStats = new List<dynamic>();
            for (int i = 0; i < monthlyStats.Count; i++)
            {
                decimal growth = 0;
                if (i > 0 && monthlyStats[i - 1].Revenue > 0)
                {
                    growth = ((monthlyStats[i].Revenue - monthlyStats[i - 1].Revenue) / monthlyStats[i - 1].Revenue) * 100;
                }

                finalMonthlyStats.Add(new
                {
                    MonthName = monthlyStats[i].MonthName,
                    Orders = monthlyStats[i].Orders,
                    Revenue = monthlyStats[i].Revenue,
                    AvgValue = monthlyStats[i].AvgValue,
                    Growth = growth
                });
            }

            // Reverse to show latest first
            finalMonthlyStats.Reverse();
            ViewBag.MonthlyStats = finalMonthlyStats;

            return View();
        }

        public async Task<IActionResult> ExportToExcel(DateTime? startDate, DateTime? endDate)
        {
            var start = startDate ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var end = endDate ?? DateTime.Now.Date.AddDays(1).AddTicks(-1);

            var orders = await _context.WashOrders
                .Include(o => o.Payment)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Include(o => o.Customer)
                .Where(o => o.OrderDate >= start && o.OrderDate <= end && o.Payment != null)
                .OrderBy(o => o.OrderDate)
                .ToListAsync();

            OfficeOpenXml.ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial;

            using (var package = new OfficeOpenXml.ExcelPackage())
            {
                var ws = package.Workbook.Worksheets.Add("Accounting Report");
                
                // Add Headers
                ws.Cells[1, 1].Value = "Order Date";
                ws.Cells[1, 2].Value = "Order Number";
                ws.Cells[1, 3].Value = "Customer";
                ws.Cells[1, 4].Value = "Vehicle Type";
                ws.Cells[1, 5].Value = "Service";
                ws.Cells[1, 6].Value = "Payment Method";
                ws.Cells[1, 7].Value = "Amount Paid";

                using (var range = ws.Cells[1, 1, 1, 7])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                }

                int row = 2;
                foreach (var order in orders)
                {
                    ws.Cells[row, 1].Value = order.OrderDate.ToString("yyyy-MM-dd HH:mm");
                    ws.Cells[row, 2].Value = order.OrderNumber;
                    ws.Cells[row, 3].Value = order.Customer != null ? $"{order.Customer.FirstName} {order.Customer.LastName}".Trim() : "Walk-in";
                    ws.Cells[row, 4].Value = order.VehicleType?.TypeName;
                    ws.Cells[row, 5].Value = order.Service?.ServiceName;
                    ws.Cells[row, 6].Value = order.Payment?.PaymentMethod;
                    ws.Cells[row, 7].Value = order.Payment?.Amount;
                    row++;
                }

                ws.Cells.AutoFitColumns();

                var stream = new System.IO.MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;
                
                string excelName = $"AccountingReport_{start:yyyyMMdd}_{end:yyyyMMdd}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excelName);
            }
        }
    }
}
