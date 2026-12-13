using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AgriConnect.Web.Controllers;

[Route("account")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountController(ApiClient api, IConfiguration config) : Controller
{
    [HttpGet("login")]
    public IActionResult Login() => User.Identity?.IsAuthenticated == true ? Redirect("/workspace") : View();

    [HttpPost("login")]
    public async Task<IActionResult> Login(string? email, string? password, CancellationToken ct)
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect("/workspace");
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || string.IsNullOrWhiteSpace(password) || password.Length > 256)
            return Failed("Enter your email address and password.");
        try
        {
            var login = await api.Send("Admin", config["Integration:AdminLoginPath"]!, ct,
                method: HttpMethod.Post, body: new { Email = email.Trim(), Password = password });
            var token = login.Text("token");
            if (string.IsNullOrWhiteSpace(token) || !DateTimeOffset.TryParse(login.Text("expiresAt"), out var expiry) ||
                expiry <= DateTimeOffset.UtcNow)
                return Failed("The sign-in service returned an invalid session.");
            var account = await api.Send("Admin", config["Integration:AdminMePath"]!, ct, token);
            var role = account.Text("role");
            if (!account.Flag("isActive") || !account.Flag("isApproved") || !ValidUserId(account.Text("id")))
                return Failed("An active Farmer, Officer, or Admin account is required.");

            if (role == "Supplier") return Redirect(config["Integration:SupplierPortalUrl"]!);
            if (role is not ("Farmer" or "Officer" or "Admin")) return Failed("This role cannot access the main workspace.");

            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, account.Text("id")),
                new Claim(ClaimTypes.Name, account.Text("fullName")),
                new Claim(ClaimTypes.Role, role)
            ], CookieAuthenticationDefaults.AuthenticationScheme);
            var maxExpiry = DateTimeOffset.UtcNow.AddMinutes(30);
            var properties = new AuthenticationProperties { ExpiresUtc = expiry < maxExpiry ? expiry : maxExpiry };
            properties.StoreTokens([new AuthenticationToken { Name = "access_token", Value = token }]);
            await HttpContext.SignInAsync(new ClaimsPrincipal(identity), properties);
            return Redirect("/workspace");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        { return Failed("Sign-in failed. Check your credentials and account access."); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        { return Failed("The Admin sign-in service is currently unavailable."); }
    }

    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/");
    }

    [HttpGet("denied")]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        return Failed("Your account does not have access to that workspace.");
    }

    private static bool ValidUserId(string value) => (Guid.TryParse(value, out var id) && id != Guid.Empty) ||
        (int.TryParse(value, out var number) && number > 0);

    private IActionResult Failed(string error)
    {
        ViewData["Error"] = error;
        return View("Login");
    }
}