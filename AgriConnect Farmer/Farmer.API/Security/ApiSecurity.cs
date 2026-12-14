using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using AgriConnect.DevSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Farmer.API.Security;

public static class ApiSecurity
{
    public static void AddApiSecurity(this IServiceCollection services, IConfiguration config, IWebHostEnvironment environment)
    {
        var secret = config["Jwt:Key"];
        SymmetricSecurityKey? key = !string.IsNullOrWhiteSpace(secret) && System.Text.Encoding.UTF8.GetByteCount(secret) >= 32
            ? new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(secret)) : null;
        if (key is null)
            throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 bytes. Set the Jwt__Key environment variable.");

        services.AddHttpClient("Accounts")
            .ConfigurePrimaryHttpMessageHandler(() => DevelopmentHttp.CreateHandler(environment));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = config["Jwt:Issuer"], ValidAudience = config["Jwt:Audience"],
                    ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true,
                    IssuerSigningKey = key, ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RoleClaimType = "role", NameClaimType = "sub", ClockSkew = TimeSpan.FromSeconds(30)
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var identity = context.Principal?.Identity as ClaimsIdentity;
                        var subject = identity?.FindFirst("sub") ?? identity?.FindFirst(ClaimTypes.NameIdentifier);
                        if (identity is null || !UserIdentity.TryNormalize(subject?.Value, out var id) ||
                            (identity.FindFirst("token_use") is { } use && use.Value != "user"))
                        {
                            context.Fail("Invalid user identity.");
                            return;
                        }
                        if (!await AccountCheck.IsActiveAsync(context.HttpContext))
                        {
                            context.Fail("Account is no longer active or approved.");
                            return;
                        }
                        foreach (var claim in identity.FindAll("sub").ToArray()) identity.RemoveClaim(claim);
                        identity.AddClaim(new Claim("sub", id.ToString("D")));
                        foreach (var role in identity.FindAll(ClaimTypes.Role).ToArray())
                            if (!identity.HasClaim("role", role.Value)) identity.AddClaim(new Claim("role", role.Value));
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