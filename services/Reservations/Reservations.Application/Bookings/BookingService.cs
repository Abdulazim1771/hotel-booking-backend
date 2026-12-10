using Reservations.Application.Common;
using Reservations.Application.Configuration;
using Reservations.Application.Stays;
using Reservations.Domain.Availability;
using Reservations.Domain.Bookings;

namespace Reservations.Application.Bookings;

public sealed class BookingService(IBookingStore store, StayRules stays, HotelOptions hotel)
{
    public const int MaxIdempotencyKeyLength = 100;

    /// <summary>
    /// Confirms a pay-at-hotel booking: rechecks capacity and price on every night and reserves them all in one transaction.
    /// A retry with the same key and details returns the original booking.
    /// </summary>
    public async Task<Booking> ConfirmAsync(ConfirmBooking request, CancellationToken cancellationToken)
    {
        var stay = stays.Validate(request.CheckIn, request.CheckOut, request.Guests);
        if (request.ExpectedTotal < 0)
            throw new RequestValidationException("expectedTotal", "The expected total cannot be negative.");

        await using var transaction = await store.BeginAsync(cancellationToken);
        var previous = await transaction.LockAttemptAsync(request.UserId, request.IdempotencyKey, cancellationToken);
        if (previous is not null)
        {
            return IsSameAttempt(previous, request)
                ? previous
                : throw new BookingConflictException(BookingConflictException.IdempotencyKeyReused,
                    "This Idempotency-Key was already used for a different booking.");
        }

        var roomType = await transaction.FindRoomTypeAsync(request.RoomTypeId, cancellationToken)
            ?? throw new RequestValidationException("roomTypeId", "Choose a room type that exists.");
        if (request.Guests > roomType.MaxGuests)
            throw new RequestValidationException("guests", $"{roomType.Name} sleeps up to {roomType.MaxGuests}.");

        var nights = await transaction.LockNightsAsync(roomType.Id, stay, cancellationToken);
        if (nights.Count != stay.Nights || nights.Any(night => !night.HasRoom))
            throw new BookingConflictException(BookingConflictException.SoldOut, $"{roomType.Name} is sold out for these dates.");

        var total = nights.Sum(night => night.NightlyRate);
        if (total != request.ExpectedTotal)
            throw new BookingConflictException(BookingConflictException.PriceChanged, "The price has changed.", total, hotel.Currency);

        await transaction.ChangeReservedRoomsAsync(roomType.Id, stay, 1, cancellationToken);
        var booking = await transaction.InsertAsync(
            new NewBooking(request.UserId, request.IdempotencyKey, roomType, stay, request.Guests, total, hotel.Currency),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return booking;
    }

    public Task<IReadOnlyList<Booking>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        store.ListForGuestAsync(userId, cancellationToken);

    public Task<Booking?> FindAsync(Guid userId, string reference, CancellationToken cancellationToken) =>
        store.FindForGuestAsync(userId, reference, cancellationToken);

    /// <summary>Cancels the guest's booking and releases its nights. Returns null when the guest has no such booking.</summary>
    public async Task<Booking?> CancelAsync(Guid userId, string reference, CancellationToken cancellationToken)
    {
        await using var transaction = await store.BeginAsync(cancellationToken);
        var booking = await transaction.LockGuestBookingAsync(userId, reference, cancellationToken);
        if (booking is null || booking.Status == BookingStatus.Cancelled)
            return booking;

        if (!CancellationPolicy.AllowsCancellation(booking.CheckIn, stays.Today()))
            throw new BookingConflictException(BookingConflictException.CancellationClosed,
                "Bookings can be cancelled until the day before check-in.");

        StayDates.TryCreate(booking.CheckIn, booking.CheckOut, out var stay);
        await transaction.ChangeReservedRoomsAsync(booking.RoomTypeId, stay!, -1, cancellationToken);
        await transaction.MarkCancelledAsync(booking.Reference, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return booking with { Status = BookingStatus.Cancelled };
    }

    private static bool IsSameAttempt(Booking booking, ConfirmBooking request) =>
        booking.RoomTypeId == request.RoomTypeId && booking.CheckIn == request.CheckIn &&
        booking.CheckOut == request.CheckOut && booking.Guests == request.Guests && booking.Total == request.ExpectedTotal;
}
