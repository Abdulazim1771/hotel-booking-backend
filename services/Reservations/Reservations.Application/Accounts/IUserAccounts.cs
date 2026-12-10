namespace Reservations.Application.Accounts;

public interface IUserAccounts
{
    /// <summary>Finds an account by its lowercase email.</summary>
    Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken);
}

public sealed record UserAccount(Guid Id, string Email, string Name, string Role, string PasswordHash);
