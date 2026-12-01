using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class RandomIngredientSourceTests
{
    private readonly GameConfig _c = new();

    [Fact]
    public void Never_returns_bun_and_stays_in_ranges()
    {
        var source = new RandomIngredientSource(_c, new Random(42));

        for (int i = 0; i < 500; i++)
        {
            var ing = source.Next();

            Assert.NotEqual(IngredientType.Bun, ing.Type);
            Assert.InRange(ing.Width, _c.IngredientMinWidth, _c.IngredientMaxWidth);
            Assert.InRange(ing.Height, _c.IngredientMinHeight, _c.IngredientMaxHeight);
        }
    }

    [Fact]
    public void Same_seed_gives_same_sequence()
    {
        var a = new RandomIngredientSource(_c, new Random(7));
        var b = new RandomIngredientSource(_c, new Random(7));

        for (int i = 0; i < 20; i++)
            Assert.Equal(a.Next(), b.Next());
    }
}