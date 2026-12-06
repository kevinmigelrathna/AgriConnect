using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Displays regional supply request alerts targeted to the Supplier's operating district
    public class NotificationsController : SupplierBaseController
    {
        private readonly SupplierApiService _apiService;

        public NotificationsController(SupplierApiService apiService)
        {
            _apiService = apiService;
        }

        public async Task<IActionResult> Index(bool unreadOnly = false)
        {
            ViewBag.UnreadOnly = unreadOnly;
            var notifications = await _apiService.GetNotificationsAsync(CurrentSupplierRegion, unreadOnly);
            return View(notifications);
        }

        [HttpPost]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var result = await _apiService.MarkNotificationAsReadAsync(id);
            if (!result.Success)
                TempData["Error"] = result.ErrorMessage;
            else
                TempData["Success"] = "Notification marked as read.";

            return RedirectToAction(nameof(Index));
        }
    }
}