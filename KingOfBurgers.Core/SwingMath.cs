namespace KingOfBurgers.Core;

public static class SwingMath
{
    // height = число слоёв без нижней булочки (BurgerStack.Height)
    public static double Amplitude(int height, GameConfig config) =>
        Math.Min(config.AmplitudeBase + config.AmplitudeGrowthPerLayer * height,
                 config.AmplitudeMax);

    public static double AngularSpeed(int height, GameConfig config) =>
        Math.Min(config.AngularSpeedBase + config.AngularSpeedGrowthPerLayer * height,
                 config.AngularSpeedMax);
}