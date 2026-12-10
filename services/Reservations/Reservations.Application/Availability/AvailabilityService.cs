using Reservations.Application.Configuration;
using Reservations.Application.Stays;

namespace Reservations.Application.Availability;

public sealed class AvailabilityService(IAvailabilityInventory inventory, StayRules stays, HotelOptions hotel)
{
    public async Task<AvailabilityResponse> SearchAsync(
        DateOnly checkIn, DateOnly checkOut, int guests, CancellationToken cancellationToken)
    {
        var stay = stays.Validate(checkIn, checkOut, guests);
        var rooms = await inventory.FindAsync(stay, guests, cancellationToken);
        return new AvailabilityResponse(checkIn, checkOut, guests, stay.Nights, hotel.Currency, rooms);
    }
}

public sealed record AvailabilityResponse(
    DateOnly CheckIn, DateOnly CheckOut, int Guests, int Nights, string Currency, IReadOnlyList<RoomAvailability> Rooms);
