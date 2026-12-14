using System.Buffers.Binary;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Farmer.API.Models;

namespace Farmer.API.Integrations;

public sealed class SupplierClient(HttpClient http, IConfiguration config)
{
    // Distinct namespaces for external quotation/supplier IDs. No lossy GUID-to-int conversion.
    public static Guid ExternalId(int id, string kind) => Guid.Parse($"{kind}-0000-4000-8000-{id:x12}");
    public async Task<string?> Region(Guid regionId, CancellationToken ct)
    {
        int id;
        if (regionId == Guid.Parse("11111111-1111-4111-8111-111111111111")) id = 3;
        else if (regionId.ToString("D").StartsWith("a91c0004-0000-4000-8000-", StringComparison.Ordinal) &&
            int.TryParse(regionId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber, null, out var number) && number > 0) id = number;
        else return config[$"SupplierIntegration:Regions:{regionId:D}"]?.Trim();
        if (!Uri.TryCreate(config["ServiceUrls:AdminApi"], UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(url.UserInfo) || !url.AbsolutePath.EndsWith('/'))
            throw new HttpRequestException("Invalid Admin API URL.");
        var regions = await http.GetFromJsonAsync<List<AdminRegion>>(new Uri(url, "api/regions"), ct)
            ?? throw new JsonException("Missing Admin regions.");
        return regions.SingleOrDefault(r => r.Id == id && r.IsActive)?.Name;
    }
    private sealed record AdminRegion(int Id, string Name, bool IsActive);

    public async Task Notify(SupplyRequest row, string bearer, CancellationToken ct)
    {
        var region = await Region(row.RegionId, ct);
        if (string.IsNullOrWhiteSpace(region) || region.Length > 50)
            throw new HttpRequestException("Configure an active supplier district for this region.");
        var message = $"Address: {row.DeliveryLocation}; {row.PreferredDate:yyyy-MM-dd}; unit: {row.Unit}";
        var notification = await Send<Notification>(HttpMethod.Post, "api/notifications/regional", bearer, ct,
            new { supplyRequestId = row.SupplierRequestId, region, itemName = row.ItemName,
                requestedQuantity = (int)row.Quantity, message });
        if (notification.Id <= 0 || notification.SupplyRequestId != row.SupplierRequestId)
            throw new JsonException("Invalid supplier notification response.");
    }

    public async Task<List<Quotation>> Quotations(SupplyRequest row, string bearer, CancellationToken ct, bool includeAccepted = false)
    {
        var quotes = await Send<List<SupplierQuote>>(HttpMethod.Get,
            $"api/quotations?supplyRequestId={row.SupplierRequestId}", bearer, ct);
        if (quotes.Any(q => q is null || q.SupplyRequestId != row.SupplierRequestId) ||
            quotes.Select(q => q.Id).Distinct().Count() != quotes.Count)
            throw new JsonException("Inconsistent supplier quotations.");
        var region = await Region(row.RegionId, ct) ?? throw new HttpRequestException("Unknown or inactive region.");
        var items = await Send<List<Inventory>>(HttpMethod.Get, "api/inventory?region=" +
            Uri.EscapeDataString(region), bearer, ct);
        var result = new List<Quotation>();
        foreach (var q in quotes)
        {
            if (q.Id <= 0 || q.SupplierId <= 0 || q.TotalPrice <= 0 || q.QuotedQuantity < row.Quantity ||
                q.EstimatedDeliveryDate == default ||
                !(q.Status == "Pending" || includeAccepted && q.Status == "Accepted")) continue;
            var item = items.SingleOrDefault(i => i.Id == q.InventoryItemId);
            if (item is null || item.SupplierId != q.SupplierId ||
                !string.Equals(item.Region, region, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(item.Unit, row.Unit, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(item.ItemName, row.ItemName, StringComparison.OrdinalIgnoreCase) ||
                (q.Status == "Pending" && item.QuantityAvailable < q.QuotedQuantity)) continue;
            // Supplier has no revision/expiry fields: derive a stable content fingerprint, not a fictional expiry.
            var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
                q.Id, q.SupplyRequestId, q.SupplierId, q.InventoryItemId, q.QuotedQuantity,
                q.TotalPrice, q.EstimatedDeliveryDate, q.CreatedAt, item.ItemName, item.Unit, item.Region }));
            var version = (BinaryPrimitives.ReadInt32BigEndian(hash) & int.MaxValue) | 1;
            result.Add(new Quotation(ExternalId(q.Id, "a91c0002"), row.Id, row.Version,
                ExternalId(q.SupplierId, "a91c0003"), version, q.Status == "Pending" ? "Submitted" : "Accepted",
                q.TotalPrice, q.QuotedQuantity, item.Unit, null, DateOnly.FromDateTime(q.EstimatedDeliveryDate)));
        }
        return result;
    }

