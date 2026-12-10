using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Reservations.Api.Auth;
using Reservations.Application.Staff;

namespace Reservations.Api.Controllers;

[ApiController]
[Route("api/staff")]
[Authorize(Policy = AuthenticationSetup.StaffPolicy)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class StaffController(StaffService staff) : ControllerBase
{
    [HttpGet("arrivals")]
    [ProducesResponseType<IReadOnlyList<Arrival>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<Arrival>> ListArrivalsAsync([FromQuery, Required] DateOnly? date, CancellationToken cancellationToken) =>
        staff.ListArrivalsAsync(date!.Value, cancellationToken);

    [HttpGet("rates")]
    [ProducesResponseType<IReadOnlyList<RoomRate>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<RoomRate>> ListRatesAsync(CancellationToken cancellationToken) =>
        staff.ListRatesAsync(cancellationToken);

    [HttpPut("rates/{roomTypeId}")]
    [ProducesResponseType<RoomRate>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRateAsync(string roomTypeId, UpdateRateRequest request, CancellationToken cancellationToken) =>
        await staff.UpdateRateAsync(roomTypeId, request.NightlyRate, cancellationToken) is { } rate
            ? Ok(rate)
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "Room type not found.");
}

public sealed record UpdateRateRequest
{
    public required decimal NightlyRate { get; init; }
}
