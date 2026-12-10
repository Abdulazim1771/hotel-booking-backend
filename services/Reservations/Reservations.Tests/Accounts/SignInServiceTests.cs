using Reservations.Application.Accounts;

namespace Reservations.Tests.Accounts;

public sealed class SignInServiceTests
{
    private static readonly UserAccount Guest = new(Guid.NewGuid(), "guest@example.com", "Alex Guest", "guest", "hash");
    private readonly FakePasswords passwords = new();

    [Fact]
    public async Task MatchesTheEmailWithoutCaseOrSpaces()
    {
        var session = await Service().SignInAsync("  Guest@Example.COM ", "secret", CancellationToken.None);

        Assert.Equal(new AccountSession(Guest.Id, "guest@example.com", "Alex Guest", "guest"), session);
    }

    [Fact]
    public async Task UnknownEmailStillChecksAPassword()
    {
        Assert.Null(await Service().SignInAsync("nobody@example.com", "secret", CancellationToken.None));
        Assert.Equal(1, passwords.Checks);
    }

    [Fact]
    public async Task WrongPasswordFails() =>
        Assert.Null(await Service().SignInAsync("guest@example.com", "wrong", CancellationToken.None));

    private SignInService Service() => new(new Accounts(), passwords);

    private sealed class Accounts : IUserAccounts
    {
        public Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
            Task.FromResult(email == Guest.Email ? Guest : null);
    }

    private sealed class FakePasswords : IPasswordHasher
    {
        public int Checks { get; private set; }
        public string Hash(string password) => throw new NotSupportedException();

        public bool Verify(string password, string? passwordHash)
        {
            Checks++;
            return password == "secret" && passwordHash == "hash";
        }
    }
}
