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
}