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
    public double FallY => 0;

    public int GetScore(PlayerSlot p) => _scores[(int)p];
    public bool HasReachedTarget(PlayerSlot p) => GetScore(p) >= _config.TargetScore;
    public BurgerStack GetStack(PlayerSlot p) => p == PlayerSlot.One ? _stackOne : _stackTwo;

    public void Tick(double dtSeconds)
    {
        if (_phase == GamePhase.Swinging)
        {
            int h = GetStack(_current).Height;
            _swingPhase += SwingMath.AngularSpeed(h, _config) * dtSeconds;
        }
    }

    public bool TryDrop() => false;           // TODO
    public bool TryAdvanceTurn() => false;    // TODO

    public void Restart()
    {
        // TODO
    }

    public event Action<DropResult>? Dropped;
    public event Action<int>? RoundEnded;
    public event Action<PlayerSlot>? Won;
}