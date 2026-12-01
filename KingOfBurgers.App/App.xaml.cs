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
		// TODO: заменить на new RandomIngredientSource(config) после PR марины
		IIngredientSource ingredientSource = new TemporaryIngredientSource(config);
		var session = new GameSession(config, ingredientSource);

		ISoundService soundService = new SoundService();
		IScoreStorage scoreStorage = new JsonScoreStorage();

		_mainViewModel = new MainViewModel(
			session,
			soundService,
			scoreStorage,
			targetScore: config.TargetScore);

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

	// Временная заглушка до появления RandomIngredientSource в KingOfBurgers.Core
	private sealed class TemporaryIngredientSource(GameConfig config) : IIngredientSource
	{
		private static readonly IngredientType[] Types =
		[
			IngredientType.Patty,
			IngredientType.Cheese,
			IngredientType.Tomato,
			IngredientType.Onion,
			IngredientType.Pickle
		];

		private int _index;

		public Ingredient Next()
		{
			var type = Types[_index++ % Types.Length];
			var width = (config.IngredientMinWidth + config.IngredientMaxWidth) / 2.0;
			var height = (config.IngredientMinHeight + config.IngredientMaxHeight) / 2.0;
			return new Ingredient(type, width, height);
		}
	}
}