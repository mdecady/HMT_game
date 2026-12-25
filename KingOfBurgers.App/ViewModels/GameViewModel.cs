using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using KingOfBurgers.App.Services;
using KingOfBurgers.Core;
using ReactiveUI;

namespace KingOfBurgers.App.ViewModels;

public sealed class GameViewModel : ReactiveObject, IDisposable
{
	private const double MaxDeltaSeconds = 0.05;
	private static readonly TimeSpan TurnAdvanceDelay = TimeSpan.FromMilliseconds(700);
	private static readonly TimeSpan VictoryOverlayDelay = TimeSpan.FromMilliseconds(1100);

	private readonly GameSession _session;
	private readonly ISoundService _soundService;
	private readonly IScoreStorage _scoreStorage;
	private readonly Action? _onReturnToMenu;
	private readonly object _sessionLock = new();
	private readonly Stopwatch _tickWatch = new();
	private readonly CompositeDisposable _disposables = new();
	private readonly SerialDisposable _loopDisposable = new();
	private readonly SerialDisposable _advanceTurnDisposable = new();
	private readonly SerialDisposable _victoryOverlayDisposable = new();

	private int _playerOneScore;
	private int _playerTwoScore;
	private int _roundNumber;
	private PlayerSlot _currentPlayer;
	private GamePhase _phase;
	private PlayerSlot? _winner;
	private PlayerSlot? _collapsedPlayer;
	private bool _isVictoryOverlayVisible;
	private bool _playerOneReachedTarget;
	private bool _playerTwoReachedTarget;
	private double _playerOneTowerHeightPx;
	private double _playerTwoTowerHeightPx;
	private double _playerOneLeanRatio;
	private double _playerTwoLeanRatio;
	private Ingredient _currentIngredient = default!;
	private double _clawX;
	private double _fallY;
	private double _fallProgress;
	private DropResult? _lastDropResult;
	private string _lastOutcomeText = string.Empty;
	private string _playerOneName = "Игрок 1";
	private string _playerTwoName = "Игрок 2";

	private readonly ObservableAsPropertyHelper<bool> _isPlayerOneActive;
	private readonly ObservableAsPropertyHelper<bool> _isPlayerTwoActive;
	private readonly ObservableAsPropertyHelper<bool> _isFalling;
	private readonly ObservableAsPropertyHelper<bool> _isFinished;
	private readonly ObservableAsPropertyHelper<bool> _canDrop;
	private readonly ObservableAsPropertyHelper<bool> _isTowerCollapsed;
	private readonly ObservableAsPropertyHelper<string> _statusText;
	private readonly ObservableAsPropertyHelper<string> _winnerText;
	private readonly ObservableAsPropertyHelper<string> _victoryReasonText;

	public GameViewModel(
		GameSession session,
		ISoundService soundService,
		IScoreStorage scoreStorage,
		Action? onReturnToMenu = null,
		int targetScore = 1000,
		double dropStartHeight = 300)
	{
		_session = session ?? throw new ArgumentNullException(nameof(session));
		_soundService = soundService ?? throw new ArgumentNullException(nameof(soundService));
		_scoreStorage = scoreStorage ?? throw new ArgumentNullException(nameof(scoreStorage));
		_onReturnToMenu = onReturnToMenu;
		TargetScore = targetScore;
		DropStartHeight = dropStartHeight;

		_loopDisposable.DisposeWith(_disposables);
		_advanceTurnDisposable.DisposeWith(_disposables);
		_victoryOverlayDisposable.DisposeWith(_disposables);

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

		_isTowerCollapsed = this.WhenAnyValue(x => x.CollapsedPlayer)
			.Select(player => player is not null)
			.ToProperty(this, x => x.IsTowerCollapsed)
			.DisposeWith(_disposables);

		_statusText = this.WhenAnyValue(
				x => x.Phase,
				x => x.CurrentPlayer,
				x => x.Winner,
				x => x.PlayerOneName,
				x => x.PlayerTwoName)
			.Select(_ => BuildStatusText())
			.ToProperty(this, x => x.StatusText)
			.DisposeWith(_disposables);

		_winnerText = this.WhenAnyValue(
				x => x.Winner,
				x => x.PlayerOneName,
				x => x.PlayerTwoName)
			.Select(state => state.Item1 is null
				? string.Empty
				: $"Победил {FormatPlayerName(state.Item1.Value)}!")
			.ToProperty(this, x => x.WinnerText)
			.DisposeWith(_disposables);

		_victoryReasonText = this.WhenAnyValue(
				x => x.CollapsedPlayer,
				x => x.PlayerOneName,
				x => x.PlayerTwoName)
			.Select(_ => BuildVictoryReasonText())
			.ToProperty(this, x => x.VictoryReasonText)
			.DisposeWith(_disposables);

		DropCommand = ReactiveCommand.Create(ExecuteDrop).DisposeWith(_disposables);
		RestartCommand = ReactiveCommand.Create(ExecuteRestart).DisposeWith(_disposables);
		ReturnToMenuCommand = ReactiveCommand.Create(ExecuteReturnToMenu).DisposeWith(_disposables);

		Observable.FromEvent<DropResult>(
				handler => _session.Dropped += handler,
				handler => _session.Dropped -= handler)
			.ObserveOn(RxApp.MainThreadScheduler)
			.Subscribe(OnDropped)
			.DisposeWith(_disposables);

		Observable.FromEvent<PlayerSlot>(
				handler => _session.TowerCollapsed += handler,
				handler => _session.TowerCollapsed -= handler)
			.ObserveOn(RxApp.MainThreadScheduler)
			.Subscribe(OnTowerCollapsed)
			.DisposeWith(_disposables);

		Observable.FromEvent<PlayerSlot>(
				handler => _session.Won += handler,
				handler => _session.Won -= handler)
			.ObserveOn(RxApp.MainThreadScheduler)
			.Subscribe(OnWon)
			.DisposeWith(_disposables);

		ApplySnapshot(CaptureSnapshot());
	}

