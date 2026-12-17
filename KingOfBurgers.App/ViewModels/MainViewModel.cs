using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using KingOfBurgers.App.Services;
using KingOfBurgers.Core;
using ReactiveUI;

namespace KingOfBurgers.App.ViewModels;

public sealed class MainViewModel : ReactiveObject, IDisposable
{
	private readonly ISoundService _soundService;
	private readonly IScoreStorage _scoreStorage;
	private readonly CompositeDisposable _disposables = new();

	private bool _isMenuVisible = true;
	private bool _isMuted;
	private string _playerOneName = "Игрок 1";
	private string _playerTwoName = "Игрок 2";

	private readonly ObservableAsPropertyHelper<bool> _isGameVisible;

	public MainViewModel(
		GameSession session,
		ISoundService soundService,
		IScoreStorage scoreStorage,
		int targetScore = 1000,
		double dropStartHeight = 300)
	{
		ArgumentNullException.ThrowIfNull(session);
		_soundService = soundService ?? throw new ArgumentNullException(nameof(soundService));
		_scoreStorage = scoreStorage ?? throw new ArgumentNullException(nameof(scoreStorage));

		_isMuted = _soundService.IsMuted;

		Game = new GameViewModel(
				session,
				_soundService,
				_scoreStorage,
				onReturnToMenu: ShowMenu,
				targetScore: targetScore,
				dropStartHeight: dropStartHeight)
			.DisposeWith(_disposables);

		_isGameVisible = this.WhenAnyValue(x => x.IsMenuVisible)
			.Select(isMenu => !isMenu)
			.ToProperty(this, x => x.IsGameVisible)
			.DisposeWith(_disposables);

		StartGameCommand = ReactiveCommand.Create(StartGame).DisposeWith(_disposables);
		ReturnToMenuCommand = ReactiveCommand.Create(ShowMenu).DisposeWith(_disposables);
		ToggleMuteCommand = ReactiveCommand.Create(ToggleMute).DisposeWith(_disposables);

		_ = LoadRecordsSafeAsync();
	}

	public GameViewModel Game { get; }

	public ObservableCollection<ScoreRecord> Records { get; } = new();

	public bool IsMenuVisible
	{
		get => _isMenuVisible;
		private set => this.RaiseAndSetIfChanged(ref _isMenuVisible, value);
	}

	public bool IsGameVisible => _isGameVisible.Value;

	public bool IsMuted
	{
		get => _isMuted;
		private set => this.RaiseAndSetIfChanged(ref _isMuted, value);
	}

	public string PlayerOneName
	{
		get => _playerOneName;
		set => this.RaiseAndSetIfChanged(ref _playerOneName, value);
	}

	public string PlayerTwoName
	{
		get => _playerTwoName;
		set => this.RaiseAndSetIfChanged(ref _playerTwoName, value);
	}

	public ReactiveCommand<Unit, Unit> StartGameCommand { get; }
	public ReactiveCommand<Unit, Unit> ReturnToMenuCommand { get; }
	public ReactiveCommand<Unit, Unit> ToggleMuteCommand { get; }

	private void StartGame()
	{
		var normalizedOne = NormalizePlayerName(PlayerOneName, "Игрок 1");
		var normalizedTwo = NormalizePlayerName(PlayerTwoName, "Игрок 2");

		PlayerOneName = normalizedOne;
		PlayerTwoName = normalizedTwo;
		Game.SetPlayerNames(normalizedOne, normalizedTwo);

		IsMenuVisible = false;
		Game.RestartCommand.Execute().Subscribe();
	}

	private void ShowMenu()
	{
		Game.StopLoop();
		IsMenuVisible = true;
		_ = LoadRecordsSafeAsync();
	}

	private void ToggleMute()
	{
		IsMuted = !IsMuted;
		_soundService.IsMuted = IsMuted;
	}

	private static string NormalizePlayerName(string? rawName, string fallback)
	{
		var trimmed = rawName?.Trim();
		return string.IsNullOrWhiteSpace(trimmed) ? fallback : trimmed;
	}

	private async Task LoadRecordsSafeAsync()
	{
		try
		{
			var items = await _scoreStorage.LoadAsync().ConfigureAwait(false);
			var ordered = items
				.OrderByDescending(r => r.PlayedAtUtc)
				.ToList();

			RxApp.MainThreadScheduler.Schedule(() =>
			{
				Records.Clear();
				foreach (var record in ordered)
				{
					Records.Add(record);
				}
			});
		}
		catch
		{
			// Ошибка чтения файла не должна мешать открытию меню
		}
	}

	public void Dispose()
	{
		_disposables.Dispose();
	}
}