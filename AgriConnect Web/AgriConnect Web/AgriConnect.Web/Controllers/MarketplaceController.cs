using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.Web.Controllers;

public sealed class MarketplaceController(ApiClient api, IConfiguration config) : Controller
{
    [HttpGet("/"), HttpGet("/marketplace")]
    public async Task<IActionResult> Index(string? search, CancellationToken ct)
    {
        search = search?.Trim() ?? "";
        if (search.Length > 150) return BadRequest();
        var cropTask = Read("Farmer", "api/v1/crops?search=" + Uri.EscapeDataString(search), ct);
        var token = await HttpContext.GetTokenAsync("access_token");
        var productsTask = config.GetValue<bool>("Integration:SupplierCatalogEnabled") && !string.IsNullOrWhiteSpace(token)
            ? Read("Supplier", config["Integration:SupplierCatalogPath"]!, ct, token)
            : Task.FromResult<JsonElement[]?>(null);
        await Task.WhenAll(cropTask, productsTask);

        var crops = await cropTask;
        var products = await productsTask;
        return View(new Market(search, crops ?? [],
            (products ?? []).Where(p => search.Length == 0 ||
                new[] { p.Text("itemName"), p.Text("category"), p.Text("region") }
                    .Any(value => value.Contains(search, StringComparison.OrdinalIgnoreCase))).ToArray(),
            crops is null ? "Crop listings are temporarily unavailable." : null,
            products is null ? (string.IsNullOrWhiteSpace(token) ? "Sign in to browse supplier products." : "The Supplier catalog is currently unavailable.") : null));
    }

    [Route("/error")]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        return View("Error");
    }

    private async Task<JsonElement[]?> Read(string service, string path, CancellationToken ct, string? token = null)
    {
        try
        {
            var data = await api.Send(service, path, ct, token);
            if (data.ValueKind != JsonValueKind.Array) throw new JsonException();
            return data.Rows();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        { return null; }
    }
}