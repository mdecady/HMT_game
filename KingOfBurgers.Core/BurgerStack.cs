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

    // количество слоев без нижней булочки
    public int Height => _layers.Count - 1;

    public double TotalHeightPx => _layers.Sum(l => l.Ingredient.Height);

    // расчет центра масс слоев над булочкой
    public double CenterOfMassX => GetCapCenterOfMassX(0);

    // проверка, вышел ли перекос или вылет за допустимый предел
    public bool IsCollapsed(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (Height < config.MinLayersForCollapse)
            return false;

        return Math.Abs(GetLeanRatio(config)) > 1.0 || ExceedsReach(config);
    }

    // критический перекос, при котором башня падает даже на идеальном броске
    public bool IsHardCollapsed(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (Height < config.MinLayersForCollapse)
            return false;

        return Math.Abs(GetLeanRatio(config)) > config.HardCollapseRatio || ExceedsReach(config);
    }

    // максимальный относительный перекос: по центру масс на булочке или по вылету вбок
    public double GetLeanRatio(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (Height == 0 || config.MaxCenterOfMassRatio <= 0)
            return 0;

        double heightFactor = Math.Max(
            config.MinHeightStabilityFactor,
            1.0 - Math.Max(0, Height - 8) * config.HeightStabilityPenaltyPerLayer);

        double allowedOffset = (config.BunWidth / 2.0) * config.MaxCenterOfMassRatio * heightFactor;
        double bunRatio = allowedOffset > 0 ? CenterOfMassX / allowedOffset : 0;

        if (config.MaxTowerReachPx > 0)
        {
            double reachRatio = GetFurthestLayerX() / config.MaxTowerReachPx;
            if (Math.Abs(reachRatio) > Math.Abs(bunRatio))
                return reachRatio;
        }

        return bunRatio;
    }

    // центр масс слоев над нижней булочкой
    private double GetCapCenterOfMassX(int supportIndex)
    {
        double weightedSum = 0;
        double totalWidth = 0;

        for (int i = supportIndex + 1; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            weightedSum += layer.CenterX * layer.Ingredient.Width;
            totalWidth += layer.Ingredient.Width;
        }

        return totalWidth > 0 ? weightedSum / totalWidth : 0;
    }

    // проверка предельного уезда слоя в сторону от центра булочки
    private bool ExceedsReach(GameConfig config) =>
        config.MaxTowerReachPx > 0 && Math.Abs(GetFurthestLayerX()) > config.MaxTowerReachPx;

    // координата самого дальнего слоя от центра булочки
    private double GetFurthestLayerX()
    {
        double furthest = 0;
        for (int i = 1; i < _layers.Count; i++)
        {
            if (Math.Abs(_layers[i].CenterX) > Math.Abs(furthest))
                furthest = _layers[i].CenterX;
        }
        return furthest;
    }

    // добавление слоя на бургер
    internal void Add(PlacedLayer layer)
    {
        _layers.Add(layer);
    }

    // расчет результата падения ингредиента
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

    // кладем слой наверх, если не было промаха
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