namespace SupplierService.Security;

public static class AccountCheck
{
    // AdminService /api/auth/me rejects suspended, unapproved and deleted accounts.
    // Fails closed: if AdminService cannot be reached, the request is refused.
    public static async Task<bool> IsActiveAsync(HttpContext context)
    {
        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        if (!Uri.TryCreate(config["ServiceUrls:AdminApi"], UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps) return false;

        using var client = context.RequestServices.GetRequiredService<IHttpClientFactory>().CreateClient("Accounts");
        client.Timeout = TimeSpan.FromSeconds(5);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, "api/auth/me"));
        request.Headers.TryAddWithoutValidation("Authorization", context.Request.Headers.Authorization.ToString());
        try
        {
            using var response = await client.SendAsync(request, context.RequestAborted);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }
}
