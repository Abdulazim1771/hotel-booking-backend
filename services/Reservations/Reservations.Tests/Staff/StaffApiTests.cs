using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Reservations.Tests.Support;

namespace Reservations.Tests.Staff;

public sealed class StaffApiTests : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private readonly TestDatabase database = new();
    private ApiFactory api = null!;

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        api = new ApiFactory(database);
        await api.AddUserAsync("guest@example.com", "Alex Guest", "guest");
        await api.AddUserAsync("other@example.com", "Sam Chen", "guest");
        await api.AddUserAsync("staff@example.com", "Riley Staff", "staff");
        await database.ExecuteAsync($"""
            INSERT INTO room_types (id, name, max_guests) VALUES ('standard', 'Standard', 2), ('deluxe', 'Deluxe', 3);
            INSERT INTO nightly_inventory (room_type_id, stay_date, nightly_rate, rooms_total)
            SELECT room.id, DATE '{Today:yyyy-MM-dd}' + day, room.rate, 3
            FROM (VALUES ('standard', 125.00), ('deluxe', 165.00)) AS room(id, rate)
            CROSS JOIN generate_series(-2, 29) AS day;
            """);
    }

    public async Task DisposeAsync()
    {
        await api.DisposeAsync();
        await database.DisposeAsync();
    }

    [PostgresFact]
    public async Task ArrivalsListConfirmedCheckInsForTheDate()
    {
        var alex = await api.SignedInClientAsync("guest@example.com");
        var sam = await api.SignedInClientAsync("other@example.com");
        await Book(sam, "deluxe", 7, 9, 330m);
        await Book(alex, "standard", 7, 8, 125m);
        await Book(alex, "standard", 8, 9, 125m);
        await Book(alex, "deluxe", 7, 8, 165m);
        await alex.PostAsync("/api/bookings/HB-1004/cancel", null);

        var staff = await api.SignedInClientAsync("staff@example.com");
        var arrivals = await staff.GetFromJsonAsync<ArrivalBody[]>($"/api/staff/arrivals?date={Today.AddDays(7):yyyy-MM-dd}");

        Assert.Equal(
        [
            new ArrivalBody("HB-1002", "Alex Guest", "standard", "Standard", 2, Today.AddDays(7), Today.AddDays(8)),
            new ArrivalBody("HB-1001", "Sam Chen", "deluxe", "Deluxe", 2, Today.AddDays(7), Today.AddDays(9))
        ], arrivals!);

        var missingDate = await staff.GetAsync("/api/staff/arrivals");
        Assert.Equal(HttpStatusCode.BadRequest, missingDate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alex.GetAsync($"/api/staff/arrivals?date={Today:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/staff/rates")).StatusCode);
    }

    [PostgresFact]
    public async Task RateChangesApplyFromTodayAndKeepConfirmedTotals()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");
        await Book(guest, "deluxe", 3, 5, 330m);
        var staff = await api.SignedInClientAsync("staff@example.com");

        Assert.Equal(
        [
            new RateBody("standard", "Standard", 125m, "USD"),
            new RateBody("deluxe", "Deluxe", 165m, "USD")
        ], (await staff.GetFromJsonAsync<RateBody[]>("/api/staff/rates"))!);

        var updated = await staff.PutAsJsonAsync("/api/staff/rates/deluxe", new { nightlyRate = 180.50m });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new RateBody("deluxe", "Deluxe", 180.50m, "USD"), await updated.Content.ReadFromJsonAsync<RateBody>());

        Assert.Equal(165m, await database.ScalarAsync<decimal>(
            $"SELECT nightly_rate FROM nightly_inventory WHERE room_type_id = 'deluxe' AND stay_date = DATE '{Today.AddDays(-1):yyyy-MM-dd}'"));
        Assert.Equal(1L, await database.ScalarAsync<long>(
            $"SELECT count(DISTINCT nightly_rate) FROM nightly_inventory WHERE room_type_id = 'deluxe' AND stay_date >= DATE '{Today:yyyy-MM-dd}'"));
        Assert.Equal(330m, (await guest.GetFromJsonAsync<BookingTotal>("/api/bookings/HB-1001"))!.Total);

        var availability = await guest.GetFromJsonAsync<AvailabilityBody>(
            $"/api/availability?checkIn={Today.AddDays(3):yyyy-MM-dd}&checkOut={Today.AddDays(5):yyyy-MM-dd}&guests=3");
        Assert.Equal(361m, Assert.Single(availability!.Rooms).Total);
    }

    [PostgresFact]
    public async Task InvalidRateUpdatesAreRejected()
    {
        var staff = await api.SignedInClientAsync("staff@example.com");

        foreach (var rate in new[] { 0m, -5m, 10.005m })
        {
            var response = await staff.PutAsJsonAsync("/api/staff/rates/deluxe", new { nightlyRate = rate });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("nightlyRate", (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await staff.PutAsJsonAsync("/api/staff/rates/palace", new { nightlyRate = 100m })).StatusCode);
        var guest = await api.SignedInClientAsync("guest@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.PutAsJsonAsync("/api/staff/rates/deluxe", new { nightlyRate = 1m })).StatusCode);
    }

    private static async Task Book(HttpClient client, string roomTypeId, int checkIn, int checkOut, decimal total)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(new
            {
                roomTypeId, checkIn = Today.AddDays(checkIn), checkOut = Today.AddDays(checkOut), guests = 2, expectedTotal = total
            })
        };
        message.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        (await client.SendAsync(message)).EnsureSuccessStatusCode();
    }

    private sealed record ArrivalBody(
        string Reference, string GuestName, string RoomTypeId, string RoomName, int Guests, DateOnly CheckIn, DateOnly CheckOut);

    private sealed record RateBody(string RoomTypeId, string Name, decimal NightlyRate, string Currency);

    private sealed record BookingTotal(decimal Total);

    private sealed record AvailabilityRoom(decimal Total);

    private sealed record AvailabilityBody(AvailabilityRoom[] Rooms);
}
