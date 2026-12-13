using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.Web.Controllers;

[Authorize(Roles = "Admin"), Route("admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(ApiClient api) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? role, string? region, bool pendingOnly, int? userId, CancellationToken ct)
    {
        var token = await HttpContext.GetTokenAsync("access_token");
        var errors = new List<string>();
        role = role is "Farmer" or "Supplier" or "Officer" or "Admin" ? role : "";
        region = (region ?? "").Trim();
        var query = $"api/users?role={Uri.EscapeDataString(role)}&region={Uri.EscapeDataString(region)}&pendingOnly={pendingOnly.ToString().ToLowerInvariant()}";
        var summary = await Read("Admin", "api/users/dashboard-summary", "Account totals", token, errors, ct);
        var users = await Read("Admin", query, "Accounts", token, errors, ct);
        var regions = await Read("Admin", "api/regions?includeInactive=true", "Regions", token, errors, ct);
        var logs = await Read("Admin", "api/auditlogs?take=50", "Audit trail", token, errors, ct);
        var selected = userId is > 0 ? await Read("Admin", $"api/users/{userId}", "Selected account", token, errors, ct) : default;
        var farmer = await Read("Farmer", "api/admin/summary", "Farmer totals", token, errors, ct);
        var officer = await Read("Officer", "api/admin/summary", "Officer totals", token, errors, ct);
        var supplier = await Read("Supplier", "api/admin/summary", "Supplier totals", token, errors, ct);
        return View(new AdminPage(summary, users.Rows(), regions.Rows(), logs.Rows(), selected,
            farmer, officer, supplier, role, region, pendingOnly, errors));
    }

    [HttpPost("users/{id:int}/status")]
    public Task<IActionResult> Status(int id, bool? isApproved, bool? isActive, CancellationToken ct) =>
        id > 0 && (isApproved.HasValue || isActive.HasValue)
            ? Change("Admin", $"api/users/{id}/status", HttpMethod.Patch, new { isApproved, isActive }, "Account status updated.", ct)
            : Task.FromResult<IActionResult>(BadRequest());

    [HttpPost("users/{id:int}/delete")]
    public Task<IActionResult> Delete(int id, bool confirm, CancellationToken ct) =>
        id > 0 && confirm
            ? Change("Admin", $"api/users/{id}", HttpMethod.Delete, null, "Account deleted.", ct)
            : Task.FromResult<IActionResult>(BadRequest());

    [HttpPost("regions")]
    public Task<IActionResult> CreateRegion(string name, string province, bool isActive, CancellationToken ct) =>
        Change("Admin", "api/regions", HttpMethod.Post, new { name, province, isActive }, "Region created.", ct);

    [HttpPost("regions/{id:int}")]
    public Task<IActionResult> UpdateRegion(int id, string name, string province, bool isActive, CancellationToken ct) =>
        Change("Admin", $"api/regions/{id}", HttpMethod.Put, new { name, province, isActive }, "Region updated.", ct);

    [HttpPost("users/{id:int}/officer-profile")]
    public async Task<IActionResult> ProvisionOfficer(int id, CancellationToken ct)
    {
        try
        {
            var token = await HttpContext.GetTokenAsync("access_token");
            var account = await api.Send("Admin", $"api/users/{id}", ct, token);
            var regions = await api.Send("Admin", "api/regions", ct);
            var regionId = RegionIdentity.ForAccount(account, regions);
            if (account.Text("role") != "Officer" || !account.Flag("isActive") || !account.Flag("isApproved") || regionId == Guid.Empty)
            { TempData["Error"] = "Approve an active officer with an active region before provisioning."; return LocalRedirect("/admin"); }
            return await Change("Officer", "api/v1/officers", HttpMethod.Post,
                new { userId = id, regionId, fullName = account.Text("fullName") }, "Officer profile created.", ct);
        }
        catch (Exception ex) when (Failure(ex, ct))
        { TempData["Error"] = Message(ex); return LocalRedirect("/admin"); }
    }

    private async Task<JsonElement> Read(string service, string path, string label, string? token, List<string> errors, CancellationToken ct)
    {
        try { return await api.Send(service, path, ct, token); }
        catch (Exception ex) when (Failure(ex, ct)) { errors.Add($"{label}: {Message(ex)}"); return default; }
    }

    private async Task<IActionResult> Change(string service, string path, HttpMethod method, object? body, string notice, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Check the submitted fields."; return LocalRedirect("/admin"); }
        try
        {
            var token = await HttpContext.GetTokenAsync("access_token");
            await api.Send(service, path, ct, token, method, body);
            TempData["Notice"] = notice;
        }
        catch (Exception ex) when (Failure(ex, ct)) { TempData["Error"] = Message(ex); }
        return LocalRedirect("/admin");
    }

    private static bool Failure(Exception ex, CancellationToken ct) => ex is HttpRequestException or JsonException ||
        ex is OperationCanceledException && !ct.IsCancellationRequested;
    private static string Message(Exception ex) => (ex as HttpRequestException)?.StatusCode switch
    {
        HttpStatusCode.BadRequest => "The API rejected the submitted fields or account action.",
        HttpStatusCode.Unauthorized => "Session expired or account is inactive. Sign in again.",
        HttpStatusCode.Forbidden => "This action is not permitted.",
        HttpStatusCode.NotFound => "Record or endpoint not found.",
        HttpStatusCode.Conflict => "The record already exists or conflicts with another record.",
        _ => "The service could not complete the request. Check its console."
    };
}
