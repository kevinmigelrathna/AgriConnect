using System.Security.Claims;
using System.Security.Cryptography;

namespace SupplierService.Security;

public static class Caller
{
    // AdminService puts the numeric account ID in the NameIdentifier claim.
    public static int Id(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    // Suppliers may only touch their own records. Admins may touch any.
    public static bool CanManage(this ClaimsPrincipal user, int supplierId) =>
        user.IsInRole("Admin") || (user.IsInRole("Supplier") && user.Id() == supplierId);

    // Proves a request came from Farmer.API, which checks the officer's decision first.
    public static bool IsFromFarmerApi(this HttpRequest request, IConfiguration config)
    {
        try
        {
            var expected = Convert.FromBase64String(config["ServiceAuthentication:FarmerToSupplierKey"] ?? "");
            var supplied = Convert.FromBase64String(request.Headers["X-AgriConnect-Service-Key"].ToString());
            return expected.Length == 32 && CryptographicOperations.FixedTimeEquals(expected, supplied);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
