using Reservations.Domain.Availability;

namespace Reservations.Application.Bookings;

public interface IBookingStore
{
    Task<IBookingTransaction> BeginAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Booking>> ListForGuestAsync(Guid userId, CancellationToken cancellationToken);
    Task<Booking?> FindForGuestAsync(Guid userId, string reference, CancellationToken cancellationToken);
}

/// <summary>One PostgreSQL transaction. Disposing it without <see cref="CommitAsync"/> rolls everything back.</summary>
public interface IBookingTransaction : IAsyncDisposable
{
    /// <summary>Holds out other attempts with the same key until this transaction ends, and returns the booking already made with it.</summary>
    Task<Booking?> LockAttemptAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken);

    Task<BookableRoomType?> FindRoomTypeAsync(string roomTypeId, CancellationToken cancellationToken);

    /// <summary>Locks the inventory rows of every night of the stay, in date order.</summary>
    Task<IReadOnlyList<InventoryNight>> LockNightsAsync(string roomTypeId, StayDates stay, CancellationToken cancellationToken);

    Task ChangeReservedRoomsAsync(string roomTypeId, StayDates stay, int change, CancellationToken cancellationToken);

    /// <summary>Stores a confirmed booking and returns it with its new reference.</summary>
    Task<Booking> InsertAsync(NewBooking booking, CancellationToken cancellationToken);

    Task<Booking?> LockGuestBookingAsync(Guid userId, string reference, CancellationToken cancellationToken);

    Task MarkCancelledAsync(string reference, CancellationToken cancellationToken);

    Task CommitAsync(CancellationToken cancellationToken);
}

public sealed record BookableRoomType(string Id, string Name, int MaxGuests);

public sealed record InventoryNight(DateOnly Date, decimal NightlyRate, int RoomsTotal, int RoomsReserved)
{
    public bool HasRoom => RoomsReserved < RoomsTotal;
}

public sealed record NewBooking(
    Guid UserId, string IdempotencyKey, BookableRoomType RoomType, StayDates Stay, int Guests, decimal Total, string Currency);
