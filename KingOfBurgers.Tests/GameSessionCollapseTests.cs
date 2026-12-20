using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class GameSessionCollapseTests
{
    private static GameSession NewSession(GameConfig? config = null) =>
        new(config ?? new GameConfig(), new FixedSource());

    private static void Land(GameSession s)
    {
        for (int i = 0; i < 1000 && s.Phase == GamePhase.Falling; i++)
            s.Tick(0.016);
    }

    private static void PerfectTurn(GameSession s)
    {
        s.TryDrop();
        Land(s);
        s.TryAdvanceTurn();
    }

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

        // Раунд 1: игрок 1 ставит вправо (~+59), игрок 2 по центру
        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        // Раунд 2: игрок 1 уходит дальше вправо (~+76), игрок 2 по центру
        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        // Раунд 3: игрок 1 ставит 3-й слой ещё правее (~+93) -> центр масс > 70 -> падение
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

        // Раунд 1: игрок 1 по центру, игрок 2 вправо
        PerfectTurn(s);
        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();

        // Раунд 2: игрок 1 по центру, игрок 2 дальше вправо
        PerfectTurn(s);
        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();

        // Раунд 3: игрок 1 по центру, игрок 2 ставит 3-й слой вправо и роняет башню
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

        // Два сдвига вправо (~+59 и ~+76)
        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        // Третий слой возвращаем ближе к центру (~+36): башня спасается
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

        // Два сдвига вправо (~+59 и ~+76): башня уже в опасной зоне тряски (>= 0.65)
        DropAtTime(s, 0.30);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        DropAtTime(s, 0.35);
        s.TryAdvanceTurn();
        PerfectTurn(s);

        Assert.True(s.GetLeanRatio(PlayerSlot.One) >= 0.65);

        // Третий слой игрок 1 попадает ИДЕАЛЬНО (Perfect) по верху (~+79.8): башня не должна падать
        DropAtTime(s, 0.33);

        Assert.NotNull(lastDrop);
        Assert.Equal(DropOutcome.Perfect, lastDrop!.Outcome);
        Assert.Null(s.CollapsedPlayer);
        Assert.Null(s.Winner);
        Assert.Equal(GamePhase.Resolving, s.Phase);
    }
}
