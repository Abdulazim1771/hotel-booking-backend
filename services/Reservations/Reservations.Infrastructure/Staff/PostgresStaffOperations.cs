using Npgsql;
using Reservations.Application.Staff;
using Reservations.Domain.Bookings;

namespace Reservations.Infrastructure.Staff;

public sealed class PostgresStaffOperations(NpgsqlDataSource dataSource) : IStaffOperations
{
    public async Task<IReadOnlyList<Arrival>> ListArrivalsAsync(DateOnly date, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT b.reference, u.name, b.room_type_id, r.name, b.guests, b.check_in, b.check_out
            FROM bookings b
            JOIN users u ON u.id = b.user_id
            JOIN room_types r ON r.id = b.room_type_id
            WHERE b.check_in = $1 AND b.status = $2
            ORDER BY u.name, b.reference
            """);
        command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = date });
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = nameof(BookingStatus.Confirmed) });

        var arrivals = new List<Arrival>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            arrivals.Add(new Arrival(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetInt32(4),
                reader.GetFieldValue<DateOnly>(5), reader.GetFieldValue<DateOnly>(6)));
        }

        return arrivals;
    }

    public async Task<IReadOnlyList<RoomTypeRate>> ListRatesAsync(DateOnly from, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT DISTINCT ON (r.id) r.id, r.name, n.nightly_rate
            FROM room_types r
            JOIN nightly_inventory n ON n.room_type_id = r.id
            WHERE n.stay_date >= $1
            ORDER BY r.id, n.stay_date
            """);
        command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = from });

        var rates = new List<RoomTypeRate>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rates.Add(new RoomTypeRate(reader.GetString(0), reader.GetString(1), reader.GetDecimal(2)));

        return [.. rates.OrderBy(rate => rate.NightlyRate).ThenBy(rate => rate.RoomTypeId)];
    }

    public async Task<string?> SetRateAsync(string roomTypeId, DateOnly from, decimal nightlyRate, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            WITH updated AS (
                UPDATE nightly_inventory SET nightly_rate = $3
                WHERE room_type_id = $1 AND stay_date >= $2
            )
            SELECT name FROM room_types WHERE id = $1
            """);
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = roomTypeId });
        command.Parameters.Add(new NpgsqlParameter<DateOnly> { TypedValue = from });
        command.Parameters.Add(new NpgsqlParameter<decimal> { TypedValue = nightlyRate });
        return (string?)await command.ExecuteScalarAsync(cancellationToken);
    }
}
