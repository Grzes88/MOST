using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Domain.Content;

public sealed class RecipeDetailsTests
{
    [Fact]
    public void Create_KeepsGivenKeysAndAssignsMissingOnes_InOrder()
    {
        var flour = Guid.CreateVersion7();

        var recipe = RecipeDetails.Create(
            Data(Ingredient("Mąka", flour, 500, "g", group: "Ciasto"), Ingredient("Jajko", quantity: 2), Ingredient("Sól", quantity: null)),
            previous: null);

        recipe.Ingredients.Select(i => i.Name).ShouldBe(["Mąka", "Jajko", "Sól"]);
        recipe.Ingredients[0].Key.ShouldBe(flour);
        recipe.Ingredients[0].Group.ShouldBe("Ciasto");
        recipe.Ingredients[1].Key.ShouldNotBe(Guid.Empty);
        recipe.Ingredients[2].Quantity.ShouldBeNull();
        recipe.Ingredients.Select(i => i.Key).Distinct().Count().ShouldBe(3);
    }

    [Fact]
    public void Reordering_KeepsKeys()
    {
        var first = RecipeDetails.Create(Data(Ingredient("Mąka"), Ingredient("Cukier")), previous: null);
        var flour = first.Ingredients[0];
        var sugar = first.Ingredients[1];

        var reordered = RecipeDetails.Create(
            Data(Ingredient("Cukier puder", sugar.Key), Ingredient("Mąka", flour.Key)),
            first);

        reordered.Ingredients.Select(i => (i.Key, i.Name)).ShouldBe([(sugar.Key, "Cukier puder"), (flour.Key, "Mąka")]);
    }

    [Fact]
    public void StepIngredientKeys_MustPointToIngredients()
    {
        var flour = Guid.CreateVersion7();
        var data = Data([Ingredient("Mąka", flour)], [Step("Wymieszaj.", flour, Guid.CreateVersion7())]);

        Should.Throw<DomainException>(() => RecipeDetails.Create(data, previous: null))
            .Code.ShouldBe(ContentErrors.StepIngredientUnknown);
    }

    [Fact]
    public void StepIngredientKeys_CannotRepeat()
    {
        var flour = Guid.CreateVersion7();
        var data = Data([Ingredient("Mąka", flour)], [Step("Wymieszaj.", flour, flour)]);

        Should.Throw<DomainException>(() => RecipeDetails.Create(data, previous: null))
            .Code.ShouldBe(ContentErrors.StepIngredientDuplicate);
    }

    [Fact]
    public void StepIngredientKeys_CanPointToNewIngredientWithClientKey()
    {
        var newKey = Guid.CreateVersion7();

        var recipe = RecipeDetails.Create(Data([Ingredient("Masło", newKey)], [Step("Roztop masło.", newKey)]), previous: null);

        recipe.Steps[0].IngredientKeys.ShouldBe([newKey]);
    }

    [Fact]
    public void RemovingIngredient_RemovesItsKeyFromAllSteps()
    {
        var flour = Guid.CreateVersion7();
        var butter = Guid.CreateVersion7();
        var before = RecipeDetails.Create(
            Data(
                [Ingredient("Mąka", flour), Ingredient("Masło", butter)],
                [Step("Zagnieć.", flour, butter), Step("Posmaruj.", butter)]),
            previous: null);

        // The panel sends the steps as they were; the removed ingredient's key goes away from each of them.
        var after = RecipeDetails.Create(
            Data([Ingredient("Mąka", flour)], [Step("Zagnieć.", flour, butter), Step("Posmaruj.", butter)]),
            before);

        after.Steps.Select(s => s.IngredientKeys).ShouldBe([[flour], []]);
    }

