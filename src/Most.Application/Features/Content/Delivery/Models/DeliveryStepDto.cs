using Most.Core.Entities.Content;

namespace Most.Application.Features.Content.Delivery.Models;

/// <param name="TimerLabel">The timer's name; empty means the front shows "Step N".</param>
/// <param name="IngredientKeys">Keys of the ingredients needed in this step ("Needed in this step" in cook mode).</param>
public sealed record DeliveryStepDto(string Text, int? TimerSeconds, string? TimerLabel, IReadOnlyList<Guid> IngredientKeys)
{
    public static IReadOnlyList<DeliveryStepDto> ListFrom(IEnumerable<RecipeStep> steps)
        => [.. steps.Select(s => new DeliveryStepDto(s.Text, s.TimerSeconds, s.TimerLabel, [.. s.IngredientKeys]))];
}
