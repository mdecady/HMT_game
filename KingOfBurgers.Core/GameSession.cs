namespace KingOfBurgers.Core;

public class GameSession
{
    private readonly GameConfig _config;
    private readonly IIngredientSource _source;
    private BurgerStack _stackOne;
    private BurgerStack _stackTwo;
    private Ingredient _currentIngredient;
    private GamePhase _phase = GamePhase.Swinging;
    private PlayerSlot _current = PlayerSlot.One;
    private int _round = 1;
    private PlayerSlot? _winner;
    private PlayerSlot? _collapsedPlayer;
    private double _swingPhase;
    private readonly int[] _scores = new int[2];

    private double _dropX;
    private double _fallY;
    private double _fallVelocity;

    public GameSession(GameConfig config, IIngredientSource source)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(source);

        _config = config;
        _source = source;

        var bun = new Ingredient(IngredientType.Bun, config.BunWidth, config.BunHeight);
        _stackOne = new BurgerStack(bun);
        _stackTwo = new BurgerStack(bun);
        _swingPhase = InitialSwingPhase(PlayerSlot.One);
        _currentIngredient = source.Next();
    }

    public GamePhase Phase => _phase;
    public PlayerSlot CurrentPlayer => _current;
    public int RoundNumber => _round;
    public PlayerSlot? Winner => _winner;
    public PlayerSlot? CollapsedPlayer => _collapsedPlayer;

    public Ingredient CurrentIngredient => _currentIngredient;
    // координата клешни по синусоиде
    public double ClawX
    {
        get
        {
            if (_phase != GamePhase.Swinging)
                return _dropX;

            int h = GetStack(_current).Height;
            return SwingMath.Amplitude(h, _config) * Math.Sin(_swingPhase);
        }
    }
    public double FallY => _fallY;

    // очки, проверка цели, стек и перекос игрока
    public int GetScore(PlayerSlot p) => _scores[(int)p];
    public bool HasReachedTarget(PlayerSlot p) => GetScore(p) >= _config.TargetScore;
    public BurgerStack GetStack(PlayerSlot p) => p == PlayerSlot.One ? _stackOne : _stackTwo;
    public double GetLeanRatio(PlayerSlot p) => GetStack(p).GetLeanRatio(_config);

    // обновление качания и падения за шаг времени
    public void Tick(double dtSeconds)
    {
        if (dtSeconds <= 0 || double.IsNaN(dtSeconds) || double.IsInfinity(dtSeconds))
            return;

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

    // приземление ингредиента, начисление очков и проверка падения башни
    private void Land(BurgerStack stack, double landingY)
    {
        double previousLeanAbs = Math.Abs(stack.GetLeanRatio(_config));
        var result = stack.ResolveDrop(_current, _currentIngredient, _dropX, _config);

        int i = (int)_current;
        _scores[i] = Math.Max(0, _scores[i] + result.ScoreDelta);

        _fallY = landingY;

        double newLeanAbs = Math.Abs(stack.GetLeanRatio(_config));
        bool hardCollapse = stack.IsHardCollapsed(_config);
        bool softCollapse = stack.IsCollapsed(_config) && result.Outcome != DropOutcome.Perfect && newLeanAbs > previousLeanAbs;

        // при критическом вылете падает всегда, иначе идеальный или выравнивающий бросок спасает
        if (result.Placed is not null && (hardCollapse || softCollapse))
        {
            var loser = _current;
            var winner = loser == PlayerSlot.One ? PlayerSlot.Two : PlayerSlot.One;
            _collapsedPlayer = loser;
            _winner = winner;
            _phase = GamePhase.Finished;

            Dropped?.Invoke(result);
            TowerCollapsed?.Invoke(loser);
            Won?.Invoke(winner);
            return;
        }

        _phase = GamePhase.Resolving;
        Dropped?.Invoke(result);
    }

    // запуск сброса ингредиента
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

    // переход хода или закрытие раунда
    public bool TryAdvanceTurn()
    {
        if (_phase != GamePhase.Resolving)
            return false;

        if (_current == PlayerSlot.One)
        {
            StartTurn(PlayerSlot.Two);
            return true;
        }

        RoundEnded?.Invoke(_round);

        var winner = DetermineWinner();
        if (winner != null)
        {
            _winner = winner;
            _phase = GamePhase.Finished;
            Won?.Invoke(winner.Value);
            return true;
        }

        _round++;
        StartTurn(PlayerSlot.One);
        return true;
    }

    // подготовка нового хода
    private void StartTurn(PlayerSlot player)
    {
        _current = player;
        _swingPhase = InitialSwingPhase(player);
        _dropX = 0;
        _fallY = 0;
        _fallVelocity = 0;
        _currentIngredient = _source.Next();
        _phase = GamePhase.Swinging;
    }

    // стартуем с края, чтобы нельзя было кликать сразу в центре
    private double InitialSwingPhase(PlayerSlot player)
    {
        if (!_config.StartClawAtEdge)
            return 0;

        return (_round + (int)player) % 2 == 1 ? -Math.PI / 2.0 : Math.PI / 2.0;
    }

    // определение победителя по очкам
    private PlayerSlot? DetermineWinner()
    {
        bool one = HasReachedTarget(PlayerSlot.One);
        bool two = HasReachedTarget(PlayerSlot.Two);

        if (!one && !two) return null;
        if (one && !two) return PlayerSlot.One;
        if (two && !one) return PlayerSlot.Two;

        if (_scores[0] > _scores[1]) return PlayerSlot.One;
        if (_scores[1] > _scores[0]) return PlayerSlot.Two;
        return null;
    }

    // сброс игры для реванша
    public void Restart()
    {
        var bun = new Ingredient(IngredientType.Bun, _config.BunWidth, _config.BunHeight);
        _stackOne = new BurgerStack(bun);
        _stackTwo = new BurgerStack(bun);
        Array.Clear(_scores);

        _round = 1;
        _winner = null;
        _collapsedPlayer = null;
        _fallY = 0;
        _fallVelocity = 0;
        StartTurn(PlayerSlot.One);
    }

    public event Action<DropResult>? Dropped;
    public event Action<int>? RoundEnded;
    public event Action<PlayerSlot>? TowerCollapsed;
    public event Action<PlayerSlot>? Won;

    
}