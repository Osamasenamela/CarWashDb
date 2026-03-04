using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Models;

namespace CarWashManagement.Controllers
{
    /// <summary>
    /// Controller for customer management and loyalty program
    /// </summary>
    [Authorize(Roles = "Owner,Manager")]
    public class CustomerController : Controller
    {
        private readonly CarWashDbContext _context;

        public CustomerController(CarWashDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Display customer list
        /// </summary>
        public async Task<IActionResult> Index()
        {
            var customers = await _context.Customers
                .Include(c => c.Vehicles)
                .Include(c => c.WashOrders)
                    .ThenInclude(o => o.Payment)
                .OrderByDescending(c => c.LoyaltyPoints)
                .ToListAsync();

            return View(customers);
        }

        /// <summary>
        /// Display customer details
        /// </summary>
        public async Task<IActionResult> Details(int id)
        {
            var customer = await _context.Customers
                .Include(c => c.Vehicles)
                .Include(c => c.WashOrders)
                    .ThenInclude(o => o.Service)
                .FirstOrDefaultAsync(c => c.CustomerID == id);

            if (customer == null)
            {
                return NotFound();
            }

            return View(customer);
        }

        /// <summary>
        /// Display create customer form
        /// </summary>
        [HttpGet]
        public IActionResult Create()
        {
            return View(new Customer());
        }

        /// <summary>
        /// Process customer creation
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Customer model)
        {
            if (ModelState.IsValid)
            {
                // Check if phone number already exists
                var existingCustomer = await _context.Customers
                    .FirstOrDefaultAsync(c => c.PhoneNumber == model.PhoneNumber);
                    
                if (existingCustomer != null)
                {
                    ModelState.AddModelError("PhoneNumber", "A customer with this phone number already exists.");
                    return View(model);
                }

                model.RegisteredDate = System.DateTime.Now;
                model.TotalWashes = 0;
                model.TotalSpent = 0;
                model.LoyaltyPoints = 0;

                _context.Customers.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = $"Customer {model.FullName} created successfully.";
                return RedirectToAction(nameof(Index));
            }

            return View(model);
        }

        /// <summary>
        /// Display loyalty program dashboard
        /// </summary>
        public IActionResult Loyalty()
        {
            return View();
        }

        /// <summary>
        /// Display loyalty statistics for all customers
        /// </summary>
        public async Task<IActionResult> LoyaltyStats()
        {
            var customers = await _context.Customers
                .Include(c => c.WashOrders)
                .Where(c => c.WashOrders.Any())
                .OrderByDescending(c => c.LoyaltyPoints)
                .ToListAsync();

            return View(customers);
        }

        /// <summary>
        /// Export customer list to Excel
        /// </summary>
        public async Task<IActionResult> ExportToExcel()
        {
            var customers = await _context.Customers
                .Include(c => c.Vehicles)
                .Include(c => c.WashOrders)
                    .ThenInclude(o => o.Payment)
                .OrderByDescending(c => c.LoyaltyPoints)
                .ToListAsync();

            ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial;

            using var package = new ExcelPackage();
            var ws = package.Workbook.Worksheets.Add("Customers");

            // Headers
            ws.Cells[1, 1].Value = "ID";
            ws.Cells[1, 2].Value = "Full Name";
            ws.Cells[1, 3].Value = "Phone Number";
            ws.Cells[1, 4].Value = "Email";
            ws.Cells[1, 5].Value = "License Plates";
            ws.Cells[1, 6].Value = "Total Visits";
            ws.Cells[1, 7].Value = "Cash Spent";
            ws.Cells[1, 8].Value = "Card Spent";
            ws.Cells[1, 9].Value = "Loyalty Points";
            ws.Cells[1, 10].Value = "Tier";
            ws.Cells[1, 11].Value = "Last Visit";

            using (var range = ws.Cells[1, 1, 1, 11])
            {
                range.Style.Font.Bold = true;
                range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
            }

            int row = 2;
            foreach (var c in customers)
            {
                var tier = c.LoyaltyPoints >= 500 ? "VIP" :
                           c.LoyaltyPoints >= 300 ? "Gold" :
                           c.LoyaltyPoints >= 150 ? "Silver" : "Bronze";

                ws.Cells[row, 1].Value = c.CustomerID;
                ws.Cells[row, 2].Value = c.FullName;
                ws.Cells[row, 3].Value = c.PhoneNumber;
                ws.Cells[row, 4].Value = c.Email ?? "";
                ws.Cells[row, 5].Value = c.Vehicles != null
                    ? string.Join(", ", c.Vehicles.Select(v => v.NumberPlate))
                    : "";
                ws.Cells[row, 6].Value = c.WashOrders?.Count ?? 0;
                var cashSpent = c.WashOrders?.Where(o => o.Payment != null && o.Payment.PaymentMethod == "Cash" && !o.Payment.IsVoided).Sum(o => o.Payment.Amount) ?? 0;
                var cardSpent = c.WashOrders?.Where(o => o.Payment != null && o.Payment.PaymentMethod == "Card" && !o.Payment.IsVoided).Sum(o => o.Payment.Amount) ?? 0;

                ws.Cells[row, 7].Value = cashSpent;
                ws.Cells[row, 8].Value = cardSpent;
                ws.Cells[row, 9].Value = c.LoyaltyPoints;
                ws.Cells[row, 10].Value = tier;
                ws.Cells[row, 11].Value = c.LastVisitDate.HasValue
                    ? c.LastVisitDate.Value.ToString("dd MMM yyyy")
                    : "Never";
                row++;
            }

            ws.Cells[ws.Dimension.Address].AutoFitColumns();

            var stream = new MemoryStream(package.GetAsByteArray());
            return File(stream,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Customers_{System.DateTime.Today:yyyyMMdd}.xlsx");
        }
        /// <summary>
        /// Display confirmation to delete a customer
        /// </summary>
        public async Task<IActionResult> Delete(int id)
        {
            var customer = await _context.Customers
                .Include(c => c.WashOrders)
                .FirstOrDefaultAsync(c => c.CustomerID == id);

            if (customer == null)
            {
                return NotFound();
            }

            return View(customer);
        }

        /// <summary>
        /// Process customer deletion
        /// </summary>
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var customer = await _context.Customers
                .Include(c => c.WashOrders)
                .Include(c => c.Vehicles)
                .FirstOrDefaultAsync(c => c.CustomerID == id);

            if (customer == null)
            {
                return NotFound();
            }

            // Soft Delete the Customer (preserves Wash Order history)
            customer.IsDeleted = true;

            // Cascade Soft Delete to all related vehicles
            if (customer.Vehicles != null && customer.Vehicles.Any())
            {
                foreach (var vehicle in customer.Vehicles)
                {
                    vehicle.IsDeleted = true;
                }
            }

            _context.Update(customer);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Customer '{customer.FullName}' deleted successfully.";
            return RedirectToAction(nameof(Index));
        }
    }
}
