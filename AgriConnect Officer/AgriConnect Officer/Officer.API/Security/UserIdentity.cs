namespace Officer.API.Security;

public static class UserIdentity
{
    public static bool TryNormalize(string? value, out Guid id)
    {
        if (Guid.TryParse(value, out id) && id != Guid.Empty) return true;
        if (int.TryParse(value, out var number) && number > 0)
        {
            id = Guid.Parse($"a91c0001-0000-4000-8000-{number:x12}");
            return true;
        }
        id = Guid.Empty;
        return false;
    }
}
