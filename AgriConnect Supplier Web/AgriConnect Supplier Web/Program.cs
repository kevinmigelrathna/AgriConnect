using AgriConnect.SupplierWeb.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Add MVC Controllers with Views
builder.Services.AddControllersWithViews();

// 2. Enable Session to securely store the authenticated Supplier's JWT token and profile details
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// 3. Register IHttpContextAccessor so SupplierApiService can read the JWT token from Session
builder.Services.AddHttpContextAccessor();

// 4. Register typed HttpClient for communicating with SupplierService REST API
builder.Services.AddHttpClient<SupplierApiService>(client =>
{
    var baseUrl = builder.Configuration["ApiSettings:SupplierServiceBaseUrl"]!;
    client.BaseAddress = new Uri(baseUrl);
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();
    // Allow localhost self-signed HTTPS dev certificate during local development
    if (builder.Environment.IsDevelopment())
    {
        handler.ServerCertificateCustomValidationCallback =
            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    }
    return handler;
});

// 5. Register typed HttpClient for communicating with AdminService (Central Auth & Regions API)
builder.Services.AddHttpClient<AdminAuthService>(client =>
{
    var adminUrl = builder.Configuration["ApiSettings:AdminServiceBaseUrl"] ?? "https://localhost:7289/";
    client.BaseAddress = new Uri(adminUrl);
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();
    // Allow localhost self-signed HTTPS dev certificate during local development
    if (builder.Environment.IsDevelopment())
    {
        handler.ServerCertificateCustomValidationCallback =
            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    }
    return handler;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Enable Session middleware before Authorization and endpoint routing
app.UseSession();
app.UseAuthorization();

app.MapStaticAssets();

// Set Dashboard/Index as the default route (redirects to Account/Login if not signed in)
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();