using Reservations.Application.Common;
using Reservations.Application.Configuration;
using Reservations.Domain.Availability;

namespace Reservations.Application.Stays;

/// <summary>Stay date and party rules shared by availability search and booking, in the hotel's time zone.</summary>
public sealed class StayRules(TimeProvider clock, HotelOptions hotel)
{
    private readonly TimeZoneInfo hotelTimeZone = TimeZoneInfo.FindSystemTimeZoneById(hotel.TimeZoneId);

    public DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), hotelTimeZone).DateTime);

    public StayDates Validate(DateOnly checkIn, DateOnly checkOut, int guests)
    {
        if (!StayDates.TryCreate(checkIn, checkOut, out var stay))
            throw new RequestValidationException(nameof(checkOut), "Checkout must be after check-in.");

        if (guests < 1)
            throw new RequestValidationException(nameof(guests), "Enter at least one guest.");

        var today = Today();
        if (checkIn < today)
            throw new RequestValidationException(nameof(checkIn), "Check-in cannot be in the past.");

        if (checkOut.DayNumber - today.DayNumber > hotel.BookingWindowDays)
            throw new RequestValidationException(nameof(checkOut), $"Checkout must be within {hotel.BookingWindowDays} days of today.");

        return stay;
    }
}
