using System.Security.Cryptography;
using Reservations.Application.Accounts;

namespace Reservations.Infrastructure.Accounts;

/// <summary>Stores passwords as <c>PBKDF2-SHA256$iterations$salt$hash</c> with base64 salt and hash.</summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Algorithm = "PBKDF2-SHA256";
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private static readonly byte[] DummySalt = new byte[SaltSize];

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Derive(password, salt, Iterations);
        return $"{Algorithm}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string? passwordHash)
    {
        if (!TryParse(passwordHash, out var iterations, out var salt, out var expected))
        {
            Derive(password, DummySalt, Iterations);
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Derive(password, salt, iterations, expected.Length), expected);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations, int size = HashSize) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, size);

    private static bool TryParse(string? value, out int iterations, out byte[] salt, out byte[] hash)
    {
        iterations = 0;
        salt = hash = [];
        var parts = value?.Split('$');
        if (parts is not [Algorithm, var count, var saltText, var hashText] || !int.TryParse(count, out iterations) || iterations < 1)
            return false;

        try
        {
            salt = Convert.FromBase64String(saltText);
            hash = Convert.FromBase64String(hashText);
            return hash.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
