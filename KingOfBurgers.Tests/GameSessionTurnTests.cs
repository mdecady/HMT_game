using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class GameSessionTurnTests
{
    private static GameSession NewSession(GameConfig? c = null) =>
        new(c ?? new GameConfig(), new FixedSource());

    private static void Land(GameSession s)
    {
        for (int i = 0; i < 1000 && s.Phase == GamePhase.Falling; i++)
            s.Tick(0.016);
    }

    // Ход по центру клешни: Perfect, +100
    private static void PerfectTurn(GameSession s)
    {
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();
    }

    [Fact]
    public void Advance_is_rejected_while_swinging()
    {
        Assert.False(NewSession().TryAdvanceTurn());
    }

    [Fact]
    public void Advance_after_player_one_passes_turn_to_player_two()
    {
        var s = NewSession();
        s.TryDrop();
        Land(s);

        Assert.True(s.TryAdvanceTurn());

        Assert.Equal(PlayerSlot.Two, s.CurrentPlayer);
        Assert.Equal(GamePhase.Swinging, s.Phase);
        Assert.Equal(1, s.RoundNumber);
    }

    [Fact]
    public void Round_ends_after_player_two_and_next_round_starts()
    {
        var s = NewSession();
        int endedRound = 0;
        s.RoundEnded += r => endedRound = r;

        PerfectTurn(s);
        PerfectTurn(s);

        Assert.Equal(1, endedRound);
        Assert.Equal(2, s.RoundNumber);
        Assert.Equal(PlayerSlot.One, s.CurrentPlayer);
    }

    [Fact]
    public void Target_reached_by_player_one_does_not_end_game_until_round_ends()
    {
        var s = NewSession(new GameConfig { TargetScore = 100 });

        PerfectTurn(s); // у игрока 1 уже 100

        Assert.True(s.HasReachedTarget(PlayerSlot.One));
        Assert.Null(s.Winner);
        Assert.NotEqual(GamePhase.Finished, s.Phase);
    }

    [Fact]
    public void Only_one_reached_target_wins_at_round_end()
    {
        // Большая амплитуда: после Tick(0.5) клешня игрока 2 далеко от центра, будет промах
        var s = NewSession(new GameConfig { TargetScore = 100, AmplitudeBase = 500 });
        PlayerSlot? won = null;
        s.Won += p => won = p;

        PerfectTurn(s);       // игрок 1: клешня в центре, +100
        s.Tick(0.5);          // игрок 2 качнулся далеко
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();

        Assert.Equal(PlayerSlot.One, s.Winner);
        Assert.Equal(PlayerSlot.One, won);
        Assert.Equal(GamePhase.Finished, s.Phase);
    }

    [Fact]
    public void Both_reached_target_tie_plays_another_round()
    {
        var s = NewSession(new GameConfig { TargetScore = 100 });

        PerfectTurn(s);
        PerfectTurn(s); // у обоих по 100

        Assert.Null(s.Winner);
        Assert.Equal(2, s.RoundNumber);
    }

    [Fact]
    public void Only_player_two_reached_target_wins_at_round_end()
    {
        var s = NewSession(new GameConfig { TargetScore = 100, AmplitudeBase = 500 });
        PlayerSlot? won = null;
        s.Won += p => won = p;

        s.Tick(0.5);          // игрок 1 промахивается
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();

        PerfectTurn(s);       // игрок 2 набирает 100

        Assert.Equal(PlayerSlot.Two, s.Winner);
        Assert.Equal(PlayerSlot.Two, won);
        Assert.Equal(GamePhase.Finished, s.Phase);
    }

    [Fact]
    public void Both_reached_target_player_one_with_more_points_wins()
    {
        var s = NewSession(new GameConfig { TargetScore = 150 });

        // Раунд 1: игрок 1 получает 100, игрок 2 попадает с небольшим смещением (~82 очка)
        PerfectTurn(s);
        s.Tick(0.06);
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();

        // Раунд 2: оба переходят порог 150 (200 против ~157), побеждает игрок 1
        PerfectTurn(s);
        PerfectTurn(s);

        Assert.True(s.HasReachedTarget(PlayerSlot.One));
        Assert.True(s.HasReachedTarget(PlayerSlot.Two));
        Assert.True(s.GetScore(PlayerSlot.One) > s.GetScore(PlayerSlot.Two));
        Assert.Equal(PlayerSlot.One, s.Winner);
        Assert.Equal(GamePhase.Finished, s.Phase);
    }

    [Fact]
    public void Both_reached_target_player_two_with_more_points_wins()
    {
        var s = NewSession(new GameConfig { TargetScore = 150 });

        // Раунд 1: игрок 1 попадает с небольшим смещением (~82 очка), игрок 2 получает 100
        s.Tick(0.06);
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        // Раунд 2: оба переходят порог 150 (~157 против 200), побеждает игрок 2
        PerfectTurn(s);
        PerfectTurn(s);

        Assert.True(s.HasReachedTarget(PlayerSlot.One));
        Assert.True(s.HasReachedTarget(PlayerSlot.Two));
        Assert.True(s.GetScore(PlayerSlot.Two) > s.GetScore(PlayerSlot.One));
        Assert.Equal(PlayerSlot.Two, s.Winner);
        Assert.Equal(GamePhase.Finished, s.Phase);
    }

    [Fact]
    public void TryDrop_is_rejected_while_resolving()
    {
        var s = NewSession();
        s.TryDrop();
        Land(s);

        Assert.Equal(GamePhase.Resolving, s.Phase);
        Assert.False(s.TryDrop());
    }

    [Fact]
    public void TryAdvanceTurn_is_rejected_while_falling_and_finished()
    {
        var s = NewSession(new GameConfig { TargetScore = 100, AmplitudeBase = 500 });
        s.TryDrop();
        Assert.False(s.TryAdvanceTurn());

        Land(s);
        s.TryAdvanceTurn();
        s.Tick(0.5);
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();

        Assert.Equal(GamePhase.Finished, s.Phase);
        Assert.False(s.TryAdvanceTurn());
    }

    [Fact]
    public void Drop_is_rejected_after_game_finished()
    {
        var s = NewSession(new GameConfig { TargetScore = 100, AmplitudeBase = 500 });
        PerfectTurn(s);
        s.Tick(0.5);
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();

        Assert.False(s.TryDrop());
    }

    [Fact]
    public void Restart_resets_everything()
    {
        var s = NewSession();
        PerfectTurn(s);
        PerfectTurn(s);

        s.Restart();

        Assert.Equal(1, s.RoundNumber);
        Assert.Equal(PlayerSlot.One, s.CurrentPlayer);
        Assert.Equal(GamePhase.Swinging, s.Phase);
        Assert.Null(s.Winner);
        Assert.Equal(0, s.GetScore(PlayerSlot.One));
        Assert.Equal(0, s.GetScore(PlayerSlot.Two));
        Assert.Equal(0, s.GetStack(PlayerSlot.One).Height);
        Assert.Equal(0, s.GetStack(PlayerSlot.Two).Height);
    }
}