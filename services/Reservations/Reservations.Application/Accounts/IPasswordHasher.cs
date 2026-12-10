namespace Reservations.Application.Accounts;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Checks a password against a stored hash. With no hash it still does the full work and returns false,
    /// so an unknown email takes as long to reject as a wrong password.
    /// </summary>
    bool Verify(string password, string? passwordHash);
}
