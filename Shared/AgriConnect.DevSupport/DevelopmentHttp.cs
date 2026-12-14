using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Hosting;

namespace AgriConnect.DevSupport;

/// <summary>
/// Creates HTTP clients for service-to-service calls. In Development it accepts
/// the local ASP.NET Core HTTPS certificate, which may not be trusted on a fresh
/// machine. Only loopback destinations with a certificate issued for "localhost"
/// are allowed; everything else still uses normal certificate validation.
/// </summary>
public static class DevelopmentHttp
{
    public static HttpClientHandler CreateHandler(IHostEnvironment environment,
        bool allowAutoRedirect = false, bool useCookies = false)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = allowAutoRedirect,
            UseCookies = useCookies
        };

        if (environment.IsDevelopment())
        {
            handler.ServerCertificateCustomValidationCallback = (request, certificate, _, errors) =>
                errors == SslPolicyErrors.None ||
                (request?.RequestUri is { } uri && IsLoopback(uri) && IsLocalhostCertificate(certificate));
        }

        return handler;
    }

    private static bool IsLoopback(Uri uri) =>
        uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(uri.Host, out var address) && IPAddress.IsLoopback(address));

    private static bool IsLocalhostCertificate(X509Certificate2? certificate) =>
        certificate is not null &&
        string.Equals(certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false),
            "localhost", StringComparison.OrdinalIgnoreCase);
}
