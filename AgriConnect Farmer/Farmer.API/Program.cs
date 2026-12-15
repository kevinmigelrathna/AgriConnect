using AgriConnect.DevSupport;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Farmer.API.Data;
using Farmer.API.Integrations;
using Farmer.API.Security;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddDevelopmentSecrets(builder.Environment);
builder.Services.AddControllers();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT"
    };
    document.Security ??= [];
    document.Security.Add(new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
    return Task.CompletedTask;
}));
builder.Services.AddDbContext<FarmerDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddApiSecurity(builder.Configuration, builder.Environment);
builder.Services.AddHttpClient<PeerClient>(client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => DevelopmentHttp.CreateHandler(builder.Environment))
    .RedactLoggedHeaders(["Authorization", "X-AgriConnect-Service-Key"]);

builder.Services.AddHttpClient<SupplierClient>(client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => DevelopmentHttp.CreateHandler(builder.Environment))
    .RedactLoggedHeaders(["Authorization", "X-AgriConnect-Service-Key"]);

var app = builder.Build();
app.UseExceptionHandler(error => error.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var status = exception switch
    {
        HttpRequestException or System.Text.Json.JsonException => 502,
        OperationCanceledException when !context.RequestAborted.IsCancellationRequested => 504,
        DbUpdateConcurrencyException => 409,
        DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } } => 409,
        _ => 500
    };
    await Results.Problem(statusCode: status).ExecuteAsync(context);
}));
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
    if (app.Configuration.GetValue<bool>("Database:Initialize"))
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FarmerDbContext>().Database.EnsureCreatedAsync();
    }
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.Run();