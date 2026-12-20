using System.Security.Cryptography;
using System.Text;
using BCrypt.Net;

namespace ChatSystem.Shared.Helpers;

public static class PasswordHasher
{
    /// <summary>Client-side pre-hash kept for compatibility with the TCP authentication protocol.</summary>
    public static string Sha256Hex(string input)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool IsValidClientHash(string? s)
        => s is { Length: 64 } && s.All(Uri.IsHexDigit);

    public static bool IsValidHash(string? s) => IsValidClientHash(s);

    public static string Hash(string clientHash)
        => BCrypt.Net.BCrypt.HashPassword(clientHash, workFactor: 12);

    public static bool Verify(string storedHash, string clientHash)
    {
        string normalized = storedHash.Trim();
        if (normalized.StartsWith("$2", StringComparison.Ordinal))
        {
            try { return BCrypt.Net.BCrypt.Verify(clientHash, normalized); }
            catch (SaltParseException) { return false; }
        }

        return IsValidClientHash(normalized)
            && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(normalized.ToLowerInvariant()),
                Encoding.UTF8.GetBytes(clientHash.ToLowerInvariant()));
    }

    public static bool NeedsRehash(string storedHash)
        => !storedHash.Trim().StartsWith("$2", StringComparison.Ordinal);
}