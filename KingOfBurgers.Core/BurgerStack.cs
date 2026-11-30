namespace KingOfBurgers.Core;

public class BurgerStack
{
    private readonly List<PlacedLayer> _layers = new();

    public BurgerStack(Ingredient bun)
    {
        _layers.Add(new PlacedLayer(bun, 0, 0));
    }

    public IReadOnlyList<PlacedLayer> Layers => _layers;

    public PlacedLayer Top => _layers[^1];

    // Число слоёв без нижней булочки
    public int Height => _layers.Count - 1;

    public double TotalHeightPx => _layers.Sum(l => l.Ingredient.Height);

    internal void Add(PlacedLayer layer)
    {
        _layers.Add(layer);
    }
    internal DropResult ResolveDrop(PlayerSlot player, Ingredient ingredient,
                                    double dropX, GameConfig config)
    {
        double offset = dropX - Top.CenterX;
        var (outcome, delta) = ScoreCalculator.Evaluate(offset, Top.Ingredient.Width, config);

        PlacedLayer? placed = null;
        if (outcome != DropOutcome.Miss)
        {
            double bottomY = Top.BottomY + Top.Ingredient.Height;
            placed = new PlacedLayer(ingredient, dropX, bottomY);
            Add(placed);
        }

        return new DropResult(player, outcome, offset, delta, placed);
    }
}