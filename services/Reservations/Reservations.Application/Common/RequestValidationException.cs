namespace Reservations.Application.Common;

/// <summary>A request field broke a business rule. The API answers 400 with the field's error.</summary>
public sealed class RequestValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
