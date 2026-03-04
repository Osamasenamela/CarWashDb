using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using CarWashManagement.Data;
using CarWashManagement.Models;

namespace CarWashManagement.Controllers
{
    [Authorize(Roles = "Owner,Manager")]
    public class ContractController : Controller
    {
        private readonly CarWashDbContext _context;

        public ContractController(CarWashDbContext context)
        {
            _context = context;
        }

        // GET: /Contract
        public async Task<IActionResult> Index()
        {
            var contracts = await _context.Contracts.ToListAsync();
            bool hasChanges = false;
            foreach (var contract in contracts)
            {
                if (contract.LastWashDate.HasValue && 
                   (contract.LastWashDate.Value.Month != DateTime.Now.Month || contract.LastWashDate.Value.Year != DateTime.Now.Year) &&
                   contract.UsedWashesThisMonth > 0)
                {
                    contract.UsedWashesThisMonth = 0;
                    _context.Update(contract);
                    hasChanges = true;
                }
            }
            if (hasChanges) await _context.SaveChangesAsync();

            return View(contracts);
        }

        // GET: /Contract/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: /Contract/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Contract contract)
        {
            // Clear validation for properties we generate on the server
            ModelState.Remove("ContractNumber");
            ModelState.Remove("Status");
            ModelState.Remove("Creator");

            if (ModelState.IsValid)
            {
                // Auto-generate Contract Number: CT-YYYYMM-RANDOM
                contract.ContractNumber = $"CT-{DateTime.Now.ToString("yyyyMM")}-{new Random().Next(1000, 9999)}";
                
                contract.CreatedDate = DateTime.Now;
                contract.Status = "Active";

                // Get Current User ID from claims
                var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == "UserID" || c.Type == System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(userIdClaim, out int userId))
                {
                    contract.CreatedBy = userId;
                }

                _context.Add(contract);
                await _context.SaveChangesAsync();
                
                TempData["SuccessMessage"] = "Contract created successfully.";
                return RedirectToAction(nameof(Index));
            }
            return View(contract);
        }

        // GET: /Contract/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var contract = await _context.Contracts.FindAsync(id);
            if (contract == null) return NotFound();

