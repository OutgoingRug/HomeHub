using System.Security.Cryptography;
using System.Text;

namespace HomeHub.Services;

public static class ApiKeyGenerator
{
    /// <summary>Náhodný klíč 32 bajtů zakódovaný jako hex (64 znaků).</summary>
    public static string Generate() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    /// <summary>
    /// SHA-256 hash klíče (64 hex znaků) – ten se ukládá do Agents.ApiKeyHash.
    /// Klíč je dlouhý náhodný řetězec, proto stačí rychlý hash (není to heslo).
    /// </summary>
    public static string Hash(string apiKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey.Trim()))).ToLowerInvariant();
}
