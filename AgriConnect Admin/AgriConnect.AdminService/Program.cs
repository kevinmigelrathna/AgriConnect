using System.Text;
using System.Security.Claims;
using AgriConnect.AdminService.Data;
using AgriConnect.AdminService.Models;
using AgriConnect.AdminService.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Register EF Core DbContext with SQL Server (Database-per-Service pattern)
builder.Services.AddDbContext<AdminDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Register JWT Token Generator service
builder.Services.AddScoped<JwtTokenService>();

// 3. Configure JWT Bearer Authentication (matches SupplierService signing settings)
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT Key is missing in appsettings.json");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                if (!int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
                { context.Fail("Invalid account."); return; }
                var db = context.HttpContext.RequestServices.GetRequiredService<AdminDbContext>();
                if (!await db.Users.AnyAsync(u => u.Id == id && u.IsActive && u.IsApproved, context.HttpContext.RequestAborted))
                    context.Fail("Account is no longer active or approved.");
            }
        };
    });

builder.Services.AddAuthorization();

// 4. Enable CORS so AgriConnect web clients can communicate with AdminService
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAgriClients", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// 5. Seed the default Administrator account on runtime startup (skipped during EF design-time migrations)
if (!EF.IsDesignTime)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
    db.Database.Migrate();

    if (!db.Users.Any(u => u.Role == "Admin"))
    {
        var initialPassword = builder.Configuration["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(initialPassword))
        {
            if (!app.Environment.IsDevelopment())
                throw new InvalidOperationException("Set Bootstrap:AdminPassword to initialize the first administrator.");
            initialPassword = "Admin@123"; // Existing local development login only.
        }
        db.Users.Add(new User
        {
            FullName = "System Administrator",
            Email = "admin@agriconnect.lk",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(initialPassword),
            Role = "Admin",
            Region = "Colombo",
            PhoneNumber = "0112345678",
            IsApproved = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        db.SaveChanges();
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseCors("AllowAgriClients");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();