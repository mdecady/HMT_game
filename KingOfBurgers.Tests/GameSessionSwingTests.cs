using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class GameSessionSwingTests
{
    private static GameSession NewSession() => new(new GameConfig(), new FixedSource());

    [Fact]
    public void Claw_starts_in_center()
    {
        Assert.Equal(0, NewSession().ClawX);
    }

    [Fact]
    public void Claw_moves_after_ticks()
    {
        var s = NewSession();
        s.Tick(0.1);
        Assert.NotEqual(0, s.ClawX);
    }

    [Fact]
    public void Claw_never_exceeds_amplitude()
    {
        var s = NewSession();
        var max = new GameConfig().AmplitudeBase; // у пустого бургера высота 0
        for (int i = 0; i < 1000; i++)
        {
            s.Tick(0.016);
            Assert.InRange(s.ClawX, -max, max);
        }
    }

    [Fact]
    public void Claw_amplitude_grows_with_burger_height()
    {
        var config = new GameConfig();
        var s = new GameSession(config, new FixedSource());

        // Кладём 5 слоёв обоим игрокам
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