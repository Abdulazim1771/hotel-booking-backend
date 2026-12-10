using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Reservations.Infrastructure.Accounts;

namespace Reservations.Tests.Support;

/// <summary>Runs the real API against a <see cref="TestDatabase"/>.</summary>
public sealed class ApiFactory(TestDatabase database) : WebApplicationFactory<Program>
{
    public const string Password = "correct-horse";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Reservations", database.ConnectionString);
        builder.UseSetting("Hotel:TimeZoneId", "UTC");
        builder.UseSetting("Hotel:Currency", "USD");
        builder.UseSetting("Hotel:BookingWindowDays", "180");
    }

    public async Task<Guid> AddUserAsync(string email, string name, string role)
    {
        var id = Guid.NewGuid();
        var hash = new Pbkdf2PasswordHasher().Hash(Password);
        await database.ExecuteAsync(
            $"INSERT INTO users (id, email, name, role, password_hash) VALUES ('{id}', '{email}', '{name}', '{role}', '{hash}')");
        return id;
    }

    /// <summary>A client with its own cookie jar, signed in as the given user.</summary>
    public async Task<HttpClient> SignedInClientAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        return client;
    }
}
