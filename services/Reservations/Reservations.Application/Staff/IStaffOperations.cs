namespace Reservations.Application.Staff;

public interface IStaffOperations
{
    Task<IReadOnlyList<Arrival>> ListArrivalsAsync(DateOnly date, CancellationToken cancellationToken);

    /// <summary>Each room type's rate on its first inventory night on or after <paramref name="from"/>.</summary>
    Task<IReadOnlyList<RoomTypeRate>> ListRatesAsync(DateOnly from, CancellationToken cancellationToken);

    /// <summary>Sets the rate on every inventory night from <paramref name="from"/> on. Returns null for an unknown room type.</summary>
    Task<string?> SetRateAsync(string roomTypeId, DateOnly from, decimal nightlyRate, CancellationToken cancellationToken);
}

public sealed record Arrival(
    string Reference, string GuestName, string RoomTypeId, string RoomName, int Guests, DateOnly CheckIn, DateOnly CheckOut);

public sealed record RoomTypeRate(string RoomTypeId, string Name, decimal NightlyRate);
