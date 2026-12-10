# Local stack runbook

## Check startup

1. Create the ignored local settings files and set your database password in `.env` as described in the [README](../../README.md#run-locally). From the backend root, run `docker compose config --quiet` to validate the Compose file.
2. Start Docker and run `docker compose up --build`. PostgreSQL creates the schema and seeds the next 180 nights when the data volume is initialized.
3. Open `http://127.0.0.1:5080/health/live`. A `200` response means the Reservations process is answering.
4. If the response fails, check `docker compose ps` and `docker compose logs reservations`. An address-in-use error usually means another process owns port 5080. Stop the other process if it is yours, or change the published host port in Compose.
5. Stop the local stack with `docker compose down`.

## Development accounts

The local database seeds these accounts. Their passwords are public sample values for local use only.

| Email | Password | Role |
| --- | --- | --- |
| `guest@example.com` | `guest-password` | guest |
| `sam@example.com` | `guest-password` | guest |
| `staff@example.com` | `staff-password` | staff |

`sam@example.com` has two bookings arriving in 7 days and `guest@example.com` has one arriving in 14 days, so My Bookings and staff arrivals have data.

## Apply new schema scripts

PostgreSQL runs the scripts in `Reservations.Infrastructure/Database` only when it creates the data volume. To keep an existing volume, apply each newer script in file order, for example `docker compose exec postgres psql -U reservations -d reservations -v ON_ERROR_STOP=1 -f /docker-entrypoint-initdb.d/003-accounts.sql`. To start over instead, run `docker compose down -v`, which deletes all local data.

See the [README](../../README.md#run-locally) for running directly with the .NET SDK.

If the local seed dates have aged out, run `docker compose exec postgres psql -U reservations -d reservations -v ON_ERROR_STOP=1 -f /docker-entrypoint-initdb.d/002-development-inventory.sql`. This adds missing dates while preserving existing rows.
