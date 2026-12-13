using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace AgriConnect.Web;

public sealed class ApiClient(IHttpClientFactory factory)
{
    public async Task<JsonElement> Send(string service, string path, CancellationToken ct,
        string? token = null, HttpMethod? method = null, object? body = null)
    {
        using var client = factory.CreateClient(service);
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith('/') || path.Contains('\\') ||
            !Uri.TryCreate(path, UriKind.Relative, out var relative) ||
            !Uri.TryCreate(client.BaseAddress, relative, out var target) ||
            target.Authority != client.BaseAddress!.Authority || target.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Invalid service path.");
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, target);
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent) return default;
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
    }
}

public sealed class SessionStore : ITicketStore
{
    private readonly MemoryCache tickets = new(new MemoryCacheOptions { SizeLimit = 1000 });

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var id = Guid.NewGuid().ToString("N");
        return Save(id, ticket);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => Save(key, ticket);
    public Task<AuthenticationTicket?> RetrieveAsync(string key) => Task.FromResult(tickets.Get<AuthenticationTicket>(key));
    public Task RemoveAsync(string key)
    {
        tickets.Remove(key);
        return Task.CompletedTask;
    }

    private Task<string> Save(string key, AuthenticationTicket ticket)
    {
        tickets.Set(key, ticket, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpiration = ticket.Properties.ExpiresUtc ?? DateTimeOffset.UtcNow.AddMinutes(30)
        });
        return Task.FromResult(key);
    }
}

public static class Data
{
    public static JsonElement Field(this JsonElement row, string key) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var value) ? value : default;
    public static string Text(this JsonElement row, string key) => row.Field(key).ToString();
    public static JsonElement[] Rows(this JsonElement row) =>
        row.ValueKind == JsonValueKind.Array ? row.EnumerateArray().ToArray() : [];
    public static Guid Id(this JsonElement row, string key = "id") => Guid.TryParse(row.Text(key), out var id) ? id : Guid.Empty;
    public static bool Flag(this JsonElement row, string key) => row.Field(key).ValueKind == JsonValueKind.True;
}

public sealed record Market(string Search, JsonElement[] Crops, JsonElement[] Products, string? CropError, string? ProductError);
public sealed record Workspace(string Role, JsonElement Summary, JsonElement[] Requests, JsonElement[] Records,
    JsonElement[] Advice, JsonElement[] Crops, bool NeedsProfile, IReadOnlyList<string> Errors);
public sealed record Detail(string Role, JsonElement Record, JsonElement[] Officers, JsonElement[] Quotations, string? Error, JsonElement Context = default, JsonElement PendingOrder = default, JsonElement[]? Deliveries = null);

public static class RegionIdentity
{
    public static Guid ForAccount(JsonElement account, JsonElement regions)
    {
        var district = regions.Rows().FirstOrDefault(r => r.Flag("isActive") &&
            string.Equals(r.Text("name"), account.Text("region"), StringComparison.OrdinalIgnoreCase));
        if (!int.TryParse(district.Text("id"), out var id) || id <= 0) return Guid.Empty;
        return id == 3 ? Guid.Parse("11111111-1111-4111-8111-111111111111") :
            Guid.Parse($"a91c0004-0000-4000-8000-{id:x12}");
    }
}

public sealed record AdminPage(JsonElement Summary, JsonElement[] Users, JsonElement[] Regions,
    JsonElement[] Logs, JsonElement SelectedUser, JsonElement FarmerTotals, JsonElement OfficerTotals,
    JsonElement SupplierTotals, string Role, string Region, bool PendingOnly, IReadOnlyList<string> Errors);
