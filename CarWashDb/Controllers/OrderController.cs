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
    /// Controller for wash order management
    /// </summary>
    [Authorize(Roles = "Owner,Manager,Cashier")]
    public class OrderController : Controller
    {
        private readonly CarWashDbContext _context;
        private readonly IOrderService _orderService;
        private readonly IShiftService _shiftService;

        public OrderController(CarWashDbContext context, IOrderService orderService, IShiftService shiftService)
        {
            _context = context;
            _orderService = orderService;
            _shiftService = shiftService;
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out int userId) ? userId : 0;
        }

        /// <summary>
        /// Display all orders for today
        /// </summary>
        public async Task<IActionResult> Index()
        {
            var today = DateTime.Today;
            var orders = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Include(o => o.AssignedWasher)
                .Include(o => o.Payment)
                .Where(o => o.OrderDate >= today)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        /// <summary>
        /// Display queue (waiting and in-progress orders)
        /// </summary>
        public async Task<IActionResult> Queue()
        {
            var today = DateTime.Today;
            var orders = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Include(o => o.AssignedWasher)
                .Where(o => o.OrderDate >= today &&
                           (o.OrderStatus == "Waiting" || o.OrderStatus == "InProgress"))
                .OrderBy(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        /// <summary>
        /// Display order details
        /// </summary>
        public async Task<IActionResult> Details(int id)
        {
            var order = await _orderService.GetOrderByIdAsync(id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        /// <summary>
        /// Display form to create new order
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Create(string phone = null, string plate = null)
        {
            // Check if user has open shift
            var userId = GetCurrentUserId();
            var hasOpenShift = await _shiftService.HasOpenShiftAsync(userId);

            if (!hasOpenShift && !User.IsInRole("Manager") && !User.IsInRole("Owner"))
            {
                TempData["Error"] = "You must open a shift before creating orders.";
                return RedirectToAction("OpenShift", "Shift");
            }

            await PopulateDropdowns();

            var model = new CreateOrderViewModel
            {
                CustomerPhoneNumber = phone,
                VehicleNumberPlate = plate
            };
            return View(model);
        }

        /// <summary>
        /// Process new order creation
        /// </summary>
        [Authorize(Roles = "Owner,Manager,Cashier")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateOrderViewModel model)
        {
            try
            {
                if (model.VehicleTypeID == 0 || model.ServiceID == 0)
                {
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        return Json(new { success = false, message = "Please select both Vehicle Type and Service" });

                    TempData["Error"] = "Please select both Vehicle Type and Service";
                    await PopulateDropdowns();
                    return View(model);
                }

                // Ensure quick orders successfully save to Customer Db by spoofing names if missing
                if (string.IsNullOrWhiteSpace(model.FirstName) && string.IsNullOrWhiteSpace(model.LastName))
                {
                    model.FirstName = "Walk-in";
                    model.LastName = "Customer";
                }

                if (model.Discount < 0)
                    model.Discount = 0;

                System.Diagnostics.Debug.WriteLine($"[DEBUG-QUICK-ORDER] IsWalkIn: {model.IsWalkIn}, Phone: {model.CustomerPhoneNumber}, Plate: {model.VehicleNumberPlate}, First: {model.FirstName}");

                var userId = GetCurrentUserId();
                var (success, message, orderID) = await _orderService.CreateOrderAsync(model, userId);

                if (success)
                {
                    // Return JSON for AJAX requests so the receipt popup gets the orderId
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        return Json(new { success = true, orderId = orderID });

                    TempData["Success"] = $"Order #{orderID} created successfully!";
                    TempData["OrderID"] = orderID;
                    return RedirectToAction("Dashboard", "Home");
                }
                else
                {
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        return Json(new { success = false, message });

                    TempData["Error"] = $"Failed to create order: {message}";
                    await PopulateDropdowns();
                    return View(model);
                }
            }
            catch (Exception ex)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = ex.Message });

                TempData["Error"] = $"ERROR: {ex.Message}";
                await PopulateDropdowns();
                return View(model);
            }
        }


        /// <summary>
        /// Get service price via AJAX
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetServicePrice(int serviceId, int vehicleTypeId)
        {
            var price = await _orderService.GetServicePriceAsync(serviceId, vehicleTypeId);
            return Json(new { price });
        }

        /// <summary>
        /// Search customer by phone number (AJAX)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> SearchCustomer(string phoneNumber)
        {
            var customer = await _context.Customers
                .Include(c => c.Vehicles)
                .ThenInclude(v => v.VehicleType)
                .FirstOrDefaultAsync(c => c.PhoneNumber == phoneNumber);

            if (customer == null)
            {
                return Json(new { found = false });
            }

            return Json(new
            {
                found = true,
                customerId = customer.CustomerID,
                firstName = customer.FirstName,
                lastName = customer.LastName,
                email = customer.Email,
                loyaltyPoints = customer.LoyaltyPoints,
                vehicles = customer.Vehicles.Select(v => new
                {
                    vehicleId = v.VehicleID,
                    numberPlate = v.NumberPlate,
                    description = v.VehicleDescription,
                    vehicleTypeId = v.VehicleTypeID
                })
            });
        }

        /// <summary>
        /// Update order status (for washers)
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Owner,Manager,Cashier,Washer")]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            var userId = GetCurrentUserId();
            var (success, message) = await _orderService.UpdateOrderStatusAsync(id, status, userId);

            if (success)
            {
                TempData["Success"] = message;
            }
            else
            {
                TempData["Error"] = message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>
        /// Assign washer to order
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignWasher(int orderId, int washerId)
        {
            var (success, message) = await _orderService.UpdateOrderStatusAsync(orderId, "InProgress", washerId);

            if (success)
            {
                TempData["Success"] = "Washer assigned and order started.";
            }
            else
            {
                TempData["Error"] = message;
            }

            return RedirectToAction(nameof(Details), new { id = orderId });
        }

        private async Task PopulateDropdowns()
        {
            ViewBag.VehicleTypes = new SelectList(
                await _context.VehicleTypes.OrderBy(vt => vt.TypeName).ToListAsync(),
                "VehicleTypeID",
                "TypeName"
            );

            ViewBag.Services = new SelectList(
                await _context.Services.Where(s => s.IsActive).OrderBy(s => s.ServiceName).ToListAsync(),
                "ServiceID",
                "ServiceName"
            );

            ViewBag.Washers = new SelectList(
                await _context.UserRoles
                    .Include(ur => ur.User)
                    .Include(ur => ur.Role)
                    .Where(ur => ur.Role.RoleName == "Washer" && ur.User.IsActive)
                    .Select(ur => ur.User)
                    .Distinct()
                    .OrderBy(u => u.FullName)
                    .ToListAsync(),
                "UserID",
                "FullName"
            );
        }
       

        /// <summary>
        /// Display thermal receipt for printing
        /// </summary>
        public async Task<IActionResult> Receipt(int id)
        {
            var order = await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.OrderID == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // In OrderService or wherever you generate order numbers
        public string GenerateOrderNumber()
        {
            var today = DateTime.Today;
            var todayPrefix = today.ToString("yyyyMMdd"); // 20260219

            var todayOrders = _context.WashOrders
                .Where(o => o.OrderDate.Date == today)
                .Count();

            var dailySequence = todayOrders + 1;

            // Format: 001, 002, 003... resets each day
            return dailySequence.ToString("D3"); // 001
        }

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
                lastVisit = vehicle.WashOrders?.OrderByDescending(o => o.OrderDate).FirstOrDefault()?.OrderDate
            });
        }

        /// <summary>
        /// Search all vehicles by partial plate number (for autocomplete)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> SearchVehicles(string term)
        {
            if (string.IsNullOrEmpty(term) || term.Length < 2)
                return Json(new List<object>());

            var vehicles = await _context.Vehicles
                .Include(v => v.Customer)
                .Include(v => v.VehicleType)
                .Include(v => v.WashOrders)
                .Where(v => v.NumberPlate.ToUpper().Contains(term.ToUpper()))
                .OrderBy(v => v.NumberPlate)
                .Take(10)
                .ToListAsync();

            var result = vehicles.Select(v => new
            {
                numberPlate = v.NumberPlate,
                customerName = v.Customer?.FullName ?? "Walk-in",
                customerPhone = v.Customer?.PhoneNumber ?? "",
                customerId = v.CustomerID,
                vehicleTypeId = v.VehicleTypeID,
                vehicleTypeName = v.VehicleType?.TypeName ?? "",
                loyaltyPoints = v.Customer?.LoyaltyPoints ?? 0,
                totalVisits = v.WashOrders?.Count ?? 0
            });

            return Json(result);
        }
    }
}
