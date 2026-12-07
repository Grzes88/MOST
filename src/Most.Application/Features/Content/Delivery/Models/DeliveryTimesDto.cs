namespace Most.Application.Features.Content.Delivery.Models;

/// <summary>
/// Times in minutes and as ISO 8601 durations for schema.org (<c>PT30M</c>); total = preparation + cooking.
/// Empty when not filled in.
/// </summary>
public sealed record DeliveryTimesDto(
    int? PrepMinutes,
    int? CookMinutes,
    int? TotalMinutes,
    string? PrepTime,
    string? CookTime,
    string? TotalTime)
{
    public static DeliveryTimesDto From(int? prepMinutes, int? cookMinutes)
    {
        var total = DeliveryFormat.TotalMinutes(prepMinutes, cookMinutes);
        return new DeliveryTimesDto(
            prepMinutes,
            cookMinutes,
            total,
            DeliveryFormat.IsoDuration(prepMinutes),
            DeliveryFormat.IsoDuration(cookMinutes),
            DeliveryFormat.IsoDuration(total));
    }
}
