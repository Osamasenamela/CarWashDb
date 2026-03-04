using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CarWashManagement.Data;
using CarWashManagement.Models;
using System.Linq;
using System.Threading.Tasks;

namespace CarWashManagement.Controllers
{
    [Authorize(Roles = "Owner,Manager")]
    public class ServicesController : Controller
    {
        private readonly CarWashDbContext _context;

        public ServicesController(CarWashDbContext context)
        {
            _context = context;
        }

        // GET: Services
        public async Task<IActionResult> Index()
        {
            return View(await _context.Services.ToListAsync());
        }

        // GET: Services/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var service = await _context.Services
                .Include(s => s.ServicePricings)
                .ThenInclude(sp => sp.VehicleType)
                .FirstOrDefaultAsync(m => m.ServiceID == id);
                
            if (service == null)
            {
                return NotFound();
            }

            ViewBag.VehicleTypes = new SelectList(_context.VehicleTypes, "VehicleTypeID", "TypeName");

            return View(service);
        }

        // GET: Services/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Services/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("ServiceID,ServiceName,BasePrice,EstimatedMinutes,Description,IsActive,CommissionAmount")] Service service)
        {
            if (ModelState.IsValid)
            {
                _context.Add(service);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Service created successfully!";
                return RedirectToAction(nameof(Index));
            }
            return View(service);
        }

        // GET: Services/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var service = await _context.Services.FindAsync(id);
            if (service == null)
            {
                return NotFound();
            }
            return View(service);
        }

        // POST: Services/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("ServiceID,ServiceName,BasePrice,EstimatedMinutes,Description,IsActive,CommissionAmount")] Service service)
        {
            if (id != service.ServiceID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(service);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Service updated successfully!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ServiceExists(service.ServiceID))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(service);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPricing(int serviceId, int vehicleTypeId, decimal price)
        {
            var service = await _context.Services.FindAsync(serviceId);
            if (service == null)
            {
                return NotFound();
            }

            var existingPricing = await _context.ServicePricings
                .FirstOrDefaultAsync(sp => sp.ServiceID == serviceId && sp.VehicleTypeID == vehicleTypeId);

            if (existingPricing != null)
            {
                TempData["Error"] = "Pricing for this vehicle type already exists.";
                return RedirectToAction(nameof(Details), new { id = serviceId });
            }

            var pricing = new ServicePricing
            {
                ServiceID = serviceId,
                VehicleTypeID = vehicleTypeId,
                Price = price
            };

            _context.ServicePricings.Add(pricing);
            await _context.SaveChangesAsync();
            
            TempData["Success"] = "Pricing added successfully!";
            return RedirectToAction(nameof(Details), new { id = serviceId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePricing(int id)
        {
            var pricing = await _context.ServicePricings.FindAsync(id);
            if (pricing == null)
            {
                return NotFound();
            }

            var serviceId = pricing.ServiceID;
            _context.ServicePricings.Remove(pricing);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Pricing removed successfully!";
            return RedirectToAction(nameof(Details), new { id = serviceId });
        }

        // GET: Services/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var service = await _context.Services
                .Include(s => s.WashOrders)
                .FirstOrDefaultAsync(m => m.ServiceID == id);
                
            if (service == null)
            {
                return NotFound();
            }

            return View(service);
        }

        // POST: Services/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var service = await _context.Services
                .Include(s => s.WashOrders)
                .Include(s => s.ServicePricings)
                .FirstOrDefaultAsync(m => m.ServiceID == id);
                
            if (service == null)
            {
                return NotFound();
            }

            // Soft Delete the Service (automatically hidden from lists via Global Query Filter)
            service.IsDeleted = true;
            _context.Update(service);
            await _context.SaveChangesAsync();
            
            TempData["Success"] = "Service deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        private bool ServiceExists(int id)
        {
            return _context.Services.Any(e => e.ServiceID == id);
        }
    }
}
