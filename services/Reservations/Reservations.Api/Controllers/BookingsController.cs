using Microsoft.AspNetCore.Mvc;

namespace Reservations.Api.Controllers;

[Route("api/bookings")]
public sealed class BookingsController : PlannedController
{
    [HttpPost]
    public IActionResult CreateBooking() => Pending();

    [HttpGet]
    public IActionResult ListMyBookings() => Pending();

    [HttpGet("{reference}")]
    public IActionResult GetBooking(string reference) => Pending();

    [HttpPost("{reference}/cancel")]
    public IActionResult CancelBooking(string reference) => Pending();
}
