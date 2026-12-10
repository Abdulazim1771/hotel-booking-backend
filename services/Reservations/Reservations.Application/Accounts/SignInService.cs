namespace Reservations.Application.Accounts;

public sealed class SignInService(IUserAccounts accounts, IPasswordHasher passwords)
{
    /// <summary>Returns the account's session, or null when the email or password is wrong.</summary>
    public async Task<AccountSession?> SignInAsync(string email, string password, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByEmailAsync(NormalizeEmail(email), cancellationToken);
        if (!passwords.Verify(password, account?.PasswordHash) || account is null)
            return null;

        return new AccountSession(account.Id, account.Email, account.Name, account.Role);
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}

public sealed record AccountSession(Guid UserId, string Email, string Name, string Role);
