using AgriConnect.SupplierWeb.Models;
using AgriConnect.SupplierWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Manages CRUD operations for Supplier agricultural inventory via SupplierService API
    public class InventoryController : SupplierBaseController
    {
        private readonly SupplierApiService _apiService;

        public InventoryController(SupplierApiService apiService)
        {
            _apiService = apiService;
        }

        public async Task<IActionResult> Index()
        {
            var items = await _apiService.GetInventoryAsync(CurrentSupplierId);
            return View(items);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new InventoryItemDto
            {
                SupplierId = CurrentSupplierId,
                Region = CurrentSupplierRegion
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create(InventoryItemDto model)
        {
            model.SupplierId = CurrentSupplierId;
            if (!ModelState.IsValid) return View(model);

            var result = await _apiService.CreateInventoryItemAsync(model);
            if (!result.Success)
            {
                TempData["Error"] = result.ErrorMessage;
                return View(model);
            }

            TempData["Success"] = $"Added '{model.ItemName}' to inventory.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var item = await _apiService.GetInventoryItemByIdAsync(id);
            if (item == null)
            {
                TempData["Error"] = "Inventory item not found.";
                return RedirectToAction(nameof(Index));
            }
            return View(item);
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, InventoryItemDto model)
        {
            model.SupplierId = CurrentSupplierId;
            if (!ModelState.IsValid) return View(model);

            var result = await _apiService.UpdateInventoryItemAsync(id, model);
            if (!result.Success)
            {
                TempData["Error"] = result.ErrorMessage;
                return View(model);
            }

            TempData["Success"] = $"Updated '{model.ItemName}' successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _apiService.DeleteInventoryItemAsync(id);
            if (!result.Success)
                TempData["Error"] = result.ErrorMessage;
            else
                TempData["Success"] = "Inventory item deleted.";

            return RedirectToAction(nameof(Index));
        }
    }
}