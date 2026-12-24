namespace KingOfBurgers.Core;

public class RandomIngredientSource : IIngredientSource
{
    private static readonly IngredientType[] Types =
    {
        IngredientType.Patty, IngredientType.Cheese, IngredientType.Tomato,
        IngredientType.Lettuce, IngredientType.Onion, IngredientType.Pickle
    };

    private readonly GameConfig _config;
    private readonly Random _random;

    public RandomIngredientSource(GameConfig config, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(config.IngredientMinWidth, config.IngredientMaxWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(config.IngredientMinHeight, config.IngredientMaxHeight);

        _config = config;
        _random = random ?? new Random();
    }

    // берем случайный ингредиент с рандомными размерами
    public Ingredient Next()
    {
        var type = Types[_random.Next(Types.Length)];
        double width = Between(_config.IngredientMinWidth, _config.IngredientMaxWidth);
        double height = Between(_config.IngredientMinHeight, _config.IngredientMaxHeight);
        return new Ingredient(type, width, height);
    }

    // случайное число в диапазоне
    private double Between(double min, double max) =>
        min + _random.NextDouble() * (max - min);
}