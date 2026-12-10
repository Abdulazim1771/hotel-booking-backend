namespace Reservations.Domain.Bookings;

public static class CancellationPolicy
{
    /// <summary>A guest can cancel until the start of check-in day in the hotel's time zone.</summary>
    public static bool AllowsCancellation(DateOnly checkIn, DateOnly hotelToday) => hotelToday < checkIn;
}
