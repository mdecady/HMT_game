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
}