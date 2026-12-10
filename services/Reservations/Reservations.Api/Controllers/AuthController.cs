using Microsoft.AspNetCore.Mvc;

namespace Reservations.Api.Controllers;

[Route("api/auth")]
public sealed class AuthController : PlannedController
{
    [HttpGet("session")]
    public IActionResult GetSession() => Pending();

    [HttpPost("sign-in")]
    public IActionResult StartSession() => Pending();

    [HttpPost("sign-out")]
    public IActionResult EndSession() => Pending();
}
