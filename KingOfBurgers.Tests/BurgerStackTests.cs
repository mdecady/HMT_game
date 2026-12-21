using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class BurgerStackTests
{
    private readonly GameConfig _c = new();
    private static Ingredient Patty => new(IngredientType.Patty, 100, 20);

    private BurgerStack NewStack() =>
        new(new Ingredient(IngredientType.Bun, _c.BunWidth, _c.BunHeight));

    [Fact]
    public void Centered_drop_adds_layer_on_top_of_bun()
    {
        var stack = NewStack();

        var r = stack.ResolveDrop(PlayerSlot.One, Patty, 0, _c);

        Assert.Equal(DropOutcome.Perfect, r.Outcome);
        Assert.NotNull(r.Placed);
        Assert.Equal(1, stack.Height);
        Assert.Equal(_c.BunHeight, r.Placed!.BottomY);
    }

    [Fact]
    public void Miss_does_not_add_layer()
    {
        var stack = NewStack();

        var r = stack.ResolveDrop(PlayerSlot.One, Patty, 200, _c);

        Assert.Equal(DropOutcome.Miss, r.Outcome);
        Assert.Null(r.Placed);
        Assert.Equal(0, stack.Height);
    }

    [Fact]
    public void Offset_is_measured_from_top_layer_center()
    {
        var stack = NewStack();
        stack.ResolveDrop(PlayerSlot.One, Patty, 20, _c); // слой лёг со сдвигом 20

        var r = stack.ResolveDrop(PlayerSlot.One, Patty, 25, _c);

        Assert.Equal(5, r.Offset);
    }

    [Fact]
    public void CenterOfMassX_is_zero_when_only_bun_exists()
    {
        var stack = NewStack();
        Assert.Equal(0, stack.CenterOfMassX);
        Assert.False(stack.IsCollapsed(_c));
    }

    [Fact]
    public void CenterOfMassX_weights_layers_by_width()
    {
        var stack = NewStack();
        var wide = new Ingredient(IngredientType.Patty, 120, 20);
        var narrow = new Ingredient(IngredientType.Pickle, 60, 20);

        stack.ResolveDrop(PlayerSlot.One, wide, 30, _c);
        stack.ResolveDrop(PlayerSlot.One, narrow, 0, _c);

        Assert.Equal(20, stack.CenterOfMassX, precision: 6);
    }

    [Fact]
    public void Does_not_collapse_before_min_layers()
    {
        var stack = NewStack();

        // меньше 6 слоев — падать еще не должно
        stack.ResolveDrop(PlayerSlot.One, Patty, 65, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);

        Assert.Equal(5, stack.Height);
        Assert.False(stack.IsCollapsed(_c));
    }

    [Fact]
    public void Collapses_when_center_of_mass_exceeds_limit_at_min_layers()
    {
        var stack = NewStack();

        stack.ResolveDrop(PlayerSlot.One, Patty, 65, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 95, _c);

        Assert.Equal(6, stack.Height);
        Assert.True(stack.IsCollapsed(_c));
    }

    [Fact]
    public void Counter_balancing_layer_prevents_collapse()
    {
        var stack = NewStack();

        stack.ResolveDrop(PlayerSlot.One, Patty, 65, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 90, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 100, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 100, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 100, _c);
        // выравниваем центр масс обратно (510 / 6 = 85 <= 87.5)
        stack.ResolveDrop(PlayerSlot.One, Patty, 55, _c);

        Assert.Equal(85, stack.CenterOfMassX, precision: 6);
        Assert.False(stack.IsCollapsed(_c));
    }

    [Fact]
    public void GetLeanRatio_tracks_direction_and_limit()
    {
        var stack = NewStack();
        double limit = (_c.BunWidth / 2.0) * _c.MaxCenterOfMassRatio;

        stack.ResolveDrop(PlayerSlot.One, Patty, -limit / 2.0, _c);

        Assert.Equal(-0.5, stack.GetLeanRatio(_c), precision: 6);
    }

    [Fact]
    public void S_curve_still_collapses_when_reaching_past_screen_edge()
    {
        var stack = NewStack();

        // сначала сдвинулись влево, потом ушли далеко к правому краю (> 150)
        stack.ResolveDrop(PlayerSlot.One, Patty, -50, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, -50, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, -10, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 35, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 80, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 125, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 155, _c);

        Assert.True(stack.IsCollapsed(_c));
        Assert.True(stack.IsHardCollapsed(_c));
    }

    [Fact]
    public void Exceeding_max_tower_reach_triggers_hard_collapse()
    {
        var stack = NewStack();

        stack.ResolveDrop(PlayerSlot.One, Patty, 40, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 80, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 115, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 130, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 140, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 155, _c);

        Assert.True(stack.IsCollapsed(_c));
        Assert.True(stack.IsHardCollapsed(_c));
    }
}