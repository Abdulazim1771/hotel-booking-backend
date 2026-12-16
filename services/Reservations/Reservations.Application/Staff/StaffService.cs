using Reservations.Application.Common;
using Reservations.Application.Configuration;
using Reservations.Application.Stays;

namespace Reservations.Application.Staff;

public sealed class StaffService(IStaffOperations operations, StayRules stays, HotelOptions hotel)
{
    private const decimal MaxNightlyRate = 99_999_999.99m;

    public Task<IReadOnlyList<Arrival>> ListArrivalsAsync(DateOnly date, CancellationToken cancellationToken) =>
        operations.ListArrivalsAsync(date, cancellationToken);

    public async Task<IReadOnlyList<RoomRate>> ListRatesAsync(CancellationToken cancellationToken)
    {
        var rates = await operations.ListRatesAsync(stays.Today(), cancellationToken);
        return [.. rates.Select(rate => new RoomRate(rate.RoomTypeId, rate.Name, rate.NightlyRate, hotel.Currency))];
    }

    /// <summary>
    /// Changes the rate for today and later nights. Confirmed bookings keep the total they were confirmed with.
    /// Returns null for an unknown room type.
    /// </summary>
    public async Task<RoomRate?> UpdateRateAsync(string roomTypeId, decimal nightlyRate, CancellationToken cancellationToken)
    {
        if (nightlyRate <= 0 || nightlyRate > MaxNightlyRate || decimal.Round(nightlyRate, 2) != nightlyRate)
            throw new RequestValidationException(nameof(nightlyRate), "Enter an amount above 0 with at most two decimal places.");

        var name = await operations.SetRateAsync(roomTypeId, stays.Today(), nightlyRate, cancellationToken);
        return name is null ? null : new RoomRate(roomTypeId, name, nightlyRate, hotel.Currency);
    }
}

public sealed record RoomRate(string RoomTypeId, string Name, decimal NightlyRate, string Currency);
