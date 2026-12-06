using AgriConnect.SupplierWeb.Models;
using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Manages scheduling and status progression (Pending -> Dispatched -> Delivered) for accepted orders
    public class DeliveriesController : SupplierBaseController
    {
        private readonly SupplierApiService _apiService;

        public DeliveriesController(SupplierApiService apiService)
        {
            _apiService = apiService;
        }

        public async Task<IActionResult> Index()
        {
            var deliveries = await _apiService.GetDeliveriesAsync(CurrentSupplierId);
            var quotations = await _apiService.GetQuotationsAsync(CurrentSupplierId);

            // Pass Accepted quotations so the Supplier can schedule deliveries for them
            ViewBag.AcceptedQuotations = quotations.Where(q => q.Status == "Accepted").ToList();
            return View(deliveries);
        }

        [HttpPost]
        public async Task<IActionResult> Create(DeliveryDto model)
        {
            model.SupplierId = CurrentSupplierId;
            var result = await _apiService.CreateDeliveryAsync(model);

            if (!result.Success)
                TempData["Error"] = result.ErrorMessage;
            else
                TempData["Success"] = $"Delivery scheduled for Quotation #{model.QuotationId}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            var result = await _apiService.UpdateDeliveryStatusAsync(id, status);

            if (!result.Success)
                TempData["Error"] = result.ErrorMessage;
            else
                TempData["Success"] = $"Delivery #{id} marked as '{status}'.";

            return RedirectToAction(nameof(Index));
        }
    }
}