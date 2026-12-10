using Microsoft.AspNetCore.Diagnostics;
using Reservations.Application.Bookings;
using Reservations.Application.Common;

namespace Reservations.Api.Errors;

/// <summary>Turns rule failures from Application into 400 field errors and 409 conflicts with a machine-readable code.</summary>
internal sealed class ApplicationExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        IResult? result = exception switch
        {
            RequestValidationException validation => Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [validation.Field] = [validation.Message]
            }),
            BookingConflictException conflict => Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: conflict.Message,
                extensions: ConflictExtensions(conflict)),
            _ => null
        };

        if (result is null)
            return false;

        await result.ExecuteAsync(context);
        return true;
    }

    private static Dictionary<string, object?> ConflictExtensions(BookingConflictException conflict)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = conflict.Code };
        if (conflict.Total is { } total)
            extensions["total"] = total;
        if (conflict.Currency is { } currency)
            extensions["currency"] = currency;
        return extensions;
    }
}
