using Microsoft.EntityFrameworkCore;
using CarWashManagement.Models;
using System.Collections.Generic;
using System.Reflection.Emit;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CarWashManagement.Data
{
    /// <summary>
    /// Database context for Car Wash Management System
    /// </summary>
    public class CarWashDbContext : DbContext
    {
        public CarWashDbContext(DbContextOptions<CarWashDbContext> options)
            : base(options)
        {
        }

        // DbSets for all entities
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<VehicleType> VehicleTypes { get; set; }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<Service> Services { get; set; }
        public DbSet<ServicePricing> ServicePricings { get; set; }
        public DbSet<WashOrder> WashOrders { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Shift> Shifts { get; set; }
        public DbSet<ShiftCashReconciliation> ShiftCashReconciliations { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }
        // In CarWashDbContext.cs
        public DbSet<Contract> Contracts { get; set; }
        public DbSet<ContractVehicle> ContractVehicles { get; set; }
        public DbSet<ContractBillingRecord> ContractBillingRecords { get; set; }
        public DbSet<Booking> Bookings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ============================================================
            // CONTRACT VEHICLE CONFIGURATION
            // ============================================================
            modelBuilder.Entity<ContractVehicle>(entity =>
            {
                entity.HasKey(e => e.ContractVehicleID);
                entity.HasIndex(e => new { e.ContractID, e.NumberPlate }).IsUnique(); // A plate can only be added once per contract

                entity.HasOne(e => e.Contract)
                    .WithMany(c => c.RegisteredVehicles)
                    .HasForeignKey(e => e.ContractID)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // USER & AUTHENTICATION CONFIGURATION
            // ============================================================

            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.UserID);
                entity.HasIndex(e => e.Username).IsUnique();
                entity.HasIndex(e => e.IsActive);

                entity.HasOne(e => e.Creator)
                    .WithMany()
                    .HasForeignKey(e => e.CreatedBy)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Role>(entity =>
            {
                entity.HasKey(e => e.RoleID);
                entity.HasIndex(e => e.RoleName).IsUnique();
            });

            modelBuilder.Entity<UserRole>(entity =>
            {
                entity.HasKey(e => e.UserRoleID);
                entity.HasIndex(e => new { e.UserID, e.RoleID }).IsUnique();

                entity.HasOne(e => e.User)
                    .WithMany(u => u.UserRoles)
                    .HasForeignKey(e => e.UserID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Role)
                    .WithMany(r => r.UserRoles)
                    .HasForeignKey(e => e.RoleID)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // CUSTOMER & VEHICLE CONFIGURATION
            // ============================================================

            modelBuilder.Entity<Customer>(entity =>
            {
                entity.HasKey(e => e.CustomerID);
                entity.HasIndex(e => e.PhoneNumber).IsUnique();
                entity.HasIndex(e => e.LastVisitDate);

                entity.ToTable(t => t.HasCheckConstraint("CHK_Customers_TotalWashes", "[TotalWashes] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_Customers_TotalSpent", "[TotalSpent] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_Customers_LoyaltyPoints", "[LoyaltyPoints] >= 0"));
            });

            modelBuilder.Entity<VehicleType>(entity =>
            {
                entity.HasKey(e => e.VehicleTypeID);
                entity.HasIndex(e => e.TypeName).IsUnique();

                entity.ToTable(t => t.HasCheckConstraint("CHK_VehicleTypes_Multiplier", "[PriceMultiplier] > 0"));
            });

            modelBuilder.Entity<Vehicle>(entity =>
            {
                entity.HasKey(e => e.VehicleID);
                entity.HasIndex(e => e.NumberPlate);
                entity.HasIndex(e => e.CustomerID);

                entity.HasOne(e => e.Customer)
                    .WithMany(c => c.Vehicles)
                    .HasForeignKey(e => e.CustomerID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.VehicleType)
                    .WithMany(vt => vt.Vehicles)
                    .HasForeignKey(e => e.VehicleTypeID)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // SERVICE & PRICING CONFIGURATION
            // ============================================================

            modelBuilder.Entity<Service>(entity =>
            {
                entity.HasKey(e => e.ServiceID);

                entity.ToTable(t => t.HasCheckConstraint("CHK_Services_BasePrice", "[BasePrice] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_Services_EstimatedMinutes", "[EstimatedMinutes] > 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_Services_Commission", "[CommissionAmount] >= 0"));
            });

            modelBuilder.Entity<ServicePricing>(entity =>
            {
                entity.HasKey(e => e.ServicePricingID);
                entity.HasIndex(e => new { e.ServiceID, e.VehicleTypeID }).IsUnique();

                entity.HasOne(e => e.Service)
                    .WithMany(s => s.ServicePricings)
                    .HasForeignKey(e => e.ServiceID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.VehicleType)
                    .WithMany(vt => vt.ServicePricings)
                    .HasForeignKey(e => e.VehicleTypeID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t => t.HasCheckConstraint("CHK_ServicePricing_Price", "[Price] >= 0"));
            });

            // ============================================================
            // ORDERS & PAYMENTS CONFIGURATION (CRITICAL)
            // ============================================================

            modelBuilder.Entity<WashOrder>(entity =>
            {
                entity.HasKey(e => e.OrderID);
                entity.HasIndex(e => e.OrderNumber).IsUnique();
                entity.HasIndex(e => e.OrderDate);
                entity.HasIndex(e => e.OrderStatus);
                entity.HasIndex(e => e.AssignedWasherID);

                entity.HasOne(e => e.Vehicle)
                    .WithMany(v => v.WashOrders)
                    .HasForeignKey(e => e.VehicleID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Customer)
                    .WithMany(c => c.WashOrders)
                    .HasForeignKey(e => e.CustomerID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.VehicleType)
                    .WithMany(vt => vt.WashOrders)
                    .HasForeignKey(e => e.VehicleTypeID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Service)
                    .WithMany(s => s.WashOrders)
                    .HasForeignKey(e => e.ServiceID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.AssignedWasher)
                    .WithMany(u => u.AssignedOrders)
                    .HasForeignKey(e => e.AssignedWasherID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Creator)
                    .WithMany(u => u.CreatedOrders)
                    .HasForeignKey(e => e.CreatedBy)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t => t.HasCheckConstraint("CHK_WashOrders_TotalAmount", "[TotalAmount] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_WashOrders_Discount", "[Discount] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_WashOrders_FinalAmount", "[FinalAmount] >= 0"));
            });

            modelBuilder.Entity<Payment>(entity =>
            {
                entity.HasKey(e => e.PaymentID);
                entity.HasIndex(e => e.ShiftID);
                entity.HasIndex(e => e.PaymentDate);
                entity.HasIndex(e => e.PaymentMethod);

                entity.HasOne(e => e.WashOrder)
                    .WithOne(wo => wo.Payment)
                    .HasForeignKey<Payment>(e => e.OrderID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Shift)
                    .WithMany(s => s.Payments)
                    .HasForeignKey(e => e.ShiftID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Processor)
                    .WithMany(u => u.ProcessedPayments)
                    .HasForeignKey(e => e.ProcessedBy)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Voider)
                    .WithMany()
                    .HasForeignKey(e => e.VoidedBy)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t => t.HasCheckConstraint("CHK_Payments_Amount", "[Amount] >= 0"));
            });

            modelBuilder.Entity<Shift>(entity =>
            {
                entity.HasKey(e => e.ShiftID);
                entity.HasIndex(e => e.ShiftNumber).IsUnique();
                entity.HasIndex(e => e.ShiftDate);
                entity.HasIndex(e => e.CashierID);

                entity.HasOne(e => e.Cashier)
                    .WithMany(u => u.CashierShifts)
                    .HasForeignKey(e => e.CashierID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Reconciler)
                    .WithMany()
                    .HasForeignKey(e => e.ReconciledBy)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t => t.HasCheckConstraint("CHK_Shifts_OpeningFloat", "[OpeningFloat] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_Shifts_TotalOrders", "[TotalOrders] >= 0"));
                entity.ToTable(t => t.HasCheckConstraint("CHK_Shifts_TotalRevenue", "[TotalRevenue] >= 0"));
            });

            modelBuilder.Entity<ShiftCashReconciliation>(entity =>
            {
                entity.HasKey(e => e.ReconciliationID);

                entity.HasOne(e => e.Shift)
                    .WithMany(s => s.CashReconciliations)
                    .HasForeignKey(e => e.ShiftID)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Counter)
                    .WithMany()
                    .HasForeignKey(e => e.CountedBy)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Verifier)
                    .WithMany()
                    .HasForeignKey(e => e.VerifiedBy)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // AUDIT & SETTINGS CONFIGURATION
            // ============================================================

            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(e => e.LogID);
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => e.UserID);
                entity.HasIndex(e => e.TableName);

                entity.HasOne(e => e.User)
                    .WithMany(u => u.AuditLogs)
                    .HasForeignKey(e => e.UserID)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<SystemSetting>(entity =>
            {
                entity.HasKey(e => e.SettingID);
                entity.HasIndex(e => e.SettingKey).IsUnique();

                entity.HasOne(e => e.LastModifier)
                    .WithMany()
                    .HasForeignKey(e => e.LastModifiedBy)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // GLOBAL QUERY FILTERS (SOFT DELETES)
            // ============================================================
            modelBuilder.Entity<Customer>().HasQueryFilter(e => !e.IsDeleted);
            modelBuilder.Entity<Vehicle>().HasQueryFilter(e => !e.IsDeleted);
            modelBuilder.Entity<Service>().HasQueryFilter(e => !e.IsDeleted);
            modelBuilder.Entity<Contract>().HasQueryFilter(e => !e.IsDeleted);
            modelBuilder.Entity<WashOrder>().HasQueryFilter(e => !e.IsDeleted);
        }
    }
}