    [Fact]
    public void DuplicateIngredientKeys_AreRejected()
    {
        var key = Guid.CreateVersion7();

        Should.Throw<DomainException>(() => RecipeDetails.Create(Data(Ingredient("Mąka", key), Ingredient("Cukier", key)), previous: null))
            .Code.ShouldBe(ContentErrors.IngredientKeyDuplicate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void Servings_OutOfRange_Throws(int servings)
        => Should.Throw<DomainException>(() => RecipeDetails.Create(RecipeDetailsData.Empty with { Servings = servings }, previous: null))
            .Code.ShouldBe(ContentErrors.ServingsInvalid);

    [Fact]
    public void Times_OutOfRange_Throw()
    {
        Should.Throw<DomainException>(() => RecipeDetails.Create(RecipeDetailsData.Empty with { PrepMinutes = 1441 }, previous: null))
            .Code.ShouldBe(ContentErrors.PrepMinutesInvalid);
        Should.Throw<DomainException>(() => RecipeDetails.Create(RecipeDetailsData.Empty with { CookMinutes = -1 }, previous: null))
            .Code.ShouldBe(ContentErrors.CookMinutesInvalid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(86_401)]
    public void StepTimer_OutOfRange_Throws(int seconds)
        => Should.Throw<DomainException>(() => RecipeDetails.Create(Data([], [new RecipeStepData("Gotuj.", seconds, null, [])]), previous: null))
            .Code.ShouldBe(ContentErrors.StepTimerInvalid);

    [Fact]
    public void Step_KeepsTimerAndLabel()
    {
        var recipe = RecipeDetails.Create(Data([], [new RecipeStepData(" Gotuj kiełbasę. ", 86_400, " gotowanie kiełbasy ", null)]), previous: null);

        recipe.Steps[0].Text.ShouldBe("Gotuj kiełbasę.");
        recipe.Steps[0].TimerSeconds.ShouldBe(86_400);
        recipe.Steps[0].TimerLabel.ShouldBe("gotowanie kiełbasy");
        recipe.Steps[0].IngredientKeys.ShouldBeEmpty();
    }

    [Fact]
    public void Limits_OfIngredientsStepsAndTexts()
    {
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data([.. Enumerable.Range(0, 61).Select(i => Ingredient($"S{i}"))], []), null))
            .Code.ShouldBe(ContentErrors.IngredientsTooMany);
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data([], [.. Enumerable.Range(0, 41).Select(i => Step($"K{i}"))]), null))
            .Code.ShouldBe(ContentErrors.StepsTooMany);
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data(Ingredient(" ")), null))
            .Code.ShouldBe(ContentErrors.IngredientNameLength);
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data(Ingredient("Mąka", quantity: 0)), null))
            .Code.ShouldBe(ContentErrors.IngredientQuantityInvalid);
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data(Ingredient("Mąka", unit: new string('g', 21))), null))
            .Code.ShouldBe(ContentErrors.IngredientUnitTooLong);
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data(Ingredient("Mąka", group: new string('g', 41))), null))
            .Code.ShouldBe(ContentErrors.IngredientGroupTooLong);
        Should.Throw<DomainException>(() => RecipeDetails.Create(Data([], [Step(new string('x', 2001))]), null))
            .Code.ShouldBe(ContentErrors.StepTextLength);
        Should.Throw<DomainException>(() => RecipeDetails.Create(RecipeDetailsData.Empty with { Tip = new string('x', 1001) }, null))
            .Code.ShouldBe(ContentErrors.TipTooLong);
    }

    [Fact]
    public void StepWithMoreThan20Ingredients_Throws()
    {
        var ingredients = Enumerable.Range(0, 21).Select(i => Ingredient($"S{i}", Guid.CreateVersion7())).ToList();

        Should.Throw<DomainException>(() => RecipeDetails.Create(Data(ingredients, [Step("Wszystko.", [.. ingredients.Select(i => i.Key!.Value)])]), null))
            .Code.ShouldBe(ContentErrors.StepIngredientsTooMany);
    }

    [Fact]
    public void MissingForPublication_ListsServingsIngredientsAndSteps()
    {
        RecipeDetails.Empty().MissingForPublication().Select(m => m.Key)
            .ShouldBe(["recipe.servings", "recipe.ingredients", "recipe.steps"]);

        RecipeDetails.Create(Data([Ingredient("Mąka")], [Step("Upiecz.")]) with { Servings = 4 }, null)
            .MissingForPublication().ShouldBeEmpty();
    }

    internal static RecipeIngredientData Ingredient(
        string name,
        Guid? key = null,
        decimal? quantity = 1,
        string? unit = null,
        string? group = null)
        => new(key, quantity, unit, name, null, group);

    internal static RecipeStepData Step(string text, params Guid[] keys) => new(text, null, null, keys);

    internal static RecipeDetailsData Data(params RecipeIngredientData[] ingredients) => Data(ingredients, []);

    internal static RecipeDetailsData Data(IReadOnlyList<RecipeIngredientData> ingredients, IReadOnlyList<RecipeStepData> steps)
        => new(null, 10, 20, Difficulty.Easy, null, ingredients, steps);
}
