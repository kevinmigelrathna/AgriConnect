using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AgriConnect.SupplierWeb.Models;
using Microsoft.IdentityModel.Tokens;

namespace AgriConnect.SupplierWeb.Services
{
    // Centralized HTTP client service for calling SupplierService REST endpoints with JWT authentication
    public class SupplierApiService
    {
        private readonly HttpClient _httpClient;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IConfiguration _configuration;
        private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

        public SupplierApiService(
            HttpClient httpClient,
            IHttpContextAccessor httpContextAccessor,
            IConfiguration configuration)
        {
            _httpClient = httpClient;
            _httpContextAccessor = httpContextAccessor;
            _configuration = configuration;
        }

        // Attaches the logged-in Supplier's JWT Bearer token from Session to outgoing API requests
        private void AttachBearerToken()
        {
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JwtToken");
            _httpClient.DefaultRequestHeaders.Authorization = !string.IsNullOrEmpty(token)
                ? new AuthenticationHeaderValue("Bearer", token)
                : null;
        }

        // Generates a valid Supplier JWT token locally for testing until AdminService (/api/auth/login) is deployed
        public string GenerateDevSupplierJwtToken(SupplierLoginViewModel model)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, model.SupplierId.ToString()),
                new Claim(ClaimTypes.Name, model.SupplierName),
                new Claim(ClaimTypes.Email, model.Email),
                new Claim(ClaimTypes.Role, "Supplier"), // Enforces Supplier-only portal role
                new Claim("region", model.Region)
            };

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddHours(4),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        // ---------------- INVENTORY ENDPOINTS ----------------

        public async Task<List<InventoryItemDto>> GetInventoryAsync(int? supplierId = null, string? region = null)
        {
            AttachBearerToken();
            var query = new List<string>();
            if (supplierId.HasValue) query.Add($"supplierId={supplierId.Value}");
            if (!string.IsNullOrWhiteSpace(region)) query.Add($"region={Uri.EscapeDataString(region)}");

            var url = "api/inventory" + (query.Count > 0 ? "?" + string.Join("&", query) : "");
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<List<InventoryItemDto>>(_jsonOptions) ?? [];
        }

        public async Task<InventoryItemDto?> GetInventoryItemByIdAsync(int id)
        {
            AttachBearerToken();
            var response = await _httpClient.GetAsync($"api/inventory/{id}");
            if (!response.IsSuccessStatusCode) return null;
            return await response.Content.ReadFromJsonAsync<InventoryItemDto>(_jsonOptions);
        }

        public async Task<ApiResult<InventoryItemDto>> CreateInventoryItemAsync(InventoryItemDto item)
        {
            AttachBearerToken();
            var response = await _httpClient.PostAsJsonAsync("api/inventory", item);
            return await ParseResponseAsync<InventoryItemDto>(response);
        }

        public async Task<ApiResult<InventoryItemDto>> UpdateInventoryItemAsync(int id, InventoryItemDto item)
        {
            AttachBearerToken();
            var response = await _httpClient.PutAsJsonAsync($"api/inventory/{id}", item);
            return await ParseResponseAsync<InventoryItemDto>(response);
        }

        public async Task<ApiResult<object>> DeleteInventoryItemAsync(int id)
        {
            AttachBearerToken();
            var response = await _httpClient.DeleteAsync($"api/inventory/{id}");
            return await ParseResponseAsync<object>(response);
        }

        // ---------------- QUOTATION ENDPOINTS ----------------

        public async Task<List<QuotationDto>> GetQuotationsAsync(int? supplierId = null)
        {
            AttachBearerToken();
            var url = supplierId.HasValue ? $"api/quotations?supplierId={supplierId.Value}" : "api/quotations";
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<List<QuotationDto>>(_jsonOptions) ?? [];
        }

        public async Task<ApiResult<QuotationDto>> CreateQuotationAsync(QuotationDto quotation)
        {
            AttachBearerToken();
            var response = await _httpClient.PostAsJsonAsync("api/quotations", quotation);
            return await ParseResponseAsync<QuotationDto>(response);
        }

        // ---------------- DELIVERY ENDPOINTS ----------------

        public async Task<List<DeliveryDto>> GetDeliveriesAsync(int? supplierId = null)
        {
            AttachBearerToken();
            var url = supplierId.HasValue ? $"api/deliveries?supplierId={supplierId.Value}" : "api/deliveries";
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<List<DeliveryDto>>(_jsonOptions) ?? [];
        }

        public async Task<ApiResult<DeliveryDto>> CreateDeliveryAsync(DeliveryDto delivery)
        {
            AttachBearerToken();
            var response = await _httpClient.PostAsJsonAsync("api/deliveries", delivery);
            return await ParseResponseAsync<DeliveryDto>(response);
        }

        public async Task<ApiResult<DeliveryDto>> UpdateDeliveryStatusAsync(int id, string status)
        {
            AttachBearerToken();
            var response = await _httpClient.PatchAsJsonAsync($"api/deliveries/{id}/status", new { Status = status });
            return await ParseResponseAsync<DeliveryDto>(response);
        }

        // ---------------- REGIONAL NOTIFICATION ENDPOINTS ----------------

        public async Task<List<RegionalNotificationDto>> GetNotificationsAsync(string? region = null, bool? unreadOnly = null)
        {
            AttachBearerToken();
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(region)) query.Add($"region={Uri.EscapeDataString(region)}");
            if (unreadOnly == true) query.Add("unreadOnly=true");

            var url = "api/notifications" + (query.Count > 0 ? "?" + string.Join("&", query) : "");
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode) return [];
            return await response.Content.ReadFromJsonAsync<List<RegionalNotificationDto>>(_jsonOptions) ?? [];
        }

        public async Task<ApiResult<RegionalNotificationDto>> MarkNotificationAsReadAsync(int id)
        {
            AttachBearerToken();
            var response = await _httpClient.PatchAsync($"api/notifications/{id}/read", null);
            return await ParseResponseAsync<RegionalNotificationDto>(response);
        }

        // Helper method to parse API success/error responses cleanly
        private static async Task<ApiResult<T>> ParseResponseAsync<T>(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                T? data = default;
                if (!string.IsNullOrWhiteSpace(content))
                {
                    try { data = JsonSerializer.Deserialize<T>(content, _jsonOptions); } catch { }
                }
                return new ApiResult<T> { Success = true, Data = data };
            }

            var errorBody = await response.Content.ReadAsStringAsync();
            return new ApiResult<T>
            {
                Success = false,
                ErrorMessage = $"API Error ({(int)response.StatusCode}): {errorBody}"
            };
        }
    }
}