using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using SmartLunch.Models;

namespace SmartLunch.Services;

/// <summary>
/// Service explicite de hachage des mots de passe utilisant PBKDF2-HMAC-SHA512
/// avec sel cryptographique aléatoire et comparaison en temps constant.
/// Compatible avec les anciens hachages ASP.NET Core Identity (mise à niveau automatique).
/// </summary>
public class SmartLunchPasswordHasher : IPasswordHasher<ApplicationUser>
{
    private const string AlgorithmId = "PBKDF2-SHA512";
    private const string FormatVersion = "v=1";
    private const int SaltSize = 16;          // 128 bits
    private const int HashSize = 32;          // 256 bits
    private const int DefaultIterations = 210_000;

    private readonly PasswordHasher<ApplicationUser> _legacyIdentityHasher = new();

    public string HashPassword(ApplicationUser user, string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            DefaultIterations,
            HashAlgorithmName.SHA512,
            HashSize);

        return $"${AlgorithmId}${FormatVersion}$i={DefaultIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public PasswordVerificationResult VerifyHashedPassword(
        ApplicationUser user,
        string hashedPassword,
        string providedPassword)
    {
        if (string.IsNullOrEmpty(hashedPassword) || string.IsNullOrEmpty(providedPassword))
        {
            return PasswordVerificationResult.Failed;
        }

        // Format personnalisé SmartLunch : $PBKDF2-SHA512$v=1$i=210000$<salt>$<hash>
        if (hashedPassword.StartsWith($"${AlgorithmId}$", StringComparison.Ordinal))
        {
            return VerifyCurrentFormat(hashedPassword, providedPassword);
        }

        // Rétrocompatibilité avec les anciens hachages ASP.NET Core Identity
        var legacyResult = _legacyIdentityHasher.VerifyHashedPassword(user, hashedPassword, providedPassword);
        return legacyResult is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded
            ? PasswordVerificationResult.SuccessRehashNeeded
            : PasswordVerificationResult.Failed;
    }

    public static bool IsCurrentHashFormat(string? hashedPassword)
    {
        return !string.IsNullOrEmpty(hashedPassword) &&
               hashedPassword.StartsWith($"${AlgorithmId}${FormatVersion}$i={DefaultIterations}$", StringComparison.Ordinal);
    }

    private static PasswordVerificationResult VerifyCurrentFormat(string hashedPassword, string providedPassword)
    {
        string[] parts = hashedPassword.Split('$');
        if (parts.Length != 6 ||
            parts[1] != AlgorithmId ||
            parts[2] != FormatVersion ||
            !parts[3].StartsWith("i=", StringComparison.Ordinal))
        {
            return PasswordVerificationResult.Failed;
        }

        if (!int.TryParse(parts[3][2..], out int iterations) || iterations <= 0)
        {
            return PasswordVerificationResult.Failed;
        }

        byte[] salt;
        byte[] expectedHash;
        try
        {
            salt = Convert.FromBase64String(parts[4]);
            expectedHash = Convert.FromBase64String(parts[5]);
        }
        catch (FormatException)
        {
            return PasswordVerificationResult.Failed;
        }

        if (salt.Length == 0 || expectedHash.Length == 0)
        {
            return PasswordVerificationResult.Failed;
        }

        byte[] computedHash = Rfc2898DeriveBytes.Pbkdf2(
            providedPassword,
            salt,
            iterations,
            HashAlgorithmName.SHA512,
            expectedHash.Length);

        if (!CryptographicOperations.FixedTimeEquals(computedHash, expectedHash))
        {
            return PasswordVerificationResult.Failed;
        }

        return iterations < DefaultIterations
            ? PasswordVerificationResult.SuccessRehashNeeded
            : PasswordVerificationResult.Success;
    }
}
