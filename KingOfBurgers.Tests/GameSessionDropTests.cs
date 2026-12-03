using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class GameSessionDropTests
{
    private static GameSession NewSession(GameConfig? config = null) =>
        new(config ?? new GameConfig(), new FixedSource());

    private static void TickUntilResolved(GameSession s)
    {
        for (int i = 0; i < 1000 && s.Phase == GamePhase.Falling; i++)
            s.Tick(0.016);
    }

    [Fact]
    public void TryDrop_starts_falling()
    {
        var s = NewSession();

        Assert.True(s.TryDrop());
        Assert.Equal(GamePhase.Falling, s.Phase);
    }

    [Fact]
    public void TryDrop_is_rejected_while_falling()
    {
        var s = NewSession();
        s.TryDrop();

        Assert.False(s.TryDrop());
    }

    [Fact]
    public void Centered_drop_gives_perfect_and_adds_layer()
    {
        var s = NewSession();
        DropResult? result = null;
        s.Dropped += r => result = r;

        s.TryDrop(); // клешня в центре, ClawX = 0
        TickUntilResolved(s);

        Assert.Equal(GamePhase.Resolving, s.Phase);
        Assert.NotNull(result);
        Assert.Equal(DropOutcome.Perfect, result!.Outcome);
        Assert.Equal(100, s.GetScore(PlayerSlot.One));
        Assert.Equal(1, s.GetStack(PlayerSlot.One).Height);
    }

    [Fact]
    public void Miss_keeps_score_at_zero_and_adds_no_layer()
    {
        var s = NewSession(new GameConfig { AmplitudeBase = 500 });
        s.Tick(0.5); // клешня далеко от центра

        s.TryDrop();
        TickUntilResolved(s);

        Assert.Equal(0, s.GetScore(PlayerSlot.One));
        Assert.Equal(0, s.GetStack(PlayerSlot.One).Height);
    }

    [Fact]
    public void Miss_subtracts_penalty_and_clamps_at_zero()
    {
        var s = NewSession(new GameConfig { AmplitudeBase = 500 });

        // Раунд 1: игрок 1 набирает 100 очков, игрок 2 тоже делает ход
        s.TryDrop();
        TickUntilResolved(s);
        s.TryAdvanceTurn();
        s.TryDrop();
        TickUntilResolved(s);
        s.TryAdvanceTurn();

        // Раунд 2: промах игрока 1 -> 100 - 50 = 50
        s.Tick(0.5);
        s.TryDrop();
        TickUntilResolved(s);
        Assert.Equal(50, s.GetScore(PlayerSlot.One));
        s.TryAdvanceTurn();
        s.TryDrop();
        TickUntilResolved(s);
        s.TryAdvanceTurn();

        // Раунд 3: второй промах -> 50 - 50 = 0
        s.Tick(0.5);
        s.TryDrop();
        TickUntilResolved(s);
        Assert.Equal(0, s.GetScore(PlayerSlot.One));
        s.TryAdvanceTurn();
        s.TryDrop();
        TickUntilResolved(s);
        s.TryAdvanceTurn();

        // Раунд 4: третий промах -> остаётся 0, в минус не уходит
        s.Tick(0.5);
        s.TryDrop();
        TickUntilResolved(s);
        Assert.Equal(0, s.GetScore(PlayerSlot.One));
    }

    [Fact]
    public void Claw_stays_frozen_while_falling()
    {
        var s = NewSession();
        s.Tick(0.3);
        s.TryDrop();
        double x = s.ClawX;

        s.Tick(0.016);

        Assert.Equal(x, s.ClawX);
    }

    [Fact]
    public void Claw_stays_frozen_while_resolving()
    {
        var s = NewSession();
        s.Tick(0.3);
        s.TryDrop();
        double x = s.ClawX;

        TickUntilResolved(s);

        Assert.Equal(GamePhase.Resolving, s.Phase);
        Assert.Equal(1, s.GetStack(PlayerSlot.One).Height);
        Assert.Equal(x, s.ClawX);
    }
}