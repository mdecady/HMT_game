namespace KingOfBurgers.Core;

public static class SwingMath
{
    // расчет амплитуды по формуле
    public static double Amplitude(int height, GameConfig config) =>
        Math.Min(config.AmplitudeBase + config.AmplitudeGrowthPerLayer * height,
                 config.AmplitudeMax);

    // расчет угловой скорости по формуле
    public static double AngularSpeed(int height, GameConfig config) =>
        Math.Min(config.AngularSpeedBase + config.AngularSpeedGrowthPerLayer * height,
                 config.AngularSpeedMax);
}