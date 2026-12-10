using Npgsql;
using Reservations.Application.Bookings;
using Reservations.Domain.Availability;
using Reservations.Domain.Bookings;

namespace Reservations.Infrastructure.Bookings;

public sealed class PostgresBookingStore(NpgsqlDataSource dataSource) : IBookingStore
{
    private const string SelectBooking = """
        SELECT b.reference, b.room_type_id, r.name, b.check_in, b.check_out, b.guests, b.total, b.currency, b.status
        FROM bookings b
        JOIN room_types r ON r.id = b.room_type_id
        """;

    public async Task<IBookingTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            return new Transaction(connection, await connection.BeginTransactionAsync(cancellationToken));
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<Booking>> ListForGuestAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            $"{SelectBooking} WHERE b.user_id = $1 ORDER BY b.check_in DESC, b.reference DESC");
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = userId });
        return await ReadAllAsync(command, cancellationToken);
    }

    public async Task<Booking?> FindForGuestAsync(Guid userId, string reference, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand($"{SelectBooking} WHERE b.user_id = $1 AND b.reference = $2");
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = userId });
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = reference });
        return (await ReadAllAsync(command, cancellationToken)).SingleOrDefault();
    }

    private static async Task<IReadOnlyList<Booking>> ReadAllAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var bookings = new List<Booking>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            bookings.Add(new Booking(
                reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetFieldValue<DateOnly>(3), reader.GetFieldValue<DateOnly>(4), reader.GetInt32(5),
                reader.GetFieldValue<DateOnly>(4).DayNumber - reader.GetFieldValue<DateOnly>(3).DayNumber, reader.GetDecimal(6), reader.GetString(7), Enum.Parse<BookingStatus>(reader.GetString(8))));
        }

        return bookings;
    }

    private sealed class Transaction(NpgsqlConnection connection, NpgsqlTransaction transaction) : IBookingTransaction
    {
        public async Task<Booking?> LockAttemptAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken)
        {
            await using (var lockCommand = Command("SELECT pg_advisory_xact_lock(hashtextextended($1, 0))"))
            {
                lockCommand.Parameters.Add(new NpgsqlParameter<string> { TypedValue = $"booking:{userId}:{idempotencyKey}" });
                await lockCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await using var command = Command($"{SelectBooking} WHERE b.user_id = $1 AND b.idempotency_key = $2");
            command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = userId });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = idempotencyKey });
            return (await ReadAllAsync(command, cancellationToken)).SingleOrDefault();
        }

        public async Task<BookableRoomType?> FindRoomTypeAsync(string roomTypeId, CancellationToken cancellationToken)
        {
            await using var command = Command("SELECT id, name, max_guests FROM room_types WHERE id = $1");
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = roomTypeId });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken)
                ? new BookableRoomType(reader.GetString(0), reader.GetString(1), reader.GetInt32(2))
                : null;
        }

        public async Task<IReadOnlyList<InventoryNight>> LockNightsAsync(
            string roomTypeId, StayDates stay, CancellationToken cancellationToken)
        {
            await using var command = Command("""
                SELECT stay_date, nightly_rate, rooms_total, rooms_reserved
                FROM nightly_inventory
                WHERE room_type_id = $1 AND stay_date >= $2 AND stay_date < $3
                ORDER BY stay_date
                FOR UPDATE
                """);
            AddStay(command, roomTypeId, stay);

            var nights = new List<InventoryNight>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                nights.Add(new InventoryNight(
                    reader.GetFieldValue<DateOnly>(0), reader.GetDecimal(1), reader.GetInt32(2), reader.GetInt32(3)));
            }

            return nights;
        }

        public async Task ChangeReservedRoomsAsync(string roomTypeId, StayDates stay, int change, CancellationToken cancellationToken)
        {
            await using var command = Command("""
                UPDATE nightly_inventory
                SET rooms_reserved = rooms_reserved + $4
                WHERE room_type_id = $1 AND stay_date >= $2 AND stay_date < $3
                """);
            AddStay(command, roomTypeId, stay);
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = change });
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task<Booking> InsertAsync(NewBooking booking, CancellationToken cancellationToken)
        {
            await using var command = Command("""
                INSERT INTO bookings (id, reference, user_id, room_type_id, check_in, check_out, guests, total, currency, status, idempotency_key)
                VALUES ($1, 'HB-' || nextval('booking_reference_seq'), $2, $3, $4, $5, $6, $7, $8, $9, $10)
                RETURNING reference
                """);
            command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = Guid.CreateVersion7() });
            command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = booking.UserId });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = booking.RoomType.Id });
            command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = booking.Stay.CheckIn });
            command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = booking.Stay.CheckOut });
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = booking.Guests });
            command.Parameters.Add(new NpgsqlParameter<decimal> { TypedValue = booking.Total });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = booking.Currency });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = nameof(BookingStatus.Confirmed) });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = booking.IdempotencyKey });
            var reference = (string)(await command.ExecuteScalarAsync(cancellationToken))!;

            return new Booking(reference, booking.RoomType.Id, booking.RoomType.Name, booking.Stay.CheckIn,
                booking.Stay.CheckOut, booking.Guests, booking.Stay.Nights, booking.Total, booking.Currency, BookingStatus.Confirmed);
        }

        public async Task<Booking?> LockGuestBookingAsync(Guid userId, string reference, CancellationToken cancellationToken)
        {
            await using var command = Command($"{SelectBooking} WHERE b.user_id = $1 AND b.reference = $2 FOR UPDATE OF b");
            command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = userId });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = reference });
            return (await ReadAllAsync(command, cancellationToken)).SingleOrDefault();
        }

        public async Task MarkCancelledAsync(string reference, CancellationToken cancellationToken)
        {
            await using var command = Command("UPDATE bookings SET status = $2, cancelled_at = now() WHERE reference = $1");
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = reference });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = nameof(BookingStatus.Cancelled) });
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }

        private NpgsqlCommand Command(string sql) => new(sql, connection, transaction);

        private static void AddStay(NpgsqlCommand command, string roomTypeId, StayDates stay)
        {
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = roomTypeId });
            command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = stay.CheckIn });
            command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = stay.CheckOut });
        }
    }
}
