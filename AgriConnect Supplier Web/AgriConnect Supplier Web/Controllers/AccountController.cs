using AgriConnect.SupplierWeb.Models;
using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Handles real Supplier Portal authentication and registration via AdminService
    public class AccountController : Controller
    {
        private readonly AdminAuthService _adminAuthService;

        public AccountController(AdminAuthService adminAuthService)
        {
            _adminAuthService = adminAuthService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            if (!string.IsNullOrEmpty(HttpContext.Session.GetString("JwtToken")))
                return RedirectToAction("Index", "Dashboard");

            return View(new RealLoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(RealLoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            // Authenticate against AdminService POST /api/auth/login
            var (authData, errorMessage) = await _adminAuthService.LoginAsync(model.Email, model.Password);

            if (authData == null)
            {
                ModelState.AddModelError(string.Empty, errorMessage ?? "Sign in failed.");
                return View(model);
            }

            // Store the real JWT token and Supplier profile in ASP.NET Core Session
            HttpContext.Session.SetString("JwtToken", authData.Token);
            HttpContext.Session.SetInt32("SupplierId", authData.User.Id);
            HttpContext.Session.SetString("SupplierName", authData.User.FullName);
            HttpContext.Session.SetString("SupplierRegion", authData.User.Region);

            TempData["Success"] = $"Welcome back, {authData.User.FullName} ({authData.User.Region} Region)!";
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            if (!string.IsNullOrEmpty(HttpContext.Session.GetString("JwtToken")))
                return RedirectToAction("Index", "Dashboard");

            ViewBag.Regions = await _adminAuthService.GetActiveRegionsAsync();
            return View(new SupplierRegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(SupplierRegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Regions = await _adminAuthService.GetActiveRegionsAsync();
                return View(model);
            }

            // Register new Supplier via AdminService POST /api/auth/register (pending Admin approval)
            var (success, errorMessage) = await _adminAuthService.RegisterSupplierAsync(model);
            if (!success)
            {
                ModelState.AddModelError(string.Empty, errorMessage ?? "Registration failed.");
                ViewBag.Regions = await _adminAuthService.GetActiveRegionsAsync();
                return View(model);
            }

            TempData["Success"] = "Registration submitted! Please wait for an Administrator to approve your Supplier account before signing in.";
            return RedirectToAction("Login");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}