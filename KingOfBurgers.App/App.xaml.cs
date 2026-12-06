using System.Windows;
using KingOfBurgers.App.Services;
using KingOfBurgers.App.ViewModels;
using KingOfBurgers.Core;

namespace KingOfBurgers.App;

public partial class App : Application
{
	private MainViewModel? _mainViewModel;

	protected override void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);

		var config = new GameConfig();
		IIngredientSource ingredientSource = new RandomIngredientSource(config);
		var session = new GameSession(config, ingredientSource);

		ISoundService soundService = new SoundService();
		IScoreStorage scoreStorage = new JsonScoreStorage();

		_mainViewModel = new MainViewModel(
			session,
			soundService,
			scoreStorage,
			targetScore: config.TargetScore,
			dropStartHeight: config.DropStartHeight);

		var mainWindow = new MainWindow
		{
			DataContext = _mainViewModel
		};

		MainWindow = mainWindow;
		mainWindow.Show();
	}

	protected override void OnExit(ExitEventArgs e)
	{
		_mainViewModel?.Dispose();
		base.OnExit(e);
	}
}