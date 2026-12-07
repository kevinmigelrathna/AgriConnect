using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.Web.Controllers;

[Authorize(Roles = "Farmer,Officer,Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("workspace")]
public sealed class WorkspaceController(ApiClient api, IConfiguration config) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var token = await HttpContext.GetTokenAsync("access_token");
        var errors = new List<string>();
        var role = User.IsInRole("Farmer") ? "Farmer" : User.IsInRole("Officer") ? "Officer" : "Admin";
        var service = role;
        var profile = role == "Admin" ? default : await Read(service, $"api/v1/{role.ToLowerInvariant()}s/me", "Profile", errors, token, ct);
        if (role != "Admin" && profile.ValueKind != JsonValueKind.Object)
            return View(new Workspace(role, default, [], [], [], [], errors.Count == 0, errors));

        var summary = await Read(service, role == "Admin" ? Setting("AdminDashboardPath") : "api/v1/dashboard",
            "Dashboard", errors, token, ct);
        if (role == "Admin")
        {
            var users = await Read(service, Setting("AdminUsersPath"), "Accounts", errors, token, ct);
            return View(new Workspace(role, summary, [], users.Rows(), [], [], false, errors));
        }

        var requests = await Read(service, "api/v1/requests", "Supply requests", errors, token, ct);
        var records = await Read(service, role == "Farmer" ? "api/v1/orders" : "api/v1/verifications",
            role == "Farmer" ? "Orders" : "Verifications", errors, token, ct);
        var advice = await Read(service, "api/v1/recommendations", "Recommendations", errors, token, ct);
        var crops = role == "Farmer" ? await Read(service, "api/v1/crops/mine", "Crop listings", errors, token, ct) : default;
        return View(new Workspace(role, summary, requests.Rows(), records.Rows(), advice.Rows(), crops.Rows(), false, errors));
    }

    [Authorize(Roles = "Farmer"), HttpGet("requests/{id:guid}")]
    public async Task<IActionResult> RequestDetail(Guid id, CancellationToken ct)
    {
        var token = await HttpContext.GetTokenAsync("access_token");
        var errors = new List<string>();
        var path = $"api/v1/requests/{id:D}";
        var record = await Read("Farmer", path, "Request", errors, token, ct);
        if (record.ValueKind != JsonValueKind.Object) return DetailFailure(errors);
        var status = record.Text("status");
        var officers = status == "PendingQuotations" ? await Read("Farmer", path + "/regional-officers", "Regional officers", errors, token, ct) : default;
        var quotes = status == "Approved" ? await Read("Farmer", path + "/approved-quotations", "Approved quotations", errors, token, ct)
            : status == "PendingQuotations" ? await Read("Farmer", path + "/quotations", "Supplier quotations", errors, token, ct) : default;
        var pending = status == "ConfirmingOrder" ? await Read("Farmer", path + "/pending-order", "Pending order", errors, token, ct) : default;
        var deliveries = status == "Ordered" ? await Read("Farmer", path + "/deliveries", "Supplier deliveries", errors, token, ct) : default;
        var decision = status is "Approved" or "Rejected" or "Ordered" or "ConfirmingOrder"
            ? await Read("Farmer", path + "/verification-result", "Officer decision", errors, token, ct) : default;
        return View("Detail", new Detail("Farmer", record, officers.Rows(), quotes.Rows(), errors.FirstOrDefault(), decision, pending, deliveries.Rows()));
    }

    [Authorize(Roles = "Officer"), HttpGet("verifications/{id:guid}")]
    public async Task<IActionResult> Verification(Guid id, CancellationToken ct)
    {
        var token = await HttpContext.GetTokenAsync("access_token");
        var errors = new List<string>();
        var path = $"api/v1/verifications/{id:D}";
        var record = await Read("Officer", path, "Verification", errors, token, ct);
        if (record.ValueKind != JsonValueKind.Object) return DetailFailure(errors);
        var quotes = record.Text("status") == "Pending"
            ? await Read("Officer", path + "/quotations", "Supplier quotations", errors, token, ct) : default;
        var request = await Read("Officer", $"api/v1/requests/{record.Id("requestId"):D}", "Assigned request", errors, token, ct);
        return View("Detail", new Detail("Officer", record, [], quotes.Rows(), errors.FirstOrDefault(), request));
    }

    [Authorize(Roles = "Farmer"), HttpPost("register")]
    public Task<IActionResult> Register(string fullName, Guid regionId, CancellationToken ct) =>
        Change("Farmer", "api/v1/farmers/register", new { fullName, regionId }, "/workspace", "Farmer profile created.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("requests")]
    public Task<IActionResult> CreateRequest(string itemName, decimal quantity, string unit,
        string deliveryLocation, DateOnly preferredDate, string? description, CancellationToken ct) =>
        Change("Farmer", "api/v1/requests", new { itemName, quantity, unit, deliveryLocation, preferredDate, description },
            "/workspace", "Supply request saved. Check its notification status.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("requests/{id:guid}/notify-suppliers")]
    public Task<IActionResult> NotifySuppliers(Guid id, CancellationToken ct) =>
        Change("Farmer", $"api/v1/requests/{id:D}/notify-suppliers", null,
            $"/workspace/requests/{id:D}", "Supplier notification sent.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("requests/{id:guid}/submit")]
    public Task<IActionResult> Submit(Guid id, Guid officerId, int version, CancellationToken ct) =>
        Change("Farmer", $"api/v1/requests/{id:D}/submit-verification", new { officerId, version },
            $"/workspace/requests/{id:D}", "Request sent for verification.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("requests/{id:guid}/result")]
    public Task<IActionResult> Result(Guid id, CancellationToken ct) =>
        Change("Farmer", $"api/v1/requests/{id:D}/verification-result", null,
            $"/workspace/requests/{id:D}", "Decision retrieved.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("requests/{id:guid}/order")]
    public Task<IActionResult> Order(Guid id, Guid quotationId, CancellationToken ct) =>
        Change("Farmer", $"api/v1/requests/{id:D}/order", new { quotationId },
            $"/workspace/requests/{id:D}", "Order confirmed with supplier.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("crops")]
    public Task<IActionResult> PublishCrop(string cropName, string category, string location, string publicContact,
        decimal quantity, string unit, decimal pricePerUnit, CancellationToken ct) =>
        Change("Farmer", "api/v1/crops", new { cropName, category, location, publicContact, quantity, unit, pricePerUnit },
            "/workspace", "Crop published.", ct);

    [Authorize(Roles = "Farmer"), HttpPost("crops/{id:guid}/sold")]
    public Task<IActionResult> Sold(Guid id, CancellationToken ct) =>
        Change("Farmer", $"api/v1/crops/{id:D}/sold", null, "/workspace", "Crop marked as sold.", ct, HttpMethod.Patch);

    [Authorize(Roles = "Officer"), HttpPost("verifications")]
    public Task<IActionResult> Start(Guid requestId, int requestVersion, CancellationToken ct) =>
        Change("Officer", "api/v1/verifications", new { requestId, requestVersion }, "/workspace",
            "Verification opened.", ct, destination: data => data.Id() == Guid.Empty ? "/workspace" : $"/workspace/verifications/{data.Id():D}");

    [Authorize(Roles = "Officer"), HttpPost("verifications/{id:guid}/compliance")]
    public Task<IActionResult> Compliance(Guid id, bool? productSuitable, bool? quantitySuitable, bool? standardsMet,
        string notes, CancellationToken ct) =>
        Change("Officer", $"api/v1/verifications/{id:D}/compliance", new { productSuitable, quantitySuitable, standardsMet, notes },
            $"/workspace/verifications/{id:D}", "Compliance checks saved.", ct, HttpMethod.Put);

    [Authorize(Roles = "Officer"), HttpPost("verifications/{id:guid}/assessments/{quoteId:guid}")]
    public Task<IActionResult> Assess(Guid id, Guid quoteId, int quotationVersion, bool? eligible, string remarks, CancellationToken ct) =>
        Change("Officer", $"api/v1/verifications/{id:D}/assessments/{quoteId:D}", new { quotationVersion, eligible, remarks },
            $"/workspace/verifications/{id:D}", "Quotation assessment saved.", ct, HttpMethod.Put);

    [Authorize(Roles = "Officer"), HttpPost("verifications/{id:guid}/decision")]
    public Task<IActionResult> Decide(Guid id, string decision, string remarks, CancellationToken ct) =>
        decision is "approve" or "reject"
            ? Change("Officer", $"api/v1/verifications/{id:D}/{decision}", new { remarks },
                $"/workspace/verifications/{id:D}", "Decision recorded.", ct)
            : Task.FromResult<IActionResult>(BadRequest());

    [Authorize(Roles = "Officer"), HttpPost("recommendations")]
    public Task<IActionResult> PublishAdvice(Guid verificationId, string title, string advice, CancellationToken ct) =>
        Change("Officer", "api/v1/recommendations", new { verificationId, title, advice },
            $"/workspace/verifications/{verificationId:D}", "Recommendation published.", ct);

    [Authorize(Roles = "Officer"), HttpPost("recommendations/{id:guid}/withdraw")]
    public Task<IActionResult> Withdraw(Guid id, CancellationToken ct) =>
        Change("Officer", $"api/v1/recommendations/{id:D}/withdraw", null, "/workspace", "Recommendation withdrawn.", ct);

    [Authorize(Roles = "Admin"), HttpPost("users/{id:guid}/status")]
    public Task<IActionResult> UserStatus(Guid id, bool? isActive, CancellationToken ct) =>
        isActive.HasValue ? Change("Admin", $"{Setting("AdminUsersPath").TrimEnd('/')}/{id:D}/status",
            new { isActive }, "/workspace", "Account status updated.", ct, HttpMethod.Patch)
            : Task.FromResult<IActionResult>(BadRequest());

    private string Setting(string name) => config[$"Integration:{name}"]!;

    private IActionResult DetailFailure(List<string> errors)
    {
        Response.StatusCode = errors.Count == 0 ? 404 : 503;
        ViewData["Message"] = errors.FirstOrDefault() ?? "The record could not be found.";
        return View("~/Views/Marketplace/Error.cshtml");
    }

    private async Task<JsonElement> Read(string service, string path, string label, List<string> errors,
        string? token, CancellationToken ct)
    {
        try { return await api.Send(service, path, ct, token); }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            if (label != "Profile" && label is not ("Request" or "Verification"))
                errors.Add($"{label} endpoint is unavailable.");
        }
        catch (Exception ex) when (IsServiceFailure(ex, ct))
        { errors.Add($"{label} could not be loaded. {Message(ex)}"); }
        return default;
    }

    private async Task<IActionResult> Change(string service, string path, object? body, string back,
        string notice, CancellationToken ct, HttpMethod? method = null, Func<JsonElement, string>? destination = null)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Check the submitted fields and try again.";
            return LocalRedirect(back);
        }
        try
        {
            var token = await HttpContext.GetTokenAsync("access_token");
            var result = await api.Send(service, path, ct, token, method ?? HttpMethod.Post, body);
            TempData["Notice"] = notice;
            return LocalRedirect(destination?.Invoke(result) ?? back);
        }
        catch (Exception ex) when (IsServiceFailure(ex, ct))
        {
            TempData["Error"] = Message(ex);
            return LocalRedirect(back);
        }
    }

    private static bool IsServiceFailure(Exception ex, CancellationToken ct) => ex is HttpRequestException or JsonException ||
        ex is OperationCanceledException && !ct.IsCancellationRequested;

    private static string Message(Exception ex) => (ex as HttpRequestException)?.StatusCode switch
    {
        HttpStatusCode.BadRequest => "The API rejected the submitted fields.",
        HttpStatusCode.Unauthorized => "Your session has expired. Sign in again.",
        HttpStatusCode.Forbidden => "Your account cannot access this operation.",
        HttpStatusCode.NotFound => "The record or endpoint could not be found.",
        HttpStatusCode.Conflict => "The current workflow state does not allow this action. Check the request and quotations.",
        _ => "The service is temporarily unavailable. Try again."
    };
}