            return View(contract);
        }

        // POST: /Contract/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Contract contract)
        {
            if (id != contract.ContractID) return NotFound();

            // Clear validation for navigation properties not passed from the form
            ModelState.Remove("Creator");

            if (ModelState.IsValid)
            {
                try
                {
                    var existingContract = await _context.Contracts.FindAsync(id);
                    if (existingContract == null) return NotFound();

                    existingContract.CompanyName = contract.CompanyName;
                    existingContract.ContactPerson = contract.ContactPerson;
                    existingContract.ContactPhone = contract.ContactPhone;
                    existingContract.ContactEmail = contract.ContactEmail;
                    existingContract.StartDate = contract.StartDate;
                    existingContract.EndDate = contract.EndDate;
                    existingContract.NumberOfVehicles = contract.NumberOfVehicles;
                    existingContract.WashesPerMonth = contract.WashesPerMonth;
                    existingContract.MonthlyAmount = contract.MonthlyAmount;
                    existingContract.Status = contract.Status;
                    existingContract.Notes = contract.Notes;

                    _context.Update(existingContract);
                    await _context.SaveChangesAsync();
                    
                    TempData["SuccessMessage"] = "Contract updated successfully.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ContractExists(contract.ContractID)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(contract);
        }

        // GET: /Contract/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var contract = await _context.Contracts
                .Include(c => c.Creator)
                .Include(c => c.RegisteredVehicles)
                .FirstOrDefaultAsync(m => m.ContractID == id);

            if (contract == null) return NotFound();

            if (contract.LastWashDate.HasValue && 
               (contract.LastWashDate.Value.Month != DateTime.Now.Month || contract.LastWashDate.Value.Year != DateTime.Now.Year) &&
               contract.UsedWashesThisMonth > 0)
            {
                contract.UsedWashesThisMonth = 0;
                _context.Update(contract);
                await _context.SaveChangesAsync();
            }

            ViewBag.BillingRecords = await _context.ContractBillingRecords
                .Where(b => b.ContractID == id)
                .OrderByDescending(b => b.ProcessedDate)
                .ToListAsync();

            return View(contract);
        }

        // GET: /Contract/WashCar/5
        // This acts as a trigger when a fleet car comes in
        public async Task<IActionResult> WashCar(int? id)
        {
            if (id == null) return NotFound();

            var contract = await _context.Contracts.FindAsync(id);
            if (contract == null) return NotFound();

            if (contract.LastWashDate.HasValue && 
               (contract.LastWashDate.Value.Month != DateTime.Now.Month || contract.LastWashDate.Value.Year != DateTime.Now.Year) &&
               contract.UsedWashesThisMonth > 0)
            {
                contract.UsedWashesThisMonth = 0;
            }

            // Validate contract status
            if (contract.Status != "Active")
            {
                TempData["ErrorMessage"] = $"Cannot wash car: Contract is currently {contract.Status}.";
                return RedirectToAction(nameof(Index));
            }

            // Check expiry date
            if (contract.EndDate < DateTime.Now)
            {
                contract.Status = "Expired";
                await _context.SaveChangesAsync();
                TempData["ErrorMessage"] = "Contract has expired.";
                return RedirectToAction(nameof(Index));
            }

            // Check wash limits
            if (contract.UsedWashesThisMonth >= contract.WashesPerMonth)
            {
                TempData["ErrorMessage"] = "Monthly wash limit reached for this contract.";
                return RedirectToAction(nameof(Index));
            }

            // Increment usage
            contract.UsedWashesThisMonth += 1;
            contract.LastWashDate = DateTime.Now;

            _context.Update(contract);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Fleet car washed successfully. Washes remaining: {contract.WashesPerMonth - contract.UsedWashesThisMonth}";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddVehicle(int contractId, string numberPlate, string make, string model)
        {
            var contract = await _context.Contracts.Include(c => c.RegisteredVehicles).FirstOrDefaultAsync(c => c.ContractID == contractId);
            if (contract == null) return NotFound();

            if (string.IsNullOrWhiteSpace(numberPlate))
            {
                TempData["ErrorMessage"] = "License plate is required.";
                return RedirectToAction(nameof(Details), new { id = contractId });
            }

            if (contract.RegisteredVehicles.Count >= contract.NumberOfVehicles)
            {
                TempData["ErrorMessage"] = $"Cannot add more than {contract.NumberOfVehicles} vehicles to this contract.";
                return RedirectToAction(nameof(Details), new { id = contractId });
            }

            if (contract.RegisteredVehicles.Any(v => v.NumberPlate.ToUpper() == numberPlate.ToUpper()))
            {
                TempData["ErrorMessage"] = "This license plate is already registered to the contract.";
                return RedirectToAction(nameof(Details), new { id = contractId });
            }

            var newVehicle = new ContractVehicle
            {
                ContractID = contractId,
                NumberPlate = numberPlate.ToUpper(),
                Make = make,
                Model = model,
                AddedDate = DateTime.Now
            };

            _context.ContractVehicles.Add(newVehicle);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Vehicle {numberPlate.ToUpper()} added successfully.";
            return RedirectToAction(nameof(Details), new { id = contractId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveVehicle(int contractVehicleId, int contractId)
        {
            var vehicle = await _context.ContractVehicles.FindAsync(contractVehicleId);
            if (vehicle != null && vehicle.ContractID == contractId)
            {
                _context.ContractVehicles.Remove(vehicle);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Vehicle removed successfully.";
            }
            return RedirectToAction(nameof(Details), new { id = contractId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RollOverMonth(int id)
        {
            var contract = await _context.Contracts.FindAsync(id);
            if (contract == null) return NotFound();

            var newRecord = new ContractBillingRecord
            {
                ContractID = contract.ContractID,
                BillingYear = DateTime.Now.Year,
                BillingMonth = DateTime.Now.Month,
                WashesAllowed = contract.WashesPerMonth,
                WashesUsed = contract.UsedWashesThisMonth,
                BilledAmount = contract.MonthlyAmount,
                ProcessedDate = DateTime.Now
            };

            _context.ContractBillingRecords.Add(newRecord);

            // Reset current month counter
            contract.UsedWashesThisMonth = 0;
            _context.Update(contract);

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Billing month rolled over successfully for {DateTime.Now:MMMM yyyy}.";
            return RedirectToAction(nameof(Details), new { id = contract.ContractID });
        }

        // GET: /Contract/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var contract = await _context.Contracts
                .FirstOrDefaultAsync(m => m.ContractID == id);

            if (contract == null) return NotFound();

            return View(contract);
        }

        // POST: /Contract/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var contract = await _context.Contracts
                .Include(c => c.RegisteredVehicles)
                .FirstOrDefaultAsync(m => m.ContractID == id);

            if (contract == null) return NotFound();

            // Soft Delete the Contract
            contract.IsDeleted = true;

            // Remove related vehicles to free up license plates for other contracts/customers
            if (contract.RegisteredVehicles != null && contract.RegisteredVehicles.Any())
            {
                _context.ContractVehicles.RemoveRange(contract.RegisteredVehicles);
            }

            _context.Update(contract);
            await _context.SaveChangesAsync();
            
            TempData["SuccessMessage"] = "Contract soft-deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        private bool ContractExists(int id)
        {
            return _context.Contracts.Any(e => e.ContractID == id);
        }
    }
}
