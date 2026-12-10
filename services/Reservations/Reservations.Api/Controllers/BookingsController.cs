using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Reservations.Api.Auth;
using Reservations.Application.Bookings;

namespace Reservations.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize(Policy = AuthenticationSetup.GuestPolicy)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class BookingsController(BookingService bookings) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<Booking>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ConfirmAsync(
        [FromHeader(Name = "Idempotency-Key"), Required, StringLength(BookingService.MaxIdempotencyKeyLength)] string idempotencyKey,
        ConfirmBookingRequest request,
        CancellationToken cancellationToken)
    {
        var booking = await bookings.ConfirmAsync(new ConfirmBooking(
            User.UserId(), idempotencyKey, request.RoomTypeId, request.CheckIn, request.CheckOut,
            request.Guests, request.ExpectedTotal), cancellationToken);
        return Created($"/api/bookings/{Uri.EscapeDataString(booking.Reference)}", booking);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<Booking>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<Booking>> ListAsync(CancellationToken cancellationToken) =>
        bookings.ListAsync(User.UserId(), cancellationToken);

    [HttpGet("{reference}")]
    [ProducesResponseType<Booking>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAsync(string reference, CancellationToken cancellationToken) =>
        await bookings.FindAsync(User.UserId(), reference, cancellationToken) is { } booking ? Ok(booking) : BookingNotFound();

    [HttpPost("{reference}/cancel")]
    [ProducesResponseType<Booking>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelAsync(string reference, CancellationToken cancellationToken) =>
        await bookings.CancelAsync(User.UserId(), reference, cancellationToken) is { } booking ? Ok(booking) : BookingNotFound();

    private ObjectResult BookingNotFound() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Booking not found.");
}

public sealed record ConfirmBookingRequest
{
    [StringLength(50, MinimumLength = 1)]
    public required string RoomTypeId { get; init; }

    public required DateOnly CheckIn { get; init; }
    public required DateOnly CheckOut { get; init; }
    public required int Guests { get; init; }
    public required decimal ExpectedTotal { get; init; }
}
