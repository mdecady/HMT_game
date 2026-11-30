namespace KingOfBurgers.Core;

public class GameSession
{
    private readonly GameConfig _config;
    private readonly IIngredientSource _source;
    private readonly BurgerStack _stackOne;
    private readonly BurgerStack _stackTwo;
    private Ingredient _currentIngredient;
    private GamePhase _phase = GamePhase.Swinging;
    private PlayerSlot _current = PlayerSlot.One;
    private int _round = 1;
    private PlayerSlot? _winner;
    private double _swingPhase;
    private readonly int[] _scores = new int[2];

    private double _dropX;
    private double _fallY;
    private double _fallVelocity;

    public GameSession(GameConfig config, IIngredientSource source)
    {
        _config = config;
        _source = source;

        var bun = new Ingredient(IngredientType.Bun, config.BunWidth, config.BunHeight);
        _stackOne = new BurgerStack(bun);
        _stackTwo = new BurgerStack(bun);
        _currentIngredient = source.Next();

    }

    public GamePhase Phase => _phase;
    public PlayerSlot CurrentPlayer => _current;
    public int RoundNumber => _round;
    public PlayerSlot? Winner => _winner;

    public Ingredient CurrentIngredient => _currentIngredient;
    public double ClawX
    {
        get
        {
            int h = GetStack(_current).Height;
            return SwingMath.Amplitude(h, _config) * Math.Sin(_swingPhase);
        }
    }
    public double FallY => _fallY;

    public int GetScore(PlayerSlot p) => _scores[(int)p];
    public bool HasReachedTarget(PlayerSlot p) => GetScore(p) >= _config.TargetScore;
    public BurgerStack GetStack(PlayerSlot p) => p == PlayerSlot.One ? _stackOne : _stackTwo;

    public void Tick(double dtSeconds)
    {
        var stack = GetStack(_current);

        if (_phase == GamePhase.Swinging)
        {
            _swingPhase += SwingMath.AngularSpeed(stack.Height, _config) * dtSeconds;
        }
        else if (_phase == GamePhase.Falling)
        {
            _fallVelocity += _config.Gravity * dtSeconds;
            _fallY -= _fallVelocity * dtSeconds;

            double landingY = stack.Top.BottomY + stack.Top.Ingredient.Height;
            if (_fallY <= landingY)
                Land(stack, landingY);
        }
    }

    private void Land(BurgerStack stack, double landingY)
    {
        var result = stack.ResolveDrop(_current, _currentIngredient, _dropX, _config);

        int i = (int)_current;
        _scores[i] = Math.Max(0, _scores[i] + result.ScoreDelta);

        _fallY = landingY;
        _phase = GamePhase.Resolving;
        Dropped?.Invoke(result);
    }

    public bool TryDrop()
    {
        if (_phase != GamePhase.Swinging)
            return false;

        var stack = GetStack(_current);
        _dropX = ClawX;
        _fallVelocity = 0;
        _fallY = stack.Top.BottomY + stack.Top.Ingredient.Height + _config.DropStartHeight;
        _phase = GamePhase.Falling;
        return true;
    }
    public bool TryAdvanceTurn() => false;    // TODO

    public void Restart()
    {
        // TODO
    }

    public event Action<DropResult>? Dropped;
    public event Action<int>? RoundEnded;
    public event Action<PlayerSlot>? Won;

    
}