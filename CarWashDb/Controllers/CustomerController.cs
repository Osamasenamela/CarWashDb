using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;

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
                .Where(c => c.WashOrders.Any()) // Has at least one order
                .OrderByDescending(c => c.LoyaltyPoints)
                .ToListAsync();

            return View(customers);
        }
    }
}
