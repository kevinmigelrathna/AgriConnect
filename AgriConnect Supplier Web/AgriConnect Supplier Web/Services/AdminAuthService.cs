using System.Net.Http.Json;
using System.Text.Json;
using AgriConnect.SupplierWeb.Models;

namespace AgriConnect.SupplierWeb.Services
{
    /// <summary>
    /// Typed HttpClient service communicating with AdminService (Central Identity API)
    /// for real JWT login, supplier self-registration, and active region lookups.
    /// </summary>
    public class AdminAuthService
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public AdminAuthService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        /// <summary>
        /// Authenticates a supplier against AdminService and enforces Supplier role access.
        /// </summary>
        public async Task<(AuthApiResponseDto? Data, string? ErrorMessage)> LoginAsync(string email, string password)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/login", new
                {
                    Email = email,
                    Password = password
                });

                if (!response.IsSuccessStatusCode)
                {
                    var err = await ExtractErrorMessageAsync(response, "Invalid email or password.");
                    return (null, err);
                }

                var authData = await response.Content.ReadFromJsonAsync<AuthApiResponseDto>(JsonOptions);
                if (authData == null || string.IsNullOrWhiteSpace(authData.Token))
                {
                    return (null, "Authentication server returned an empty response.");
                }

                // Restrict this standalone portal strictly to Supplier role accounts
                if (!authData.User.Role.Equals("Supplier", StringComparison.OrdinalIgnoreCase))
                {
                    return (null, $"Access denied. This portal is only for Suppliers (your role is '{authData.User.Role}').");
                }

                return (authData, null);
            }
            catch (HttpRequestException)
            {
                return (null, "Cannot reach AdminService. Please ensure AdminService (https://localhost:7289) is running.");
            }
        }

        /// <summary>
        /// Registers a new Supplier account (starts in pending Admin approval state).
        /// </summary>
        public async Task<(bool Success, string? ErrorMessage)> RegisterSupplierAsync(SupplierRegisterViewModel model)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/auth/register", new
                {
                    FullName = model.FullName,
                    Email = model.Email,
                    Password = model.Password,
                    Role = "Supplier",
                    Region = model.Region,
                    PhoneNumber = model.PhoneNumber
                });

                if (!response.IsSuccessStatusCode)
                {
                    var err = await ExtractErrorMessageAsync(response, "Registration failed. Please check your details.");
                    return (false, err);
                }

                return (true, null);
            }
            catch (HttpRequestException)
            {
                return (false, "Cannot reach AdminService. Please ensure AdminService (https://localhost:7289) is running.");
            }
        }

        /// <summary>
        /// Loads active operating districts from AdminService for the registration dropdown.
        /// </summary>
        public async Task<List<string>> GetActiveRegionsAsync()
        {
            try
            {
                var regions = await _httpClient.GetFromJsonAsync<List<RegionItemDto>>("api/regions", JsonOptions);
                if (regions != null && regions.Any())
                {
                    return regions.Select(r => r.Name).ToList();
                }
            }
            catch
            {
                // Fall back to default Sri Lankan districts if AdminService is temporarily unreachable
            }

            return new List<string>
            {
                "Anuradhapura", "Polonnaruwa", "Kandy", "Matale", "Nuwara Eliya",
                "Kurunegala", "Hambantota", "Badulla", "Gampaha", "Colombo"
            };
        }

        private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response, string fallback)
        {
            try
            {
                var errorObj = await response.Content.ReadFromJsonAsync<ApiErrorResponseDto>(JsonOptions);
                if (!string.IsNullOrWhiteSpace(errorObj?.Message))
                    return errorObj.Message;
            }
            catch
            {
                // Ignore JSON parse failures and use fallback
            }
            return fallback;
        }
    }
}