    public async Task Accept(SupplyRequest row, Quotation quote, string bearer, CancellationToken ct)
    {
        var id = int.Parse(quote.QuotationId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
        if (quote.Status == "Accepted") return; // Recover a previously successful PATCH.
        var result = await Send<SupplierQuote>(HttpMethod.Patch, $"api/quotations/{id}/status", bearer, ct,
            new { status = "Accepted" }, config["ServiceAuthentication:FarmerToSupplierKey"]);
        if (result.Id != id || result.SupplyRequestId != row.SupplierRequestId || result.Status != "Accepted" ||
            result.TotalPrice != quote.TotalPrice || result.QuotedQuantity != quote.OfferedQuantity ||
            ExternalId(result.SupplierId, "a91c0003") != quote.SupplierId)
            throw new JsonException("Supplier did not confirm the selected quotation.");
    }

    public async Task<List<Delivery>> Deliveries(SupplyOrder order, string bearer, CancellationToken ct)
    {
        var supplierId = int.Parse(order.SupplierId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
        var id = int.Parse(order.QuotationId.ToString("N")[20..], System.Globalization.NumberStyles.HexNumber);
        var deliveries = await Send<List<Delivery>>(HttpMethod.Get, $"api/deliveries?supplierId={supplierId}", bearer, ct);
        return deliveries.Where(d => d.SupplierId == supplierId && d.QuotationId == id).ToList();
    }

    private async Task<T> Send<T>(HttpMethod method, string path, string bearer, CancellationToken ct, object? body = null,
        string? serviceKey = null) where T : class
    {
        if (!Uri.TryCreate(config["ServiceUrls:SupplierApi"], UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(url.UserInfo) || !url.AbsolutePath.EndsWith('/') ||
            !Uri.TryCreate(url, path, out var destination) || destination.Authority != url.Authority ||
            destination.Scheme != Uri.UriSchemeHttps || !AuthenticationHeaderValue.TryParse(bearer, out var auth) ||
            !string.Equals(auth.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(auth.Parameter))
            throw new HttpRequestException("Supplier API URL or bearer token is missing.");
        using var request = new HttpRequestMessage(method, destination);
        request.Headers.Authorization = auth;
        if (!string.IsNullOrWhiteSpace(serviceKey)) request.Headers.Add("X-AgriConnect-Service-Key", serviceKey);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
            ?? throw new JsonException("Empty supplier response.");
    }

    public sealed record Notification(int Id, int SupplyRequestId);
    public sealed record SupplierQuote(int Id, int SupplyRequestId, int SupplierId, int InventoryItemId,
        int QuotedQuantity, decimal TotalPrice, DateTime EstimatedDeliveryDate, string Status, DateTime CreatedAt);
    public sealed record Inventory(int Id, int SupplierId, string ItemName, string Region, string Unit, int QuantityAvailable);
    public sealed record Delivery(int Id, int QuotationId, int SupplierId, string DeliveryAddress, string Status,
        DateTime? DispatchedDate, DateTime? DeliveredDate);
}
