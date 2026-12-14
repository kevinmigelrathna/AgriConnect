using AgriConnect.SupplierWeb.Models;
using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Displays KPI summary metrics, regional alerts, and active deliveries for the logged-in Supplier
    public class DashboardController : SupplierBaseController
    {
        private readonly SupplierApiService _apiService;

        public DashboardController(SupplierApiService apiService)
        {
            _apiService = apiService;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var inventory = await _apiService.GetInventoryAsync(CurrentSupplierId);
                var quotations = await _apiService.GetQuotationsAsync(CurrentSupplierId);
                var deliveries = await _apiService.GetDeliveriesAsync(CurrentSupplierId);
                var notifications = await _apiService.GetNotificationsAsync(CurrentSupplierRegion);

                var model = new DashboardViewModel
                {
                    SupplierName = CurrentSupplierName,
                    Region = CurrentSupplierRegion,
                    TotalInventoryItems = inventory.Count,
                    LowStockCount = inventory.Count(i => i.QuantityAvailable <= 20),
                    PendingQuotationsCount = quotations.Count(q => q.Status == "Pending"),
                    AcceptedQuotationsCount = quotations.Count(q => q.Status == "Accepted"),
                    ActiveDeliveriesCount = deliveries.Count(d => d.Status != "Delivered"),
                    UnreadNotificationsCount = notifications.Count(n => !n.IsRead),
                    RecentNotifications = notifications.Take(5).ToList(),
                    ActiveDeliveries = deliveries.Where(d => d.Status != "Delivered").Take(5).ToList()
                };

                return View(model);
            }
            catch (Exception ex) when (ex is TaskCanceledException ||
                ex is HttpRequestException { StatusCode: not System.Net.HttpStatusCode.Unauthorized })
            {
                TempData["Error"] = "Could not connect to SupplierService API (https://localhost:7253). Make sure SupplierService is running.";
                return View(new DashboardViewModel
                {
                    SupplierName = CurrentSupplierName,
                    Region = CurrentSupplierRegion
                });
            }
        }
    }
}