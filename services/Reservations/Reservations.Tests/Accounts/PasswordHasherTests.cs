using Reservations.Infrastructure.Accounts;

namespace Reservations.Tests.Accounts;

public sealed class PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher hasher = new();

    [Fact]
    public void VerifiesOnlyTheHashedPassword()
    {
        var hash = hasher.Hash("guest-password");

        Assert.StartsWith("PBKDF2-SHA256$100000$", hash);
        Assert.True(hasher.Verify("guest-password", hash));
        Assert.False(hasher.Verify("Guest-password", hash));
        Assert.NotEqual(hash, hasher.Hash("guest-password"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("plain-text")]
    [InlineData("PBKDF2-SHA256$0$AAAA$AAAA")]
    [InlineData("PBKDF2-SHA256$1000$not base64$AAAA")]
    public void RejectsMissingOrMalformedHashes(string? hash) => Assert.False(hasher.Verify("guest-password", hash));
}
