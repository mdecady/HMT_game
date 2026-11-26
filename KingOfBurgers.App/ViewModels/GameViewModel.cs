using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using KingOfBurgers.Core;
using ReactiveUI;

namespace KingOfBurgers.App.ViewModels;

public sealed class GameViewModel : ReactiveObject, IDisposable
{
	private readonly GameSession _session;
	private readonly Action? _onReturnToMenu;
	private readonly CompositeDisposable _disposables = new();

	private int _playerOneScore;
	private int _playerTwoScore;
	private int _roundNumber;
	private PlayerSlot _currentPlayer;
	private GamePhase _phase;
	private PlayerSlot? _winner;
	private bool _playerOneReachedTarget;
	private bool _playerTwoReachedTarget;
	private double _playerOneTowerHeightPx;
	private double _playerTwoTowerHeightPx;
	private Ingredient _currentIngredient = default!;
	private double _clawX;
	private double _fallY;
	private DropResult? _lastDropResult;
	private string _lastOutcomeText = string.Empty;

	private readonly ObservableAsPropertyHelper<bool> _isPlayerOneActive;
	private readonly ObservableAsPropertyHelper<bool> _isPlayerTwoActive;
	private readonly ObservableAsPropertyHelper<bool> _isFalling;
	private readonly ObservableAsPropertyHelper<bool> _isFinished;
	private readonly ObservableAsPropertyHelper<bool> _canDrop;
	private readonly ObservableAsPropertyHelper<string> _statusText;
	private readonly ObservableAsPropertyHelper<string> _winnerText;

	public GameViewModel(
		GameSession session,
		Action? onReturnToMenu = null,
		int targetScore = 1000)
	{
		_session = session ?? throw new ArgumentNullException(nameof(session));
		_onReturnToMenu = onReturnToMenu;
		TargetScore = targetScore;

		_isPlayerOneActive = this.WhenAnyValue(x => x.CurrentPlayer)
			.Select(p => p == PlayerSlot.One)
			.ToProperty(this, x => x.IsPlayerOneActive)
			.DisposeWith(_disposables);

		_isPlayerTwoActive = this.WhenAnyValue(x => x.CurrentPlayer)
			.Select(p => p == PlayerSlot.Two)
			.ToProperty(this, x => x.IsPlayerTwoActive)
			.DisposeWith(_disposables);

		_isFalling = this.WhenAnyValue(x => x.Phase)
			.Select(p => p == GamePhase.Falling)
			.ToProperty(this, x => x.IsFalling)
			.DisposeWith(_disposables);

		_isFinished = this.WhenAnyValue(x => x.Phase)
			.Select(p => p == GamePhase.Finished)
			.ToProperty(this, x => x.IsFinished)
			.DisposeWith(_disposables);

		_canDrop = this.WhenAnyValue(x => x.Phase)
			.Select(p => p == GamePhase.Swinging)
			.ToProperty(this, x => x.CanDrop)
			.DisposeWith(_disposables);

		_statusText = this.WhenAnyValue(x => x.Phase, x => x.CurrentPlayer, x => x.Winner)
			.Select(state => BuildStatusText(state.Item1, state.Item2, state.Item3))
			.ToProperty(this, x => x.StatusText)
			.DisposeWith(_disposables);

		_winnerText = this.WhenAnyValue(x => x.Winner)
			.Select(w => w is null ? string.Empty : $"Победил {FormatPlayerName(w.Value)}!")
			.ToProperty(this, x => x.WinnerText)
			.DisposeWith(_disposables);

		DropCommand = ReactiveCommand.Create(ExecuteDrop).DisposeWith(_disposables);
		RestartCommand = ReactiveCommand.Create(ExecuteRestart).DisposeWith(_disposables);
		ReturnToMenuCommand = ReactiveCommand.Create(() => _onReturnToMenu?.Invoke()).DisposeWith(_disposables);

		SyncFromSession();
	}

	public int TargetScore { get; }

	public int PlayerOneScore
	{
		get => _playerOneScore;
		private set => this.RaiseAndSetIfChanged(ref _playerOneScore, value);
	}

	public int PlayerTwoScore
	{
		get => _playerTwoScore;
		private set => this.RaiseAndSetIfChanged(ref _playerTwoScore, value);
	}

	public int RoundNumber
	{
		get => _roundNumber;
		private set => this.RaiseAndSetIfChanged(ref _roundNumber, value);
	}

	public PlayerSlot CurrentPlayer
	{
		get => _currentPlayer;
		private set => this.RaiseAndSetIfChanged(ref _currentPlayer, value);
	}

	public GamePhase Phase
	{
		get => _phase;
		private set => this.RaiseAndSetIfChanged(ref _phase, value);
	}

	public PlayerSlot? Winner
	{
		get => _winner;
		private set => this.RaiseAndSetIfChanged(ref _winner, value);
	}

