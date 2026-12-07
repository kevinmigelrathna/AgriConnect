using System.Net;
using System.Text.Json;

namespace Officer.API.Integrations;

public sealed class PeerClient(HttpClient http, IConfiguration config)
{
    public async Task<T?> ReadAsync<T>(string service, string path, CancellationToken ct, string? bearer = null) where T : class
    {
        var configuredUrl = config[$"ServiceUrls:{service}Api"];
        var key = config[$"ServiceAuthentication:OfficerTo{service}Key"];
        if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(url.UserInfo) || !url.AbsolutePath.EndsWith('/') ||
            !Uri.TryCreate(url, path, out var destination) || destination.Authority != url.Authority ||
            destination.Scheme != url.Scheme || !string.IsNullOrEmpty(destination.UserInfo) ||
            string.IsNullOrWhiteSpace(key))
            throw new HttpRequestException("The downstream service is not configured.");

        using var request = new HttpRequestMessage(HttpMethod.Get, destination);
        request.Headers.Add("X-AgriConnect-Service-Key", key);
        if (bearer is not null) request.Headers.Authorization = System.Net.Http.Headers.AuthenticationHeaderValue.Parse(bearer);
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
            ?? throw new JsonException("The downstream response was empty.");
    }
}