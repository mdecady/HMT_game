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
    private readonly List<IngredientType> _bag = new();
    private IngredientType? _lastType;

    public RandomIngredientSource(GameConfig config, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(config.IngredientMinWidth, config.IngredientMaxWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(config.IngredientMinHeight, config.IngredientMaxHeight);

        _config = config;
        _random = random ?? new Random();
    }

    // берем следующий тип из перемешанного набора, чтобы продукты не шли подряд
    public Ingredient Next()
    {
        if (_bag.Count == 0)
            RefillBag();

        int lastIndex = _bag.Count - 1;
        var type = _bag[lastIndex];
        _bag.RemoveAt(lastIndex);
        _lastType = type;

        double width = Between(_config.IngredientMinWidth, _config.IngredientMaxWidth);
        double height = Between(_config.IngredientMinHeight, _config.IngredientMaxHeight);
        return new Ingredient(type, width, height);
    }

    // наполняем и перемешиваем все 6 типов продуктов
    private void RefillBag()
    {
        _bag.AddRange(Types);

        for (int i = _bag.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
        }

        // не даем первому элементу нового набора совпасть с предыдущим выданным
        if (_lastType.HasValue && _bag[^1] == _lastType.Value)
        {
            int swapIndex = _random.Next(_bag.Count - 1);
            (_bag[^1], _bag[swapIndex]) = (_bag[swapIndex], _bag[^1]);
        }
    }

    // случайное число в диапазоне
    private double Between(double min, double max) =>
        min + _random.NextDouble() * (max - min);
}