	public bool PlayerOneReachedTarget
	{
		get => _playerOneReachedTarget;
		private set => this.RaiseAndSetIfChanged(ref _playerOneReachedTarget, value);
	}

	public bool PlayerTwoReachedTarget
	{
		get => _playerTwoReachedTarget;
		private set => this.RaiseAndSetIfChanged(ref _playerTwoReachedTarget, value);
	}

	public double PlayerOneTowerHeightPx
	{
		get => _playerOneTowerHeightPx;
		private set => this.RaiseAndSetIfChanged(ref _playerOneTowerHeightPx, value);
	}

	public double PlayerTwoTowerHeightPx
	{
		get => _playerTwoTowerHeightPx;
		private set => this.RaiseAndSetIfChanged(ref _playerTwoTowerHeightPx, value);
	}

	public Ingredient CurrentIngredient
	{
		get => _currentIngredient;
		private set => this.RaiseAndSetIfChanged(ref _currentIngredient, value);
	}

	public double ClawX
	{
		get => _clawX;
		private set => this.RaiseAndSetIfChanged(ref _clawX, value);
	}

	public double FallY
	{
		get => _fallY;
		private set => this.RaiseAndSetIfChanged(ref _fallY, value);
	}

	public DropResult? LastDropResult
	{
		get => _lastDropResult;
		private set => this.RaiseAndSetIfChanged(ref _lastDropResult, value);
	}

	public string LastOutcomeText
	{
		get => _lastOutcomeText;
		private set => this.RaiseAndSetIfChanged(ref _lastOutcomeText, value);
	}

	public bool IsPlayerOneActive => _isPlayerOneActive.Value;
	public bool IsPlayerTwoActive => _isPlayerTwoActive.Value;
	public bool IsFalling => _isFalling.Value;
	public bool IsFinished => _isFinished.Value;
	public bool CanDrop => _canDrop.Value;
	public string StatusText => _statusText.Value;
	public string WinnerText => _winnerText.Value;

	public ObservableCollection<PlacedLayer> PlayerOneLayers { get; } = new();
	public ObservableCollection<PlacedLayer> PlayerTwoLayers { get; } = new();

	public ReactiveCommand<Unit, Unit> DropCommand { get; }
	public ReactiveCommand<Unit, Unit> RestartCommand { get; }
	public ReactiveCommand<Unit, Unit> ReturnToMenuCommand { get; }

	public event Action<PlayerSlot>? InvalidActionOccurred;

	private void ExecuteDrop()
	{
		if (!_session.TryDrop())
		{
			InvalidActionOccurred?.Invoke(CurrentPlayer);
			return;
		}

		SyncFromSession();
	}

	private void ExecuteRestart()
	{
		_session.Restart();
		LastDropResult = null;
		LastOutcomeText = string.Empty;
		SyncFromSession();
	}

	private void SyncFromSession()
	{
		PlayerOneScore = _session.GetScore(PlayerSlot.One);
		PlayerTwoScore = _session.GetScore(PlayerSlot.Two);
		RoundNumber = _session.RoundNumber;
		CurrentPlayer = _session.CurrentPlayer;
		Phase = _session.Phase;
		Winner = _session.Winner;
		PlayerOneReachedTarget = _session.HasReachedTarget(PlayerSlot.One);
		PlayerTwoReachedTarget = _session.HasReachedTarget(PlayerSlot.Two);
		CurrentIngredient = _session.CurrentIngredient;
		ClawX = _session.ClawX;
		FallY = _session.FallY;

		var stackOne = _session.GetStack(PlayerSlot.One);
		var stackTwo = _session.GetStack(PlayerSlot.Two);
		PlayerOneTowerHeightPx = stackOne.TotalHeightPx;
		PlayerTwoTowerHeightPx = stackTwo.TotalHeightPx;

		SyncLayers(PlayerOneLayers, stackOne.Layers);
		SyncLayers(PlayerTwoLayers, stackTwo.Layers);
	}

	private static void SyncLayers(
		ObservableCollection<PlacedLayer> target,
		IReadOnlyList<PlacedLayer> source)
	{
		if (target.Count > source.Count ||
			(target.Count > 0 && source.Count > 0 && target[0] != source[0]))
		{
			target.Clear();
		}

		for (var i = target.Count ; i < source.Count ; i++)
		{
			target.Add(source[i]);
		}
	}

	private static string BuildStatusText(GamePhase phase, PlayerSlot currentPlayer, PlayerSlot? winner)
	{
		if (phase == GamePhase.Finished && winner is not null)
		{
			return $"Игра окончена — победил {FormatPlayerName(winner.Value)}";
		}

		return $"Ход: {FormatPlayerName(currentPlayer)}";
	}

	private static string FormatPlayerName(PlayerSlot player) =>
		player == PlayerSlot.One ? "Игрок 1" : "Игрок 2";

	public void Dispose()
	{
		_disposables.Dispose();
	}
}