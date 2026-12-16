using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Npgsql;
using Reservations.Api.Auth;
using Reservations.Api.Configuration;
using Reservations.Api.Errors;
using Reservations.Application.Accounts;
using Reservations.Application.Availability;
using Reservations.Application.Bookings;
using Reservations.Application.Configuration;
using Reservations.Application.Staff;
using Reservations.Application.Stays;
using Reservations.Infrastructure.Accounts;
using Reservations.Infrastructure.Availability;
using Reservations.Infrastructure.Bookings;
using Reservations.Infrastructure.Staff;

var builder = WebApplication.CreateBuilder(args);
// Numbers travel as JSON numbers only and enums by name, so the OpenAPI types for the React app stay exact.
builder.Services.AddControllers().AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApplicationExceptionHandler>();
builder.Services.AddSessionAuthentication(builder.Environment);

builder.Services.AddOptions<HotelOptions>()
    .BindConfiguration(HotelOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(options => TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZoneId, out _),
        "Hotel:TimeZoneId must identify a supported time zone.")
    .ValidateOnStart();
builder.Services.AddOptions<ReservationsDatabaseOptions>()
    .BindConfiguration(ReservationsDatabaseOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<HotelOptions>>().Value);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(services => NpgsqlDataSource.Create(
    services.GetRequiredService<IOptions<ReservationsDatabaseOptions>>().Value.Reservations));
builder.Services.AddSingleton<StayRules>();
builder.Services.AddSingleton<IAvailabilityInventory, PostgresAvailabilityInventory>();
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddSingleton<IUserAccounts, PostgresUserAccounts>();
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddScoped<SignInService>();
builder.Services.AddSingleton<IBookingStore, PostgresBookingStore>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddSingleton<IStaffOperations, PostgresStaffOperations>();
builder.Services.AddScoped<StaffService>();

var app = builder.Build();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health/live");
app.MapControllers();
app.Run();

static void ConfigureJson(JsonSerializerOptions options)
{
    options.NumberHandling = JsonNumberHandling.Strict;
    options.Converters.Add(new JsonStringEnumConverter());
}

public partial class Program;
