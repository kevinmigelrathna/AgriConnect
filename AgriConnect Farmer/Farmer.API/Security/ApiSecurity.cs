using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Farmer.API.Security;

public static class ApiSecurity
{
    public static void AddApiSecurity(this IServiceCollection services, IConfiguration config, IWebHostEnvironment environment)
    {
        var path = Path.Combine(environment.ContentRootPath, config["Jwt:PublicKeyPath"] ?? "Keys/admin-public.pem");
        RsaSecurityKey? key = null;
        if (File.Exists(path))
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(File.ReadAllText(path));
            key = new RsaSecurityKey(rsa.ExportParameters(false));
        }
        else if (!environment.IsDevelopment())
            throw new InvalidOperationException("The Admin JWT public key is required.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = config["Jwt:Issuer"], ValidAudience = config["Jwt:Audience"],
                    ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true,
                    IssuerSigningKey = key, ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    RoleClaimType = "role", NameClaimType = "sub", ClockSkew = TimeSpan.FromSeconds(30)
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (key is null || !Guid.TryParse(context.Principal?.FindFirst("sub")?.Value, out var id) ||
                            id == Guid.Empty || !context.Principal!.HasClaim("token_use", "user"))
                            context.Fail("Invalid user identity.");
                        return Task.CompletedTask;
                    }
                };
            }).AddScheme<AuthenticationSchemeOptions, PeerAuthenticationHandler>("Peer", _ => { });

        services.AddAuthorizationBuilder().AddPolicy("FromOfficer", policy =>
            policy.AddAuthenticationSchemes("Peer").RequireAuthenticatedUser());
    }
}

public sealed class PeerAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IConfiguration config)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps || !Request.Headers.TryGetValue("X-AgriConnect-Service-Key", out var header) ||
            header.Count != 1)
            return Task.FromResult(AuthenticateResult.NoResult());

        try
        {
            var expected = Convert.FromBase64String(config["ServiceAuthentication:OfficerToFarmerKey"] ?? "");
            var supplied = Convert.FromBase64String(header[0] ?? "");
            if (expected.Length == 32 && supplied.Length == 32 && CryptographicOperations.FixedTimeEquals(expected, supplied))
            {
                var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("service_name", "Officer.API")], Scheme.Name));
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(user, Scheme.Name)));
            }
        }
        catch (FormatException)
        {
            // A malformed credential is rejected the same way as a mismatched one.
        }
        return Task.FromResult(AuthenticateResult.Fail("Invalid service credential."));
    }
}