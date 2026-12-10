using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Reservations.Api.Auth;
using Reservations.Tests.Support;

namespace Reservations.Tests.Accounts;

public sealed class AuthApiTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();
    private ApiFactory api = null!;

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        api = new ApiFactory(database);
        await api.AddUserAsync("guest@example.com", "Alex Guest", "guest");
    }

    public async Task DisposeAsync()
    {
        await api.DisposeAsync();
        await database.DisposeAsync();
    }

    [PostgresFact]
    public async Task SignInStartsASessionUntilSignOut()
    {
        var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);

        var signIn = await client.PostAsJsonAsync("/api/auth/sign-in", new { email = " Guest@Example.com ", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var cookie = Assert.Single(signIn.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new SessionResponse("Alex Guest", "guest@example.com", "guest"), await signIn.Content.ReadFromJsonAsync<SessionResponse>());

        Assert.Equal(new SessionResponse("Alex Guest", "guest@example.com", "guest"),
            await client.GetFromJsonAsync<SessionResponse>("/api/auth/session"));

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/sign-out", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
    }

    [PostgresFact]
    public async Task WrongPasswordAndUnknownEmailGetTheSameAnswer()
    {
        var client = api.CreateClient();
        var wrongPassword = await client.PostAsJsonAsync("/api/auth/sign-in", new { email = "guest@example.com", password = "nope" });
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/sign-in", new { email = "nobody@example.com", password = "nope" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal((await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>())?.Title,
            (await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>())?.Title);
        Assert.False(wrongPassword.Headers.Contains("Set-Cookie"));
    }

    [PostgresFact]
    public async Task SignInRequiresEmailAndPassword()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/sign-in", new { email = "not-an-email" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Email", body);
        Assert.Contains("Password", body);
    }
}
