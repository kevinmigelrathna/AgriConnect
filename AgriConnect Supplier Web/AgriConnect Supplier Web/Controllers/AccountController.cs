using AgriConnect.SupplierWeb.Models;
using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Handles Supplier Portal authentication and session lifecycle
    public class AccountController : Controller
    {
        private readonly SupplierApiService _apiService;

        public AccountController(SupplierApiService apiService)
        {
            _apiService = apiService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            if (!string.IsNullOrEmpty(HttpContext.Session.GetString("JwtToken")))
                return RedirectToAction("Index", "Dashboard");

            return View(new SupplierLoginViewModel());
        }

        [HttpPost]
        public IActionResult Login(SupplierLoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            // Issue Supplier JWT token (will be swapped to AdminService /api/auth/login once AdminService is ready)
            var jwtToken = _apiService.GenerateDevSupplierJwtToken(model);

            // Store JWT token and Supplier profile in ASP.NET Core Session
            HttpContext.Session.SetString("JwtToken", jwtToken);
            HttpContext.Session.SetInt32("SupplierId", model.SupplierId);
            HttpContext.Session.SetString("SupplierName", model.SupplierName);
            HttpContext.Session.SetString("SupplierRegion", model.Region);

            TempData["Success"] = $"Welcome back, {model.SupplierName} ({model.Region} Region)!";
            return RedirectToAction("Index", "Dashboard");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}