using KingOfBurgers.Core;

namespace KingOfBurgers.Tests;

public class SwingMathTests
{
    private readonly GameConfig _c = new();

    [Fact]
    public void Amplitude_starts_at_base() =>
        Assert.Equal(_c.AmplitudeBase, SwingMath.Amplitude(0, _c));

    [Fact]
    public void Amplitude_grows_with_height() =>
        Assert.Equal(_c.AmplitudeBase + _c.AmplitudeGrowthPerLayer * 5, SwingMath.Amplitude(5, _c));

    [Fact]
    public void Amplitude_is_capped() =>
        Assert.Equal(220, SwingMath.Amplitude(1000, _c));

    [Fact]
    public void AngularSpeed_is_capped() =>
        Assert.Equal(4.5, SwingMath.AngularSpeed(1000, _c));
}