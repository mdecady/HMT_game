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

    [Fact]
    public void Never_returns_same_type_twice_in_a_row()
    {
        var source = new RandomIngredientSource(_c, new Random(123));
        var prev = source.Next().Type;

        for (int i = 0; i < 200; i++)
        {
            var current = source.Next().Type;
            Assert.NotEqual(prev, current);
            prev = current;
        }
    }

    [Fact]
    public void Every_six_ingredients_contain_all_six_types()
    {
        var source = new RandomIngredientSource(_c, new Random(99));

        for (int round = 0; round < 10; round++)
        {
            var seen = new HashSet<IngredientType>();
            for (int i = 0; i < 6; i++)
                seen.Add(source.Next().Type);

            Assert.Equal(6, seen.Count);
        }
    }
}