namespace KingOfBurgers.Core;

public static class ScoreCalculator
{
    // подсчет очков и определение исхода броска по смещению
    public static (DropOutcome Outcome, int ScoreDelta) Evaluate(
        double offset, double layerWidth, GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(layerWidth);

        double n = Math.Abs(offset) / (layerWidth / 2);

        if (n >= 1)
            return (DropOutcome.Miss, -config.MissPenalty);

        if (n <= config.PerfectThreshold)
            return (DropOutcome.Perfect, config.PerfectScore);

        int score = Math.Max(
            config.MinHitScore,
            (int)Math.Round(config.PerfectScore * (1 - n)));

        var outcome = n <= config.GoodThreshold
            ? DropOutcome.Good
            : DropOutcome.Poor;

        return (outcome, score);
    }
}