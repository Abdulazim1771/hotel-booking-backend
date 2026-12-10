using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Reservations.Tests.Support;

namespace Reservations.Tests.Bookings;

public sealed class BookingApiTests : IAsyncLifetime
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
            INSERT INTO room_types (id, name, max_guests) VALUES ('deluxe', 'Deluxe', 3);
            INSERT INTO nightly_inventory (room_type_id, stay_date, nightly_rate, rooms_total)
            SELECT 'deluxe', DATE '{Today:yyyy-MM-dd}' + day, 100.00, 2 FROM generate_series(0, 29) AS day;
            """);
    }

    public async Task DisposeAsync()
    {
        await api.DisposeAsync();
        await database.DisposeAsync();
    }

    [PostgresFact]
    public async Task ConfirmReservesEveryNightAndOnlyTheOwnerSeesTheBooking()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");

        var response = await Confirm(guest, "attempt-1", Stay(3, 5, total: 200m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await response.Content.ReadFromJsonAsync<BookingBody>();
        Assert.Equal(new BookingBody("HB-1001", "deluxe", "Deluxe", Today.AddDays(3), Today.AddDays(5), 2, 2, 200m, "USD", "Confirmed"), booking);
        Assert.Equal($"/api/bookings/HB-1001", response.Headers.Location?.ToString());
        Assert.Equal("0,0,0,1,1,0", await ReservedAsync(0, 6));

        Assert.Equal(new[] { booking! }, await guest.GetFromJsonAsync<BookingBody[]>("/api/bookings"));
        Assert.Equal(booking, await guest.GetFromJsonAsync<BookingBody>("/api/bookings/HB-1001"));

        var other = await api.SignedInClientAsync("other@example.com");
        Assert.Empty((await other.GetFromJsonAsync<BookingBody[]>("/api/bookings"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/bookings/HB-1001")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync("/api/bookings/HB-1001/cancel", null)).StatusCode);

        var staff = await api.SignedInClientAsync("staff@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/bookings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/bookings")).StatusCode);
    }

    [PostgresFact]
    public async Task RetryWithTheSameKeyReturnsTheFirstBooking()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");
        var first = await (await Confirm(guest, "attempt-1", Stay(1, 3, total: 200m))).Content.ReadFromJsonAsync<BookingBody>();

        await database.ExecuteAsync("UPDATE nightly_inventory SET nightly_rate = 150");
        var retry = await Confirm(guest, "attempt-1", Stay(1, 3, total: 200m));

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(first, await retry.Content.ReadFromJsonAsync<BookingBody>());
        Assert.Equal("0,1,1,0", await ReservedAsync(0, 4));

        var reused = await Confirm(guest, "attempt-1", Stay(1, 4, total: 300m));
        Assert.Equal("idempotency_key_reused", await ConflictCode(reused));
    }

    [PostgresFact]
    public async Task ConcurrentRetriesWithOneKeyMakeOneBooking()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Confirm(guest, "same-key", Stay(2, 4, total: 200m))));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var references = await Task.WhenAll(responses.Select(async r => (await r.Content.ReadFromJsonAsync<BookingBody>())!.Reference));
        Assert.Single(references.Distinct());
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM bookings"));
        Assert.Equal("0,0,1,1,0", await ReservedAsync(0, 5));
    }

    [PostgresFact]
    public async Task FiftyGuestsCompetingForTheLastRoomMakeOneBooking()
    {
        await database.ExecuteAsync("UPDATE nightly_inventory SET rooms_reserved = 1");
        var guest = await api.SignedInClientAsync("guest@example.com");

        var responses = await Task.WhenAll(Enumerable.Range(0, 50).Select(attempt => Confirm(guest, $"attempt-{attempt}", Stay(5, 8, total: 300m))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        var conflicts = responses.Where(response => response.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(49, conflicts.Count);
        Assert.All(await Task.WhenAll(conflicts.Select(ConflictCode)), code => Assert.Equal("sold_out", code));
        Assert.Equal("1,2,2,2,1", await ReservedAsync(4, 9));
    }

    [PostgresFact]
    public async Task ChangedPriceOrSoldOutNightReservesNothing()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");
        await database.ExecuteAsync($"UPDATE nightly_inventory SET nightly_rate = 120 WHERE stay_date = DATE '{Today.AddDays(2):yyyy-MM-dd}'");

        var priceChanged = await Confirm(guest, "attempt-1", Stay(1, 3, total: 200m));
        Assert.Equal(HttpStatusCode.Conflict, priceChanged.StatusCode);
        var problem = await priceChanged.Content.ReadFromJsonAsync<ConflictBody>();
        Assert.Equal(new ConflictBody(409, "price_changed", 220m, "USD"), problem);

        await database.ExecuteAsync($"UPDATE nightly_inventory SET rooms_reserved = 2 WHERE stay_date = DATE '{Today.AddDays(2):yyyy-MM-dd}'");
        Assert.Equal("sold_out", await ConflictCode(await Confirm(guest, "attempt-2", Stay(1, 3, total: 220m))));
        Assert.Equal("sold_out", await ConflictCode(await Confirm(guest, "attempt-3", Stay(28, 31, total: 300m))));

        Assert.Equal("0,0,2,0", await ReservedAsync(0, 4));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM bookings"));
    }

    [PostgresFact]
    public async Task InvalidRequestsGetFieldErrors()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");

        await AssertFieldError(await guest.PostAsJsonAsync("/api/bookings", Stay(1, 2, total: 100m)), "Idempotency-Key");
        await AssertFieldError(await Confirm(guest, "a", Stay(1, 2, total: 100m) with { Guests = 4 }), "guests");
        await AssertFieldError(await Confirm(guest, "b", Stay(1, 2, total: 100m) with { RoomTypeId = "palace" }), "roomTypeId");
        await AssertFieldError(await Confirm(guest, "c", Stay(2, 2, total: 0m)), "checkOut");
        await AssertFieldError(await Confirm(guest, "d", Stay(-1, 2, total: 300m)), "checkIn");
        await AssertFieldError(await Confirm(guest, new string('k', 101), Stay(1, 2, total: 100m)), "Idempotency-Key");

        var missingGuests = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(new { roomTypeId = "deluxe", checkIn = Today.AddDays(1), checkOut = Today.AddDays(2), expectedTotal = 100m })
        };
        missingGuests.Headers.Add("Idempotency-Key", "e");
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.SendAsync(missingGuests)).StatusCode);
    }

    [PostgresFact]
    public async Task CancelReleasesNightsOnceAndClosesOnCheckInDay()
    {
        var guest = await api.SignedInClientAsync("guest@example.com");
        await Confirm(guest, "later", Stay(2, 4, total: 200m));
        await Confirm(guest, "today", Stay(0, 1, total: 100m));

        var cancelled = await guest.PostAsync("/api/bookings/HB-1001/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Cancelled", (await cancelled.Content.ReadFromJsonAsync<BookingBody>())!.Status);
        Assert.Equal("1,0,0,0,0", await ReservedAsync(0, 5));

        var again = await guest.PostAsync("/api/bookings/HB-1001/cancel", null);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal("Cancelled", (await again.Content.ReadFromJsonAsync<BookingBody>())!.Status);
        Assert.Equal("1,0,0,0,0", await ReservedAsync(0, 5));

        Assert.Equal("cancellation_closed", await ConflictCode(await guest.PostAsync("/api/bookings/HB-1002/cancel", null)));
        Assert.Equal("Confirmed", (await guest.GetFromJsonAsync<BookingBody>("/api/bookings/HB-1002"))!.Status);
    }

    private static Task<HttpResponseMessage> Confirm(HttpClient client, string key, BookingRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/bookings") { Content = JsonContent.Create(request) };
        message.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(message);
    }

    private static BookingRequest Stay(int checkIn, int checkOut, decimal total) =>
        new("deluxe", Today.AddDays(checkIn), Today.AddDays(checkOut), 2, total);

    private async Task<string> ReservedAsync(int from, int to)
    {
        await using var command = database.DataSource.CreateCommand(
            $"SELECT rooms_reserved FROM nightly_inventory WHERE stay_date >= DATE '{Today.AddDays(from):yyyy-MM-dd}' AND stay_date < DATE '{Today.AddDays(to):yyyy-MM-dd}' ORDER BY stay_date");
        var reserved = new List<int>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            reserved.Add(reader.GetInt32(0));
        return string.Join(",", reserved);
    }

    private static async Task<string?> ConflictCode(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ConflictBody>())?.Code;
    }

    private static async Task AssertFieldError(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(field, problem!.Errors.Keys);
    }

    private sealed record BookingRequest(string RoomTypeId, DateOnly CheckIn, DateOnly CheckOut, int Guests, decimal ExpectedTotal);

    private sealed record BookingBody(
        string Reference, string RoomTypeId, string RoomName, DateOnly CheckIn, DateOnly CheckOut,
        int Guests, int Nights, decimal Total, string Currency, string Status);

    private sealed record ConflictBody(int Status, string Code, decimal? Total, string? Currency);
}
