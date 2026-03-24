using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Models;

namespace CarWashManagement.Controllers
{
    public class BookingController : Controller
    {
        private readonly CarWashDbContext _context;

        public BookingController(CarWashDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Display public booking form
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await PopulateDropdowns();
            return View();
        }

        /// <summary>
        /// Process public booking
        /// </summary>
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Booking model)
        {
            if (ModelState.IsValid)
            {
                // Simple validation: booking must be in the future, within business hours
                if (model.BookingDate.Date < DateTime.Today)
                {
                    ModelState.AddModelError("BookingDate", "Booking date cannot be in the past.");
                }
                else if (model.BookingTime < new TimeSpan(8, 0, 0) || model.BookingTime > new TimeSpan(17, 0, 0))
                {
                    ModelState.AddModelError("BookingTime", "Bookings only available during business hours (08:00 - 17:00).");
                }
                else
                {
                    model.Status = "Pending";
                    model.CreatedAt = DateTime.Now;

                    _context.Bookings.Add(model);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = $"Thank you, {model.CustomerName}! Your booking request for {model.BookingDate:dd MMM yyyy} at {model.BookingTime:hh\\:mm} has been received.";
                    return RedirectToAction("Create"); // In a real app, redirect to a "Success" page
                }
            }

            await PopulateDropdowns();
            return View(model);
        }

        private async Task PopulateDropdowns()
        {
            ViewBag.VehicleTypes = new SelectList(await _context.VehicleTypes.ToListAsync(), "VehicleTypeID", "TypeName");
            ViewBag.Services = new SelectList(await _context.Services.ToListAsync(), "ServiceID", "ServiceName");

            var pricings = await _context.ServicePricings.Select(p => new { p.ServiceID, p.VehicleTypeID, p.Price }).ToListAsync();
            var basePrices = await _context.Services.Select(s => new { s.ServiceID, s.BasePrice }).ToListAsync();

            ViewBag.PricingsJson = System.Text.Json.JsonSerializer.Serialize(pricings);
            ViewBag.BasePricesJson = System.Text.Json.JsonSerializer.Serialize(basePrices);
        }

        // ==========================================
        // STAFF MANAGEMENT ACTIONS
        // ==========================================

        /// <summary>
        /// Display all upcoming bookings for staff
        /// </summary>
        [Authorize(Roles = "Owner,Manager,Cashier")]
        [HttpGet]
        public async Task<IActionResult> Manage()
        {
            var bookings = await _context.Bookings
                .Include(b => b.VehicleType)
                .Include(b => b.Service)
                .Where(b => b.Status != "Completed") // Hide completed ones
                .OrderBy(b => b.BookingDate)
                .ThenBy(b => b.BookingTime)
                .ToListAsync();

            return View( bookings);
        }

        [Authorize(Roles = "Owner,Manager,Cashier")]
        [HttpPost]
        public async Task<IActionResult> Accept(int id)
        {
            var booking = await _context.Bookings.FindAsync(id);
            if (booking != null && booking.Status == "Pending")
            {
                booking.Status = "Confirmed";
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Booking #{id} for {booking.CustomerName} confirmed.";
            }
            return RedirectToAction(nameof(Manage));
        }

        [Authorize(Roles = "Owner,Manager,Cashier")]
        [HttpPost]
        public async Task<IActionResult> Cancel(int id)
        {
            var booking = await _context.Bookings.FindAsync(id);
            if (booking != null && booking.Status != "Completed")
            {
                booking.Status = "Cancelled";
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Booking #{id} for {booking.CustomerName} cancelled.";
            }
            return RedirectToAction(nameof(Manage));
        }

        [Authorize(Roles = "Owner,Manager,Cashier")]
        [HttpPost]
        public async Task<IActionResult> Reject(int id)
        {
            var booking = await _context.Bookings.FindAsync(id);
            if (booking != null && booking.Status == "Pending")
            {
                booking.Status = "Rejected";
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Booking request #{id} for {booking.CustomerName} was rejected.";
            }
            return RedirectToAction(nameof(Manage));
        }

        [Authorize(Roles = "Owner,Manager,Cashier")]
        [HttpPost]
        public async Task<IActionResult> MarkArrived(int id)
        {
            // When a booking arrives, convert it to a WashOrder!
            var booking = await _context.Bookings
                .Include(b => b.Service)
                .Include(b => b.VehicleType)
                .FirstOrDefaultAsync(b => b.BookingID == id);

            if (booking != null && booking.Status != "Completed")
            {
                // Verify service pricing
                var pricing = await _context.ServicePricings
                    .FirstOrDefaultAsync(p => p.ServiceID == booking.ServiceID && p.VehicleTypeID == booking.VehicleTypeID);

                decimal price = pricing?.Price ?? booking.Service.BasePrice;

                // Create a WashOrder automatically
                var washOrder = new WashOrder
                {
                    OrderNumber = "ORD-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                    VehicleTypeID = booking.VehicleTypeID,
                    ServiceID = booking.ServiceID,
                    OrderDate = DateTime.Now,
                    OrderStatus = "Waiting", // Add to queue!
                    TotalAmount = price,
                    FinalAmount = price, // Ensure FinalAmount is populated so cashiers can see it
                    Discount = 0
                };

                // Find or create customer
                var customer = await _context.Customers
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.PhoneNumber == booking.PhoneNumber);
                
                if (customer == null)
                {
                    // Split FullName into First and Last names
                    var names = booking.CustomerName?.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    string firstName = names != null && names.Length > 0 ? names[0] : "Walk-in";
                    string lastName = names != null && names.Length > 1 ? names[1] : "";

                    customer = new Customer
                    {
                        FirstName = firstName,
                        LastName = lastName,
                        PhoneNumber = booking.PhoneNumber,
                        Email = booking.Email,
                        RegisteredDate = DateTime.Now
                    };
                    _context.Customers.Add(customer);
                    await _context.SaveChangesAsync(); // Save to get ID
                }
                else if (customer.IsDeleted)
                {
                    customer.IsDeleted = false;
                    await _context.SaveChangesAsync();
                }
                washOrder.CustomerID = customer.CustomerID;

                // Try to find the user ID to set as creator
                var creatorIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(creatorIdClaim, out int creatorId))
                {
                    washOrder.CreatedBy = creatorId;
                }

                _context.WashOrders.Add(washOrder);
                
                // Mark booking as completed
                booking.Status = "Completed";

                await _context.SaveChangesAsync();

                TempData["Success"] = $"{booking.CustomerName} has arrived! Booking converted to Wash Order #{washOrder.OrderNumber}.";
            }
            return RedirectToAction(nameof(Manage));
        }
    }
}
