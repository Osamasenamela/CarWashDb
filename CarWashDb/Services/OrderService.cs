using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using CarWashManagement.Data;
using CarWashManagement.Models;
using CarWashManagement.ViewModels;

namespace CarWashManagement.Services
{
    /// <summary>
    /// Service for wash order management
    /// </summary>
    public interface IOrderService
    {
        Task<(bool Success, string Message, int OrderID)> CreateOrderAsync(CreateOrderViewModel model, int createdBy);
        Task<(bool Success, string Message)> UpdateOrderStatusAsync(int orderID, string newStatus, int? washerID = null);
        Task<WashOrder> GetOrderByIdAsync(int orderID);
        Task<WashOrder> GetOrderByNumberAsync(string orderNumber);
        Task<decimal> GetServicePriceAsync(int serviceID, int vehicleTypeID);
    }

    public class OrderService : IOrderService
    {
        private readonly CarWashDbContext _context;
        private readonly IAuditService _auditService;

        public OrderService(CarWashDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        /// <summary>
        /// Creates a new wash order with customer/vehicle registration if needed
        /// </summary>
        public async Task<(bool Success, string Message, int OrderID)> CreateOrderAsync(CreateOrderViewModel model, int createdBy)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                int? customerID = null;
                int? vehicleID = null;

                // Handle customer registration
                if (!model.IsWalkIn && !string.IsNullOrEmpty(model.CustomerPhoneNumber))
                {
                    var customer = await _context.Customers
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(c => c.PhoneNumber == model.CustomerPhoneNumber);

                    if (customer == null)
                    {
                        if (!string.IsNullOrEmpty(model.FirstName) && !string.IsNullOrEmpty(model.LastName))
                        {
                            // Register new customer
                            customer = new Customer
                            {
                                FirstName = model.FirstName,
                                LastName = model.LastName,
                                PhoneNumber = model.CustomerPhoneNumber,
                                Email = model.Email,
                                RegisteredDate = DateTime.Now
                            };

                            _context.Customers.Add(customer);
                            await _context.SaveChangesAsync();
                        }
                    }
                    else if (customer.IsDeleted)
                    {
                        // Restore soft-deleted customer
                        customer.IsDeleted = false;
                        if (!string.IsNullOrEmpty(model.FirstName)) customer.FirstName = model.FirstName;
                        if (!string.IsNullOrEmpty(model.LastName)) customer.LastName = model.LastName;
                        if (!string.IsNullOrEmpty(model.Email)) customer.Email = model.Email;
                        await _context.SaveChangesAsync();
                    }

                    if (customer != null)
                    {
                        customerID = customer.CustomerID;

                        // Handle vehicle registration
                        if (!string.IsNullOrEmpty(model.VehicleNumberPlate))
                        {
                            var vehicle = await _context.Vehicles
                                .IgnoreQueryFilters()
                                .FirstOrDefaultAsync(v => v.NumberPlate == model.VehicleNumberPlate);

                            if (vehicle == null)
                            {
                                // Register new vehicle
                                vehicle = new Vehicle
                                {
                                    CustomerID = customer.CustomerID,
                                    VehicleTypeID = model.VehicleTypeID,
                                    NumberPlate = model.VehicleNumberPlate,
                                    Make = model.VehicleMake,
                                    Model = model.VehicleModel,
                                    Color = model.VehicleColor,
                                    Year = model.VehicleYear
                                };

                                System.Diagnostics.Debug.WriteLine($"[DEBUG-VEHICLE] Saving new vehicle {vehicle.NumberPlate} to Customer {vehicle.CustomerID}");
                                _context.Vehicles.Add(vehicle);
                                var savedLines = await _context.SaveChangesAsync();
                                System.Diagnostics.Debug.WriteLine($"[DEBUG-VEHICLE] Saved DB Lines: {savedLines}");
                            }
                            else if (vehicle.IsDeleted)
                            {
                                // Restore soft-deleted vehicle
                                vehicle.IsDeleted = false;
                                vehicle.CustomerID = customer.CustomerID;
                                vehicle.VehicleTypeID = model.VehicleTypeID;
                                if (!string.IsNullOrEmpty(model.VehicleMake)) vehicle.Make = model.VehicleMake;
                                if (!string.IsNullOrEmpty(model.VehicleModel)) vehicle.Model = model.VehicleModel;
                                if (!string.IsNullOrEmpty(model.VehicleColor)) vehicle.Color = model.VehicleColor;
                                if (model.VehicleYear.HasValue) vehicle.Year = model.VehicleYear;
                                await _context.SaveChangesAsync();
                            }

                            vehicleID = vehicle.VehicleID;
                        }
                    }
                }

                // Get service price
                var price = await GetServicePriceAsync(model.ServiceID, model.VehicleTypeID);
                if (price == 0)
                {
                    await transaction.RollbackAsync();
                    return (false, "Invalid service or vehicle type combination", 0);
                }

                var finalAmount = price - model.Discount;

                // Generate order number
                var orderDate = DateTime.Today;
                var nextNumber = await _context.WashOrders
                    .Where(o => o.OrderDate.Date == orderDate)
                    .CountAsync() + 1;

                var orderNumber = $"WO{orderDate:yyyyMMdd}{nextNumber:000}";

                // Create order
                var order = new WashOrder
                {
                    OrderNumber = orderNumber,
                    VehicleID = vehicleID,
                    CustomerID = customerID,
                    VehicleTypeID = model.VehicleTypeID,
                    ServiceID = model.ServiceID,
                    OrderDate = DateTime.Now,
                    OrderStatus = "Waiting",
                    TotalAmount = price,
                    Discount = model.Discount,
                    FinalAmount = finalAmount,
                    CreatedBy = createdBy,
                    Notes = model.Notes
                };

                _context.WashOrders.Add(order);
                await _context.SaveChangesAsync();

                // Log action
                await _auditService.LogAsync("INSERT", "WashOrders", order.OrderID.ToString(),
                    null, $"{{\"OrderNumber\":\"{orderNumber}\",\"FinalAmount\":{finalAmount}}}", createdBy);

                await transaction.CommitAsync();

                return (true, $"Order {orderNumber} created successfully", order.OrderID);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEBUG-CATCH] Error creating order: {ex.Message}");
                if (ex.InnerException != null)
                {
                    System.Diagnostics.Debug.WriteLine($"[DEBUG-CATCH] Inner Exception: {ex.InnerException.Message}");
                }
                
