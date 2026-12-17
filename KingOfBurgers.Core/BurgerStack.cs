namespace KingOfBurgers.Core;

public class BurgerStack
{
    private readonly List<PlacedLayer> _layers = new();

    public BurgerStack(Ingredient bun)
    {
        ArgumentNullException.ThrowIfNull(bun);
        _layers.Add(new PlacedLayer(bun, 0, 0));
    }

    public IReadOnlyList<PlacedLayer> Layers => _layers;

    public PlacedLayer Top => _layers[^1];

    // Число слоёв без нижней булочки
    public int Height => _layers.Count - 1;

    public double TotalHeightPx => _layers.Sum(l => l.Ingredient.Height);

    /// <summary>
    /// Взвешенный по ширине центр масс всех слоёв выше нижней булочки.
    /// </summary>
    public double CenterOfMassX
    {
        get
        {
            double weightedSum = 0;
            double totalWidth = 0;

            for (int i = 1; i < _layers.Count; i++)
            {
                var layer = _layers[i];
                weightedSum += layer.CenterX * layer.Ingredient.Width;
                totalWidth += layer.Ingredient.Width;
            }

            return totalWidth > 0 ? weightedSum / totalWidth : 0;
        }
    }

    public bool IsCollapsed(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (Height < config.MinLayersForCollapse)
            return false;

        double maxOffset = (config.BunWidth / 2.0) * config.MaxCenterOfMassRatio;
        return Math.Abs(CenterOfMassX) > maxOffset;
    }

    public double GetLeanRatio(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        double maxOffset = (config.BunWidth / 2.0) * config.MaxCenterOfMassRatio;
        if (maxOffset <= 0)
            return 0;

        return CenterOfMassX / maxOffset;
    }

    internal void Add(PlacedLayer layer)
    {
        _layers.Add(layer);
    }

    internal DropResult ResolveDrop(PlayerSlot player, Ingredient ingredient,
                                    double dropX, GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(ingredient);
        ArgumentNullException.ThrowIfNull(config);

        double offset = dropX - Top.CenterX;
        var (outcome, delta) = ScoreCalculator.Evaluate(offset, Top.Ingredient.Width, config);
        var placed = TryPlaceLayer(ingredient, dropX, outcome);

        return new DropResult(player, outcome, offset, delta, placed);
    }

    // Изолированное правило размещения: при промахе слой не кладётся.
    // Если позже понадобится обрезка выступающих краёв — менять нужно только этот метод.
    private PlacedLayer? TryPlaceLayer(Ingredient ingredient, double dropX, DropOutcome outcome)
    {
        if (outcome == DropOutcome.Miss)
            return null;

        double bottomY = Top.BottomY + Top.Ingredient.Height;
        var placed = new PlacedLayer(ingredient, dropX, bottomY);
        Add(placed);
        return placed;
    }
}