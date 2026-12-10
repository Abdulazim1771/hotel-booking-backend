using Npgsql;
using Reservations.Application.Accounts;

namespace Reservations.Infrastructure.Accounts;

public sealed class PostgresUserAccounts(NpgsqlDataSource dataSource) : IUserAccounts
{
    public async Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT id, email, name, role, password_hash FROM users WHERE email = $1");
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = email });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new UserAccount(
            reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4));
    }
}
