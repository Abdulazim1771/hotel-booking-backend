using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Reservations.Api.Auth;
using Reservations.Application.Accounts;

namespace Reservations.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(SignInService signIn) : ControllerBase
{
    [Authorize]
    [HttpGet("session")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public SessionResponse GetSession() => User.ToResponse();

    [HttpPost("sign-in")]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> StartSessionAsync(SignInRequest request, CancellationToken cancellationToken)
    {
        var session = await signIn.SignInAsync(request.Email, request.Password, cancellationToken);
        if (session is null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The email or password is incorrect.");

        var principal = SessionPrincipal.Create(session);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        return Ok(principal.ToResponse());
    }

    [HttpPost("sign-out")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EndSessionAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}

public sealed record SignInRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(200)] string Password);
