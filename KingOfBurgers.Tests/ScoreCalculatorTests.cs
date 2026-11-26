using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class ScoreCalculatorTests
{
    private readonly GameConfig _config = new();
    private const double Width = 100; // половина ширины = 50, поэтому offset = n * 50

    [Theory]
    [InlineData(0)]    // точно в центр
    [InlineData(5)]    // n = 0.1, граница идеала (включительно)
    [InlineData(-5)]   // то же в другую сторону
    public void Perfect_hit(double offset)
    {
        var (outcome, delta) = ScoreCalculator.Evaluate(offset, Width, _config);

        Assert.Equal(DropOutcome.Perfect, outcome);
        Assert.Equal(100, delta);
    }

    [Theory]
    [InlineData(10, 80)]   // n = 0.2
    [InlineData(25, 50)]   // n = 0.5, граница "хорошо" (включительно)
    [InlineData(-25, 50)]  // симметрия
    public void Good_hit(double offset, int expectedScore)
    {
        var (outcome, delta) = ScoreCalculator.Evaluate(offset, Width, _config);

        Assert.Equal(DropOutcome.Good, outcome);
        Assert.Equal(expectedScore, delta);
    }

    [Theory]
    [InlineData(30, 40)]   // n = 0.6
    [InlineData(40, 20)]   // n = 0.8
    public void Poor_hit(double offset, int expectedScore)
    {
        var (outcome, delta) = ScoreCalculator.Evaluate(offset, Width, _config);

        Assert.Equal(DropOutcome.Poor, outcome);
        Assert.Equal(expectedScore, delta);
    }

    [Fact]
    public void Poor_hit_never_gives_less_than_minimum()
    {
        // n = 0.98, по формуле вышло бы 2 очка, но минимум 10
        var (outcome, delta) = ScoreCalculator.Evaluate(49, Width, _config);

        Assert.Equal(DropOutcome.Poor, outcome);
        Assert.Equal(_config.MinHitScore, delta);
    }

    [Theory]
    [InlineData(50)]    // n = 1, граница промаха (включительно)
    [InlineData(-50)]
    [InlineData(80)]    // далеко мимо
    public void Miss_gives_penalty(double offset)
    {
        var (outcome, delta) = ScoreCalculator.Evaluate(offset, Width, _config);

        Assert.Equal(DropOutcome.Miss, outcome);
        Assert.Equal(-50, delta);
    }

    [Fact]
    public void Uses_values_from_config()
    {
        var config = new GameConfig { MissPenalty = 20, PerfectScore = 200 };

        var miss = ScoreCalculator.Evaluate(80, Width, config);
        var perfect = ScoreCalculator.Evaluate(0, Width, config);

        Assert.Equal(-20, miss.ScoreDelta);
        Assert.Equal(200, perfect.ScoreDelta);
    }
}