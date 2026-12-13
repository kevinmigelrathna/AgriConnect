using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using SupplierService.Data;

// 1. Create the WebApplication builder
var builder = WebApplication.CreateBuilder(args);

// 2. Register Controllers and built-in .NET 10 OpenAPI with JWT Bearer support for Scalar UI
builder.Services.AddControllers();
builder.Services.AddOpenApi(options =>
{
    // Add Bearer JWT security definition so Scalar UI displays an Authentication input box
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the JWT token obtained from AdminService (/api/auth/login)"
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });

        return Task.CompletedTask;
    });
});

// 3. Register SupplierDbContext using SQL Server LocalDB (Database-per-Service pattern)
builder.Services.AddDbContext<SupplierDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 4. Configure JWT Bearer Authentication to validate tokens issued by AdminService
var jwtKey = builder.Configuration["Jwt:Key"]!;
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
    });

// Register Authorization services for [Authorize] and role-based access control
builder.Services.AddAuthorization();

var app = builder.Build();

// 5. Configure HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    if (app.Configuration.GetValue<bool>("Database:Initialize"))
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SupplierDbContext>().Database.MigrateAsync();
    }
}

app.UseHttpsRedirection();

// IMPORTANT: UseAuthentication() must always come before UseAuthorization()
app.UseAuthentication(); // Reads and validates the incoming JWT Bearer token
app.UseAuthorization();  // Enforces [Authorize(Roles = "...")] rules on endpoints

app.MapControllers();

app.Run();