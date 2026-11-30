using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class FixedSource : IIngredientSource
{
    public Ingredient Next() => new(IngredientType.Patty, 100, 20);
}