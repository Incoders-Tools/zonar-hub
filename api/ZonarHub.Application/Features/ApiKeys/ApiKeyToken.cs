using System.Security.Cryptography;
using System.Text;

namespace ZonarHub.Application.Features.ApiKeys;

/// <summary>Scopes an organization API key can grant (T2).</summary>
public static class ApiKeyScopes
{
    /// <summary>Read the organization's tournaments and their matches.</summary>
    public const string TournamentsRead = "tournaments:read";

    /// <summary>Record match results.</summary>
    public const string ResultsWrite = "results:write";

    /// <summary>Every known scope.</summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { TournamentsRead, ResultsWrite };
}

/// <summary>A newly generated key: <see cref="Key"/> is shown once and never stored.</summary>
public sealed record GeneratedApiKey(string Prefix, string Key);

/// <summary>
/// Format, generation and verification of organization API keys: <c>zhk_&lt;prefix&gt;_&lt;secret&gt;</c>, where the
/// prefix is 12 and the secret 43 base62 characters drawn with a cryptographic random generator (the secret carries
/// about 256 bits). The store keeps only the lowercase hexadecimal SHA-256 of the full key: the key is high-entropy, so a
/// fast hash is enough, and a verification compares the hashes in constant time.
/// </summary>
public static class ApiKeyToken
{
    public const string Marker = "zhk";
    public const int PrefixLength = 12;
    public const int SecretLength = 43;

    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private static readonly int KeyLength = Marker.Length + 1 + PrefixLength + 1 + SecretLength;

    /// <summary>A new key with a random prefix and secret.</summary>
    public static GeneratedApiKey Generate()
    {
        var prefix = Random(PrefixLength);
        return new GeneratedApiKey(prefix, $"{Marker}_{prefix}_{Random(SecretLength)}");
    }

    /// <summary>
    /// Whether <paramref name="presented"/> has the exact key format; <paramref name="prefix"/> is its prefix then. No
    /// trimming: a key with surrounding text is malformed.
    /// </summary>
    public static bool TryGetPrefix(string? presented, out string prefix)
    {
        prefix = string.Empty;
        if (presented is null || presented.Length != KeyLength
            || !presented.StartsWith(Marker + "_", StringComparison.Ordinal)
            || presented[Marker.Length + 1 + PrefixLength] != '_')
            return false;

        var candidate = presented.Substring(Marker.Length + 1, PrefixLength);
        var secret = presented.AsSpan(KeyLength - SecretLength);
        if (!IsBase62(candidate) || !IsBase62(secret))
            return false;

        prefix = candidate;
        return true;
    }

    /// <summary>The value stored for <paramref name="key"/>: lowercase hexadecimal SHA-256 of its UTF-8 bytes.</summary>
    public static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>Whether <paramref name="presented"/> hashes to <paramref name="storedHash"/>, compared in constant time.</summary>
    public static bool Matches(string presented, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(presented)),
            Encoding.ASCII.GetBytes(storedHash));

    private static string Random(int length) => new(RandomNumberGenerator.GetItems<char>(Alphabet, length));

    private static bool IsBase62(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character))
                return false;
        }

        return true;
    }
}
