using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class GameSessionSwingTests
{
    private static GameSession NewSession() => new(new GameConfig(), new FixedSource());

    [Fact]
    public void Claw_starts_at_edge_by_default()
    {
        var config = new GameConfig();
        var s = new GameSession(config, new FixedSource());
        Assert.Equal(-config.AmplitudeBase, s.ClawX, precision: 6);
    }

    [Fact]
    public void Claw_starts_in_center_when_edge_start_disabled()
    {
        var s = new GameSession(new GameConfig { StartClawAtEdge = false }, new FixedSource());
        Assert.Equal(0, s.ClawX);
    }

    [Fact]
    public void Claw_alternates_starting_edge_between_turns()
    {
        var config = new GameConfig();
        var s = new GameSession(config, new FixedSource());
        double firstStart = s.ClawX;

        s.TryDrop();
        for (int i = 0; i < 1000 && s.Phase == GamePhase.Falling; i++)
            s.Tick(0.016);
        s.TryAdvanceTurn();

        // второй игрок стартует с противоположного края
        Assert.Equal(-firstStart, s.ClawX, precision: 6);
    }

    [Fact]
    public void Claw_moves_after_ticks()
    {
        var s = NewSession();
        double initialX = s.ClawX;
        s.Tick(0.1);
        Assert.NotEqual(initialX, s.ClawX);
    }

    [Fact]
    public void Claw_never_exceeds_amplitude()
    {
        var s = NewSession();
        var max = new GameConfig().AmplitudeBase;
        for (int i = 0; i < 1000; i++)
        {
            s.Tick(0.016);
            Assert.InRange(s.ClawX, -max, max);
        }
    }

    [Fact]
    public void Claw_amplitude_grows_with_burger_height()
    {
        var config = new GameConfig { StartClawAtEdge = false };
        var s = new GameSession(config, new FixedSource());

        // кладем по 5 слоев каждому игроку
        for (int round = 0; round < 5; round++)
        {
            for (int p = 0; p < 2; p++)
            {
                s.TryDrop();
                for (int i = 0; i < 1000 && s.Phase == GamePhase.Falling; i++)
                    s.Tick(0.016);
                s.TryAdvanceTurn();
            }
        }

        double maxObserved = 0;
        for (int i = 0; i < 300; i++)
        {
            s.Tick(0.016);
            maxObserved = Math.Max(maxObserved, Math.Abs(s.ClawX));
        }

        double expectedAmplitude = SwingMath.Amplitude(5, config);
        Assert.True(maxObserved > config.AmplitudeBase);
        Assert.InRange(maxObserved, expectedAmplitude - 1, expectedAmplitude);
    }

    [Fact]
    public void Tick_ignores_non_positive_dt()
    {
        var s = NewSession();
        s.Tick(0.2);
        double x = s.ClawX;

        s.Tick(0);
        s.Tick(-0.5);

        Assert.Equal(x, s.ClawX);
    }
}