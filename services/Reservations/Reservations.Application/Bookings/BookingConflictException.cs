namespace Reservations.Application.Bookings;

/// <summary>The booking cannot go ahead as asked. The API answers 409 with <see cref="Code"/>.</summary>
public sealed class BookingConflictException(string code, string message, decimal? total = null, string? currency = null)
    : Exception(message)
{
    public const string SoldOut = "sold_out";
    public const string PriceChanged = "price_changed";
    public const string IdempotencyKeyReused = "idempotency_key_reused";
    public const string CancellationClosed = "cancellation_closed";

    public string Code { get; } = code;
    public decimal? Total { get; } = total;
    public string? Currency { get; } = currency;
}
