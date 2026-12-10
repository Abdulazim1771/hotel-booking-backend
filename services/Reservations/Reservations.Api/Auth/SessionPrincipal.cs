using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Reservations.Application.Accounts;

namespace Reservations.Api.Auth;

/// <summary>Maps a signed-in account to the claims stored in the session cookie and back.</summary>
public static class SessionPrincipal
{
    public static ClaimsPrincipal Create(AccountSession session) => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()),
        new Claim(ClaimTypes.Email, session.Email),
        new Claim(ClaimTypes.Name, session.Name),
        new Claim(ClaimTypes.Role, session.Role)
    ], CookieAuthenticationDefaults.AuthenticationScheme));

    public static Guid UserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The session has no user id."));

    public static SessionResponse ToResponse(this ClaimsPrincipal user) => new(
        user.FindFirstValue(ClaimTypes.Name) ?? "",
        user.FindFirstValue(ClaimTypes.Email) ?? "",
        user.FindFirstValue(ClaimTypes.Role) ?? "");
}

public sealed record SessionResponse(string Name, string Email, string Role);
