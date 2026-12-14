using AgriConnect.DevSupport;
using AgriConnect.Web;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
foreach (var service in new[] { "Farmer", "Officer", "Supplier", "Admin" })
{
    if (!Uri.TryCreate(builder.Configuration[$"Services:{service}"], UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) ||
        !uri.AbsolutePath.EndsWith('/') || uri.Query.Length != 0 || uri.Fragment.Length != 0)
        throw new InvalidOperationException($"Configure an HTTPS base URL ending in a slash for {service}.");

    builder.Services.AddHttpClient(service, client =>
    {
        client.BaseAddress = uri;
        client.Timeout = TimeSpan.FromSeconds(service is "Farmer" or "Officer" ? 60 : 15);
    }).ConfigurePrimaryHttpMessageHandler(() => DevelopmentHttp.CreateHandler(builder.Environment))
        .RedactLoggedHeaders(["Authorization", "Cookie", "Set-Cookie"]);
}
builder.Services.AddScoped<ApiClient>();
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "__Host-AgriConnect.Web";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/denied";
    options.SlidingExpiration = false;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
});
builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<SessionStore>((options, store) => options.SessionStore = store);
builder.Services.AddAuthorization();

var app = builder.Build();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseExceptionHandler("/error");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
