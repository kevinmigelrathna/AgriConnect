using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace AgriConnect.DevSupport;

/// <summary>
/// Supplies machine-local signing keys for local development so the services can
/// start without a setup script. Keys are generated once per Windows user and
/// stored outside the repository. This is never used outside Development.
/// </summary>
public static class DevelopmentSecrets
{
    private static readonly string[] Keys =
    [
        "Jwt:Key",
        "ServiceAuthentication:FarmerToOfficerKey",
        "ServiceAuthentication:OfficerToFarmerKey",
        "ServiceAuthentication:FarmerToSupplierKey"
    ];

    public static string KeyStorePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AgriConnect",
        "dev-keys.json");

    /// <summary>
    /// Adds any signing keys that are not already configured (environment variables
    /// or user secrets) from the per-user development key store.
    /// </summary>
    public static void AddDevelopmentSecrets(this ConfigurationManager configuration, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
            return;

        var missing = Keys.Where(key => string.IsNullOrWhiteSpace(configuration[key])).ToArray();
        if (missing.Length == 0)
            return;

        var values = DevelopmentKeyStore.GetOrCreate(missing);
        configuration.AddInMemoryCollection(values.Select(value =>
            new KeyValuePair<string, string?>(value.Key, value.Value)));
    }
}

internal static class DevelopmentKeyStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static IReadOnlyDictionary<string, string> GetOrCreate(IReadOnlyCollection<string> keys)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentSecrets.KeyStorePath)!);

        // Several services may start at once. The exclusive file share makes the
        // whole read/generate/write cycle atomic, and the losers simply read the
        // keys the winner has already written.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var stream = new FileStream(DevelopmentSecrets.KeyStorePath,
                    FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var stored = Read(stream);
                var changed = false;

                foreach (var key in keys)
                {
                    if (!string.IsNullOrWhiteSpace(stored.GetValueOrDefault(key)))
                        continue;

                    stored[key] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                    changed = true;
                }

                if (changed)
                {
                    stream.SetLength(0);
                    stream.Position = 0;
                    JsonSerializer.Serialize(stream, stored, JsonOptions);
                    stream.Flush(flushToDisk: true);
                }

                return keys.ToDictionary(key => key, key => stored[key]);
            }
            catch (IOException) when (attempt < 50)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static Dictionary<string, string> Read(FileStream stream)
    {
        if (stream.Length == 0)
            return new Dictionary<string, string>(StringComparer.Ordinal);

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            // A damaged development store is recreated rather than blocking startup.
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }
}
