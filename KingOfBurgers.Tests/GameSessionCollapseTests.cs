using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class GameSessionCollapseTests
{
    private static GameConfig TestCollapseConfig(double? maxReach = null) => new()
    {
        AmplitudeBase = 105,
        AmplitudeGrowthPerLayer = 10,
        AngularSpeedBase = 2.0,
        AngularSpeedGrowthPerLayer = 0.05,
        StartClawAtEdge = false,
        MinLayersForCollapse = 3,
        MaxCenterOfMassRatio = 1.0,
        HardCollapseRatio = 1.35,
        MaxTowerReachPx = maxReach ?? 115
    };

    private static GameSession NewSession(GameConfig? config = null) =>
        new(config ?? TestCollapseConfig(), new FixedSource());

    // прокрутка времени до падения слоя
    private static void Land(GameSession s)
    {
        for (int i = 0; i < 1000 && s.Phase == GamePhase.Falling; i++)
            s.Tick(0.016);
    }

    // идеальный ход в центр
    private static void PerfectTurn(GameSession s)
    {
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();
    }

    // сброс через заданное время качания
    private static void DropAtTime(GameSession s, double swingSeconds)
    {
        s.Tick(swingSeconds);
        Assert.True(s.TryDrop());
        Land(s);
    }

    [Fact]
    public void Player_one_collapse_immediately_ends_game_and_player_two_wins()
    {
        var s = NewSession();
        PlayerSlot? collapsed = null;
        PlayerSlot? won = null;
        s.TowerCollapsed += p => collapsed = p;
        s.Won += p => won = p;

        // уводим башню игрока 1 вправо за 3 раунда
        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.40);

        Assert.Equal(GamePhase.Finished, s.Phase);
        Assert.Equal(PlayerSlot.One, s.CollapsedPlayer);
        Assert.Equal(PlayerSlot.One, collapsed);
        Assert.Equal(PlayerSlot.Two, s.Winner);
        Assert.Equal(PlayerSlot.Two, won);
        Assert.False(s.TryDrop());
        Assert.False(s.TryAdvanceTurn());
    }

    [Fact]
    public void Player_two_collapse_immediately_ends_game_and_player_one_wins()
    {
        var s = NewSession();
        PlayerSlot? collapsed = null;
        PlayerSlot? won = null;
        s.TowerCollapsed += p => collapsed = p;
        s.Won += p => won = p;

        // уводим башню игрока 2 вправо за 3 раунда
        PerfectTurn(s);
        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();

        PerfectTurn(s);
        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();

        PerfectTurn(s);
        DropAtTime(s, 0.40);

        Assert.Equal(GamePhase.Finished, s.Phase);
        Assert.Equal(PlayerSlot.Two, s.CollapsedPlayer);
        Assert.Equal(PlayerSlot.Two, collapsed);
        Assert.Equal(PlayerSlot.One, s.Winner);
        Assert.Equal(PlayerSlot.One, won);
    }

    [Fact]
    public void Player_can_rebalance_tilted_tower_on_third_layer()
    {
        var s = NewSession();

        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        // 3-й слой ближе к центру спасает башню
        DropAtTime(s, 0.14);

        Assert.Null(s.CollapsedPlayer);
        Assert.Null(s.Winner);
        Assert.Equal(GamePhase.Resolving, s.Phase);
        Assert.Equal(3, s.GetStack(PlayerSlot.One).Height);
    }

    [Fact]
    public void Restart_clears_collapsed_player_and_lean_ratio()
    {
        var s = NewSession();

        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);
        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);
        DropAtTime(s, 0.40);

        Assert.Equal(PlayerSlot.One, s.CollapsedPlayer);

        s.Restart();

        Assert.Null(s.CollapsedPlayer);
        Assert.Null(s.Winner);
        Assert.Equal(GamePhase.Swinging, s.Phase);
        Assert.Equal(0, s.GetLeanRatio(PlayerSlot.One));
        Assert.Equal(0, s.GetLeanRatio(PlayerSlot.Two));
    }

    [Fact]
    public void Perfect_drop_does_not_collapse_shaking_tower()
    {
        var s = NewSession();
        DropResult? lastDrop = null;
        s.Dropped += r => lastDrop = r;

        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        Assert.True(s.GetLeanRatio(PlayerSlot.One) >= 0.65);

        // идеальный бросок при сильном перекосе
        DropAtTime(s, 0.33);

        Assert.NotNull(lastDrop);
        Assert.Equal(DropOutcome.Perfect, lastDrop!.Outcome);
        Assert.Null(s.CollapsedPlayer);
        Assert.Null(s.Winner);
        Assert.Equal(GamePhase.Resolving, s.Phase);
    }

    [Fact]
    public void Exceeding_hard_reach_collapses_even_on_perfect_drop()
    {
        var s = NewSession(TestCollapseConfig(maxReach: 78));
        DropResult? lastDrop = null;
        s.Dropped += r => lastDrop = r;

        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        // идеальное попадание, но слой ушел дальше жесткого лимита
        DropAtTime(s, 0.33);

        Assert.NotNull(lastDrop);
        Assert.Equal(DropOutcome.Perfect, lastDrop!.Outcome);
        Assert.Equal(GamePhase.Finished, s.Phase);
        Assert.Equal(PlayerSlot.One, s.CollapsedPlayer);
        Assert.Equal(PlayerSlot.Two, s.Winner);
    }

    [Fact]
    public void First_five_layers_do_not_collapse_in_default_game()
    {
        var s = new GameSession(new GameConfig { StartClawAtEdge = false }, new FixedSource());

        // кладем 5 кривых слоев вправо по стандартному конфигу
        double[] swingTimes = [0.39, 0.51, 0.59, 0.60, 0.57];
        foreach (double t in swingTimes)
        {
            DropAtTime(s, t);
            Assert.Null(s.CollapsedPlayer);
            Assert.Null(s.Winner);
            Assert.Equal(GamePhase.Resolving, s.Phase);
            s.TryAdvanceTurn();
            PerfectTurn(s);
        }

        Assert.Equal(5, s.GetStack(PlayerSlot.One).Height);
    }
}
