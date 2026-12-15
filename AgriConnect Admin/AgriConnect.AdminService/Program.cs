using System.Text;
using System.Security.Claims;
using AgriConnect.AdminService.Data;
using AgriConnect.AdminService.Models;
using AgriConnect.AdminService.Services;
using AgriConnect.DevSupport;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddDevelopmentSecrets(builder.Environment);

// 1. Register EF Core DbContext with SQL Server (Database-per-Service pattern)
builder.Services.AddDbContext<AdminDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Register JWT Token Generator service
builder.Services.AddScoped<JwtTokenService>();

// 3. Configure JWT Bearer Authentication (matches SupplierService signing settings)
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is missing. Set the Jwt__Key environment variable.");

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

// 5. Seed the default Administrator account and Development-only demo users
// (skipped during EF design-time migrations)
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

    // Demo credentials are deliberately limited to Development environments.
    // Re-seeding these reserved demo identities on startup makes fresh clones
    // immediately testable while keeping the operation idempotent.
    if (app.Environment.IsDevelopment())
    {
        var demoPassword = builder.Configuration["Bootstrap:DemoPassword"] ?? "AgriDemo@2026";
        var demoAccounts = new[]
        {
            new { FullName = "AgriConnect Demo Farmer", Email = "agri-demo-farmer@example.test", Role = "Farmer" },
            new { FullName = "AgriConnect Demo Officer", Email = "agri-demo-officer@example.test", Role = "Officer" },
            new { FullName = "AgriConnect Demo Supplier", Email = "agri-demo-supplier@example.test", Role = "Supplier" }
        };

        foreach (var demo in demoAccounts)
        {
            var user = db.Users.SingleOrDefault(u => u.Email == demo.Email);
            if (user is null)
            {
                user = new User { Email = demo.Email, CreatedAt = DateTime.UtcNow };
                db.Users.Add(user);
            }
            else if (!string.Equals(user.Role, demo.Role, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Reserved demo email {demo.Email} is already assigned to a different role.");
            }

            user.FullName = demo.FullName;
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(demoPassword);
            user.Role = demo.Role;
            user.Region = "Colombo";
            user.PhoneNumber = null;
            user.IsApproved = true;
            user.IsActive = true;
        }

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
