namespace KingOfBurgers.Core;

public class GameConfig
{
    // очки и победа
    public int TargetScore { get; init; } = 3000;
    public int MissPenalty { get; init; } = 50;
    public int PerfectScore { get; init; } = 100;
    public int MinHitScore { get; init; } = 10;

    // границы точности попадания
    public double PerfectThreshold { get; init; } = 0.1;
    public double GoodThreshold { get; init; } = 0.5;

    // амплитуда качания клешни
    public double AmplitudeBase { get; init; } = 80;
    public double AmplitudeGrowthPerLayer { get; init; } = 8;
    public double AmplitudeMax { get; init; } = 220;

    // скорость качания
    public double AngularSpeedBase { get; init; } = 2.3;
    public double AngularSpeedGrowthPerLayer { get; init; } = 0.14;
    public double AngularSpeedMax { get; init; } = 4.8;
    public bool StartClawAtEdge { get; init; } = true;

    // размеры булочки и продуктов
    public double BunWidth { get; init; } = 140;
    public double BunHeight { get; init; } = 30;
    public double IngredientMinWidth { get; init; } = 90;
    public double IngredientMaxWidth { get; init; } = 130;
    public double IngredientMinHeight { get; init; } = 20;
    public double IngredientMaxHeight { get; init; } = 30;

    // гравитация и старт падения
    public double Gravity { get; init; } = 1700;
    public double DropStartHeight { get; init; } = 300;

    // устойчивость башни
    public int MinLayersForCollapse { get; init; } = 6;
    public double MaxCenterOfMassRatio { get; init; } = 1.25;
    public double HardCollapseRatio { get; init; } = 1.45;
    public double MaxTowerReachPx { get; init; } = 150;
    public double HeightStabilityPenaltyPerLayer { get; init; } = 0.01;
    public double MinHeightStabilityFactor { get; init; } = 0.8;
}