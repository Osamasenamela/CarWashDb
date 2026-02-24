using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;

namespace CarWashManagement.Controllers
{
    /// <summary>
    /// Controller for vehicle management
    /// </summary>
    [Authorize]
    public class VehicleController : Controller
    {
        private readonly CarWashDbContext _context;

        public VehicleController(CarWashDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Display wash history for a vehicle by plate number
        /// </summary>
        public async Task<IActionResult> History(string plate)
        {
            if (string.IsNullOrEmpty(plate))
            {
                TempData["Error"] = "Please provide a license plate number";
                return RedirectToAction("Dashboard", "Home");
            }

            var vehicle = await _context.Vehicles
                .Include(v => v.Customer)
                .Include(v => v.VehicleType)
                .Include(v => v.WashOrders)
                    .ThenInclude(o => o.Service)
                .Include(v => v.WashOrders)
                    .ThenInclude(o => o.Payment)
                .FirstOrDefaultAsync(v => v.NumberPlate.ToUpper() == plate.ToUpper());

            if (vehicle == null)
            {
                TempData["Error"] = $"Vehicle with plate '{plate}' not found";
                return RedirectToAction("Dashboard", "Home");
            }

            return View(vehicle);
        }

        /// <summary>
        /// Search vehicle by plate (AJAX)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> SearchByPlate(string plate)
        {
            if (string.IsNullOrEmpty(plate))
            {
                return Json(new { found = false });
            }

            var vehicle = await _context.Vehicles
                .Include(v => v.Customer)
                .Include(v => v.VehicleType)
                .Include(v => v.WashOrders)
                .FirstOrDefaultAsync(v => v.NumberPlate.ToUpper() == plate.ToUpper());

            if (vehicle == null)
            {
                return Json(new { found = false });
            }

            var lastVisit = vehicle.WashOrders
                ?.OrderByDescending(o => o.OrderDate)
                .FirstOrDefault()?.OrderDate;

            return Json(new
            {
                found = true,
                numberPlate = vehicle.NumberPlate,
                vehicleTypeId = vehicle.VehicleTypeID,
                vehicleTypeName = vehicle.VehicleType?.TypeName,
                customerId = vehicle.CustomerID,
                customerName = vehicle.Customer?.FullName,
                customerPhone = vehicle.Customer?.PhoneNumber,
                loyaltyPoints = vehicle.Customer?.LoyaltyPoints ?? 0,
                totalVisits = vehicle.WashOrders?.Count ?? 0,
                lastVisit = vehicle.WashOrders?.OrderByDescending(o => o.OrderDate)
                    .FirstOrDefault()?.OrderDate
            });
        }
    }
}
