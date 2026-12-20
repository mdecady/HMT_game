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

        Assert.Equal(5, r.Offset); // 25 - 20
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

        // (30 * 120 + 0 * 60) / (120 + 60) = 20
        Assert.Equal(20, stack.CenterOfMassX, precision: 6);
    }

    [Fact]
    public void Does_not_collapse_before_min_layers()
    {
        var stack = NewStack();

        // Сдвигаем первые 2 слоя далеко вправо (среднее 75 > 70), но слоёв меньше MinLayersForCollapse (3)
        stack.ResolveDrop(PlayerSlot.One, Patty, 65, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 85, _c);

        Assert.Equal(2, stack.Height);
        Assert.False(stack.IsCollapsed(_c));
    }

    [Fact]
    public void Collapses_when_center_of_mass_exceeds_limit_at_min_layers()
    {
        var stack = NewStack();

        stack.ResolveDrop(PlayerSlot.One, Patty, 65, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 85, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 85, _c);

        Assert.Equal(3, stack.Height);
        Assert.True(stack.IsCollapsed(_c));
    }

    [Fact]
    public void Counter_balancing_layer_prevents_collapse()
    {
        var stack = NewStack();

        stack.ResolveDrop(PlayerSlot.One, Patty, 65, _c);
        stack.ResolveDrop(PlayerSlot.One, Patty, 85, _c);
        // Возвращаем центр масс назад влево: (65 + 85 + 45) / 3 = 65 <= 70
        stack.ResolveDrop(PlayerSlot.One, Patty, 45, _c);

        Assert.Equal(65, stack.CenterOfMassX, precision: 6);
        Assert.False(stack.IsCollapsed(_c));
    }

    [Fact]
    public void GetLeanRatio_tracks_direction_and_limit()
    {
        var stack = NewStack();
        double limit = (_c.BunWidth / 2.0) * _c.MaxCenterOfMassRatio; // 70

        stack.ResolveDrop(PlayerSlot.One, Patty, -limit / 2.0, _c);

        Assert.Equal(-0.5, stack.GetLeanRatio(_c), precision: 6);
    }
}