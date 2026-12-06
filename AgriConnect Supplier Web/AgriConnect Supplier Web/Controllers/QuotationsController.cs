using AgriConnect.SupplierWeb.Models;
using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Enables Suppliers to view and submit price quotations for Farmer supply requests
    public class QuotationsController : SupplierBaseController
    {
        private readonly SupplierApiService _apiService;

        public QuotationsController(SupplierApiService apiService)
        {
            _apiService = apiService;
        }

        public async Task<IActionResult> Index()
        {
            var quotations = await _apiService.GetQuotationsAsync(CurrentSupplierId);
            return View(quotations);
        }

        // Optional query params allow pre-filling SupplyRequestId directly from a Regional Notification
        [HttpGet]
        public async Task<IActionResult> Create(int? supplyRequestId, int? requestedQty)
        {
            ViewBag.InventoryItems = await _apiService.GetInventoryAsync(CurrentSupplierId);

            return View(new QuotationDto
            {
                SupplierId = CurrentSupplierId,
                SupplyRequestId = supplyRequestId ?? 0,
                QuotedQuantity = requestedQty ?? 10,
                EstimatedDeliveryDate = DateTime.Today.AddDays(3)
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create(QuotationDto model)
        {
            model.SupplierId = CurrentSupplierId;
            if (!ModelState.IsValid)
            {
                ViewBag.InventoryItems = await _apiService.GetInventoryAsync(CurrentSupplierId);
                return View(model);
            }

            var result = await _apiService.CreateQuotationAsync(model);
            if (!result.Success)
            {
                TempData["Error"] = result.ErrorMessage;
                ViewBag.InventoryItems = await _apiService.GetInventoryAsync(CurrentSupplierId);
                return View(model);
            }

            TempData["Success"] = $"Quotation submitted for Supply Request #{model.SupplyRequestId}.";
            return RedirectToAction(nameof(Index));
        }
    }
}