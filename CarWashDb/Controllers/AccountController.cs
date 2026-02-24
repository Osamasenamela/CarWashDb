using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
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
    /// Controller for user authentication and account management
    /// </summary>
    public class AccountController : Controller
    {
        private readonly CarWashDbContext _context;
        private readonly IAuditService _auditService;

        public AccountController(CarWashDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        /// <summary>
        /// Display login form
        /// </summary>
        [HttpGet]
        public IActionResult Login(string returnUrl = null)
        {
            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Create", "Order");
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        /// <summary>
        /// Process login
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _context.Users
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.Username == model.Username && u.IsActive);

            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                return View(model);
            }

            // Verify password (using BCrypt in production)
            bool isValidPassword = VerifyPassword(model.Password, user.PasswordHash);

            if (!isValidPassword)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                return View(model);
            }

            // Create claims
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserID.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim("FullName", user.FullName)
            };

            // Add role claims
            foreach (var userRole in user.UserRoles)
            {
                claims.Add(new Claim(ClaimTypes.Role, userRole.Role.RoleName));
            }

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddHours(8)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);

            // Update last login date
            user.LastLoginDate = DateTime.Now;
            await _context.SaveChangesAsync();

            // Log action
            await _auditService.LogAsync("LOGIN", "Users", user.UserID.ToString(),
                null, null, user.UserID, HttpContext.Connection.RemoteIpAddress?.ToString());

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Create", "Order");
        }

        /// <summary>
        /// Logout
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(userIdClaim, out int userId))
            {
                await _auditService.LogAsync("LOGOUT", "Users", userId.ToString(),
                    null, null, userId, HttpContext.Connection.RemoteIpAddress?.ToString());
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        /// <summary>
        /// Access denied page
        /// </summary>
        public IActionResult AccessDenied()
        {
            return View();
        }

        /// <summary>
        /// Display change password form
        /// </summary>
        [Authorize]
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View();
        }

        /// <summary>
        /// Process password change
        /// </summary>
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdClaim, out int userId))
            {
                return RedirectToAction("Login");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            // Verify current password
            if (!VerifyPassword(model.CurrentPassword, user.PasswordHash))
            {
                ModelState.AddModelError("CurrentPassword", "Current password is incorrect.");
                return View(model);
            }

            // Update password
            user.PasswordHash = HashPassword(model.NewPassword);
            await _context.SaveChangesAsync();

            // Log action
            await _auditService.LogAsync("UPDATE", "Users", userId.ToString(),
                "{\"Action\":\"Password Change\"}", null, userId);

            TempData["Success"] = "Password changed successfully.";
            return RedirectToAction("Dashboard", "Home");
        }

        /// <summary>
        /// Helper method to verify password (use BCrypt in production)
        /// </summary>

        private bool VerifyPassword(string password, string hash)
        {
            // Log to console for debugging
            System.Diagnostics.Debug.WriteLine($"=== PASSWORD DEBUG ===");
            System.Diagnostics.Debug.WriteLine($"Password entered: '{password}'");
            System.Diagnostics.Debug.WriteLine($"Password length: {password?.Length ?? 0}");
            System.Diagnostics.Debug.WriteLine($"Hash from DB: '{hash}'");
            System.Diagnostics.Debug.WriteLine($"Hash length: {hash?.Length ?? 0}");
            System.Diagnostics.Debug.WriteLine($"Direct comparison result: {password == hash}");

            try
            {
                // Try plain text first
                if (password == hash)
                {
                    System.Diagnostics.Debug.WriteLine("MATCH: Plain text success!");
                    return true;
                }

                // Try BCrypt verification
                try
                {
                    bool bcryptResult = BCrypt.Net.BCrypt.Verify(password, hash);
                    System.Diagnostics.Debug.WriteLine($"BCrypt result: {bcryptResult}");
                    return bcryptResult;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"BCrypt error: {ex.Message}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Outer error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Helper method to hash password (use BCrypt in production)
        /// </summary>
        private string HashPassword(string password)
        {
            // In production, use BCrypt.Net.BCrypt.HashPassword(password)
            return BCrypt.Net.BCrypt.HashPassword(password);
        }
    }
}