                await transaction.RollbackAsync();
                var errorMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return (false, $"Error creating order: {errorMessage}", 0);
            }
        }

        /// <summary>
        /// Updates order status (Waiting → InProgress → Completed → Paid)
        /// </summary>
        public async Task<(bool Success, string Message)> UpdateOrderStatusAsync(int orderID, string newStatus, int? washerID = null)
        {
            try
            {
                var order = await _context.WashOrders.FindAsync(orderID);
                if (order == null)
                {
                    return (false, "Order not found");
                }

                var oldStatus = order.OrderStatus;
                order.OrderStatus = newStatus;

                // Update timestamps based on status
                switch (newStatus)
                {
                    case "InProgress":
                        order.StartTime = DateTime.Now;
                        if (washerID.HasValue)
                        {
                            order.AssignedWasherID = washerID.Value;
                        }
                        break;

                    case "Completed":
                        order.EndTime = DateTime.Now;
                        if (order.StartTime.HasValue)
                        {
                            order.ServiceTimeMinutes = (int)(order.EndTime.Value - order.StartTime.Value).TotalMinutes;
                        }
                        break;
                }

                await _context.SaveChangesAsync();

                // Log action
                await _auditService.LogAsync("UPDATE", "WashOrders", orderID.ToString(),
                    $"{{\"OrderStatus\":\"{oldStatus}\"}}",
                    $"{{\"OrderStatus\":\"{newStatus}\"}}",
                    washerID ?? order.CreatedBy);

                return (true, $"Order status updated to {newStatus}");
            }
            catch (Exception ex)
            {
                return (false, $"Error updating order status: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets order by ID with all related data
        /// </summary>
        public async Task<WashOrder> GetOrderByIdAsync(int orderID)
        {
            return await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .Include(o => o.AssignedWasher)
                .Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.OrderID == orderID);
        }

        /// <summary>
        /// Gets order by order number
        /// </summary>
        public async Task<WashOrder> GetOrderByNumberAsync(string orderNumber)
        {
            return await _context.WashOrders
                .Include(o => o.Customer)
                .Include(o => o.Vehicle)
                .Include(o => o.VehicleType)
                .Include(o => o.Service)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);
        }

        /// <summary>
        /// Gets the price for a service-vehicle type combination
        /// </summary>
        public async Task<decimal> GetServicePriceAsync(int serviceID, int vehicleTypeID)
        {
            var pricing = await _context.ServicePricings
                .FirstOrDefaultAsync(sp => sp.ServiceID == serviceID && sp.VehicleTypeID == vehicleTypeID);

            if (pricing != null)
            {
                return pricing.Price;
            }

            // Fallback to base price
            var service = await _context.Services.FindAsync(serviceID);
            return service?.BasePrice ?? 0;
        }
    }
}