	public int TargetScore { get; }
	public double DropStartHeight { get; }

	public string PlayerOneName
	{
		get => _playerOneName;
		private set => this.RaiseAndSetIfChanged(ref _playerOneName, value);
	}

	public string PlayerTwoName
	{
		get => _playerTwoName;
		private set => this.RaiseAndSetIfChanged(ref _playerTwoName, value);
	}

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

	public PlayerSlot? CollapsedPlayer
	{
		get => _collapsedPlayer;
		private set => this.RaiseAndSetIfChanged(ref _collapsedPlayer, value);
	}

	public bool IsVictoryOverlayVisible
	{
		get => _isVictoryOverlayVisible;
		private set => this.RaiseAndSetIfChanged(ref _isVictoryOverlayVisible, value);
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

	public double PlayerOneLeanRatio
	{
		get => _playerOneLeanRatio;
		private set => this.RaiseAndSetIfChanged(ref _playerOneLeanRatio, value);
	}

	public double PlayerTwoLeanRatio
	{
		get => _playerTwoLeanRatio;
		private set => this.RaiseAndSetIfChanged(ref _playerTwoLeanRatio, value);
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

	public double FallProgress
	{
		get => _fallProgress;
		private set => this.RaiseAndSetIfChanged(ref _fallProgress, value);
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
	public bool IsTowerCollapsed => _isTowerCollapsed.Value;
	public string StatusText => _statusText.Value;
	public string WinnerText => _winnerText.Value;
	public string VictoryReasonText => _victoryReasonText.Value;

	public ObservableCollection<PlacedLayer> PlayerOneLayers { get; } = new();
	public ObservableCollection<PlacedLayer> PlayerTwoLayers { get; } = new();

	public ReactiveCommand<Unit, Unit> DropCommand { get; }
	public ReactiveCommand<Unit, Unit> RestartCommand { get; }
	public ReactiveCommand<Unit, Unit> ReturnToMenuCommand { get; }

	public event Action<PlayerSlot>? InvalidActionOccurred;

	public void SetPlayerNames(string playerOneName, string playerTwoName)
	{
		PlayerOneName = string.IsNullOrWhiteSpace(playerOneName) ? "Игрок 1" : playerOneName.Trim();
		PlayerTwoName = string.IsNullOrWhiteSpace(playerTwoName) ? "Игрок 2" : playerTwoName.Trim();
	}

	public void StartLoop()
	{
		lock (_sessionLock)
		{
			_tickWatch.Restart();
		}

		_loopDisposable.Disposable = Observable
			.Interval(TimeSpan.FromMilliseconds(16), TaskPoolScheduler.Default)
			.Select(_ => TickOnBackground())
			.Where(snapshot => snapshot is not null)
			.ObserveOn(RxApp.MainThreadScheduler)
			.Subscribe(snapshot => ApplySnapshot(snapshot!));
	}

	public void StopLoop()
	{
		_loopDisposable.Disposable = Disposable.Empty;
		_advanceTurnDisposable.Disposable = Disposable.Empty;
		_victoryOverlayDisposable.Disposable = Disposable.Empty;
		IsVictoryOverlayVisible = false;
		lock (_sessionLock)
		{
			_tickWatch.Stop();
		}
	}

	private SessionSnapshot? TickOnBackground()
	{
		lock (_sessionLock)
		{
			var dt = _tickWatch.Elapsed.TotalSeconds;
			_tickWatch.Restart();

			if (_session.Phase is not (GamePhase.Swinging or GamePhase.Falling))
			{
				return null;
			}

			dt = Math.Clamp(dt, 0.0, MaxDeltaSeconds);
			_session.Tick(dt);
			return CaptureSnapshotUnlocked();
		}
	}

	private void ExecuteDrop()
	{
		SessionSnapshot? snapshot = null;

		lock (_sessionLock)
		{
			if (_session.TryDrop())
			{
				snapshot = CaptureSnapshotUnlocked();
			}
		}

		if (snapshot is null)
		{
			_ = _soundService.PlayAsync(SoundEffect.InvalidAction);
			InvalidActionOccurred?.Invoke(CurrentPlayer);
			return;
		}

		_ = _soundService.PlayAsync(SoundEffect.Drop);
		ApplySnapshot(snapshot);
	}

	private void ExecuteRestart()
	{
		_advanceTurnDisposable.Disposable = Disposable.Empty;
		_victoryOverlayDisposable.Disposable = Disposable.Empty;
		IsVictoryOverlayVisible = false;

		SessionSnapshot snapshot;
		lock (_sessionLock)
		{
			_session.Restart();
			_tickWatch.Restart();
			snapshot = CaptureSnapshotUnlocked();
		}

		LastDropResult = null;
		LastOutcomeText = string.Empty;
		ApplySnapshot(snapshot);
		StartLoop();
	}

	private void ExecuteReturnToMenu()
	{
		StopLoop();
		_onReturnToMenu?.Invoke();
	}

	private void OnDropped(DropResult result)
	{
		var snapshot = CaptureSnapshot();

		LastDropResult = result;
		LastOutcomeText = FormatOutcomeText(result);

		if (snapshot.CollapsedPlayer is null)
			_ = _soundService.PlayAsync(MapOutcomeSound(result.Outcome));

		ApplySnapshot(snapshot);

		if (snapshot.Phase == GamePhase.Resolving)
			_advanceTurnDisposable.Disposable = Observable.Timer(TurnAdvanceDelay, RxApp.MainThreadScheduler).Subscribe(_ => AdvanceTurn());
	}

	private void OnTowerCollapsed(PlayerSlot collapsedPlayer)
	{
		_advanceTurnDisposable.Disposable = Disposable.Empty;
		_ = _soundService.PlayAsync(SoundEffect.Miss);
		ApplySnapshot(CaptureSnapshot());
	}

	private void AdvanceTurn()
	{
		SessionSnapshot? snapshot = null;

		lock (_sessionLock)
		{
			if (_session.TryAdvanceTurn())
			{
				_tickWatch.Restart();
				snapshot = CaptureSnapshotUnlocked();
			}
		}

		if (snapshot is not null)
		{
			ApplySnapshot(snapshot);
		}
	}

	private void OnWon(PlayerSlot winner)
	{
		_advanceTurnDisposable.Disposable = Disposable.Empty;

		var snapshot = CaptureSnapshot();
		ApplySnapshot(snapshot);

		if (snapshot.CollapsedPlayer is null)
		{
			_ = _soundService.PlayAsync(SoundEffect.Win);
		}

		var record = new ScoreRecord(
			PlayedAtUtc: DateTime.UtcNow,
			Winner: winner,
			WinnerName: FormatPlayerName(winner),
			PlayerOneScore: snapshot.PlayerOneScore,
			PlayerTwoScore: snapshot.PlayerTwoScore,
			RoundsPlayed: snapshot.RoundNumber);

		_ = SaveRecordSafeAsync(record);

		_victoryOverlayDisposable.Disposable = Observable
			.Timer(VictoryOverlayDelay, RxApp.MainThreadScheduler)
			.Subscribe(_ =>
			{
				if (Phase == GamePhase.Finished)
				{
					IsVictoryOverlayVisible = true;
				}
			});
	}

	private async Task SaveRecordSafeAsync(ScoreRecord record)
	{
		try
		{
			await _scoreStorage.SaveRecordAsync(record).ConfigureAwait(false);
		}
		catch
		{
			// Ошибка записи на диск не должна ронять игру
		}
	}

	private SessionSnapshot CaptureSnapshot()
	{
		lock (_sessionLock)
		{
			return CaptureSnapshotUnlocked();
		}
	}

	private SessionSnapshot CaptureSnapshotUnlocked()
	{
		var stackOne = _session.GetStack(PlayerSlot.One);
		var stackTwo = _session.GetStack(PlayerSlot.Two);
		var activeStack = _session.CurrentPlayer == PlayerSlot.One ? stackOne : stackTwo;
		var fallProgress = CalculateFallProgress(_session.Phase, _session.FallY, activeStack);

		return new SessionSnapshot(
			_session.GetScore(PlayerSlot.One),
			_session.GetScore(PlayerSlot.Two),
			_session.RoundNumber,
			_session.CurrentPlayer,
			_session.Phase,
			_session.Winner,
			_session.CollapsedPlayer,
			_session.HasReachedTarget(PlayerSlot.One),
			_session.HasReachedTarget(PlayerSlot.Two),
			stackOne.TotalHeightPx,
			stackTwo.TotalHeightPx,
			_session.GetLeanRatio(PlayerSlot.One),
			_session.GetLeanRatio(PlayerSlot.Two),
			stackOne.Layers.ToArray(),
			stackTwo.Layers.ToArray(),
			_session.CurrentIngredient,
			_session.ClawX,
			_session.FallY,
			fallProgress);
	}

	private double CalculateFallProgress(GamePhase phase, double fallY, BurgerStack activeStack)
	{
		if (phase == GamePhase.Resolving)
		{
			return 1.0;
		}

		if (phase != GamePhase.Falling || DropStartHeight <= 0)
		{
			return 0.0;
		}

		var landingY = activeStack.Top.BottomY + activeStack.Top.Ingredient.Height;
		var remaining = fallY - landingY;
		return Math.Clamp(1.0 - (remaining / DropStartHeight), 0.0, 1.0);
	}

	private void ApplySnapshot(SessionSnapshot snapshot)
	{
		PlayerOneScore = snapshot.PlayerOneScore;
		PlayerTwoScore = snapshot.PlayerTwoScore;
		RoundNumber = snapshot.RoundNumber;
		CurrentPlayer = snapshot.CurrentPlayer;
		Phase = snapshot.Phase;
		Winner = snapshot.Winner;
		CollapsedPlayer = snapshot.CollapsedPlayer;
		PlayerOneReachedTarget = snapshot.PlayerOneReachedTarget;
		PlayerTwoReachedTarget = snapshot.PlayerTwoReachedTarget;
		PlayerOneTowerHeightPx = snapshot.PlayerOneTowerHeightPx;
		PlayerTwoTowerHeightPx = snapshot.PlayerTwoTowerHeightPx;
		PlayerOneLeanRatio = snapshot.PlayerOneLeanRatio;
		PlayerTwoLeanRatio = snapshot.PlayerTwoLeanRatio;
		CurrentIngredient = snapshot.CurrentIngredient;
		ClawX = snapshot.ClawX;
		FallY = snapshot.FallY;
		FallProgress = snapshot.FallProgress;

		if (snapshot.Phase != GamePhase.Finished)
		{
			IsVictoryOverlayVisible = false;
		}

		SyncLayers(PlayerOneLayers, snapshot.PlayerOneLayers);
		SyncLayers(PlayerTwoLayers, snapshot.PlayerTwoLayers);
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

	private static SoundEffect MapOutcomeSound(DropOutcome outcome) => outcome switch
	{
		DropOutcome.Perfect => SoundEffect.Perfect,
		DropOutcome.Good => SoundEffect.Good,
		DropOutcome.Poor => SoundEffect.Poor,
		DropOutcome.Miss => SoundEffect.Miss,
		_ => SoundEffect.Good
	};

	private static string FormatOutcomeText(DropResult result) => result.Outcome switch
	{
		DropOutcome.Perfect => $"Идеально! +{result.ScoreDelta}",
		DropOutcome.Good => $"Хорошо! +{result.ScoreDelta}",
		DropOutcome.Poor => $"Неровно +{result.ScoreDelta}",
		DropOutcome.Miss => $"Мимо! {result.ScoreDelta}",
		_ => string.Empty
	};

	private string BuildStatusText()
	{
		if (Phase == GamePhase.Finished && Winner is not null)
		{
			return $"Игра окончена — победил {FormatPlayerName(Winner.Value)}";
		}

		return $"Ход: {FormatPlayerName(CurrentPlayer)}";
	}

	private string BuildVictoryReasonText() => CollapsedPlayer is not null
		? $"Башня игрока {FormatPlayerName(CollapsedPlayer.Value)} не выдержала и рухнула!"
		: $"Набрано {TargetScore}+ очков!";

	private string FormatPlayerName(PlayerSlot player) =>
		player == PlayerSlot.One ? PlayerOneName : PlayerTwoName;

	public void Dispose()
	{
		_disposables.Dispose();
	}

	private sealed record SessionSnapshot(
		int PlayerOneScore,
		int PlayerTwoScore,
		int RoundNumber,
		PlayerSlot CurrentPlayer,
		GamePhase Phase,
		PlayerSlot? Winner,
		PlayerSlot? CollapsedPlayer,
		bool PlayerOneReachedTarget,
		bool PlayerTwoReachedTarget,
		double PlayerOneTowerHeightPx,
		double PlayerTwoTowerHeightPx,
		double PlayerOneLeanRatio,
		double PlayerTwoLeanRatio,
		PlacedLayer[] PlayerOneLayers,
		PlacedLayer[] PlayerTwoLayers,
		Ingredient CurrentIngredient,
		double ClawX,
		double FallY,
		double FallProgress);
}