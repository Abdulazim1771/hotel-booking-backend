namespace Reservations.Tests.Support;

/// <summary>A test that needs PostgreSQL. It is skipped unless RESERVATIONS_TEST_POSTGRES is set.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (TestDatabase.AdminConnectionString is null)
            Skip = $"Set {TestDatabase.ConnectionVariable} to a PostgreSQL connection string that can create databases.";
    }
}
