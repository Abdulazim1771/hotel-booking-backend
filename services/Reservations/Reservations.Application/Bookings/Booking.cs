namespace Reservations.Application.Bookings;

public sealed record Booking(
    string Reference,
    string RoomTypeId,
    string RoomName,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests,
    decimal Total,
    string Currency,
    string Status)
{
    public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;
}

public sealed record ConfirmBooking(
    Guid UserId,
    string IdempotencyKey,
    string RoomTypeId,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests,
    decimal ExpectedTotal);
