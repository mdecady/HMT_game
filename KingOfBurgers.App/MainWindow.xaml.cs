using KingOfBurgers.App.Services;
using KingOfBurgers.App.ViewModels;
using KingOfBurgers.Core;
using System.ComponentModel;
using System.Reactive;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KingOfBurgers.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        var config = new GameConfig();
        var ingredientSource = new RandomIngredientSource(config);
        var session = new GameSession(config, ingredientSource);

        ISoundService soundService = new SoundService();
        IScoreStorage scoreStorage = new JsonScoreStorage();

        _viewModel = new MainViewModel(session, soundService, scoreStorage, config.TargetScore);
        _viewModel.Game.InvalidActionOccurred += OnInvalidActionOccurred;
        _viewModel.Game.PropertyChanged += OnGamePropertyChanged;
        DataContext = _viewModel;

        Closed += OnWindowClosed;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        Closed -= OnWindowClosed;
        _viewModel.Game.InvalidActionOccurred -= OnInvalidActionOccurred;
        _viewModel.Game.PropertyChanged -= OnGamePropertyChanged;
        _viewModel.Dispose();
    }

    private void OnGamePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (
            nameof(GameViewModel.FallY) or
            nameof(GameViewModel.IsFalling) or
            nameof(GameViewModel.Phase) or
            nameof(GameViewModel.CurrentPlayer) or
            nameof(GameViewModel.PlayerOneTowerHeightPx) or
            nameof(GameViewModel.PlayerTwoTowerHeightPx)))
        {
            return;
        }

        Dispatcher.InvokeAsync(() =>
        {
            var game = _viewModel.Game;
            var towerHeight = game.CurrentPlayer == PlayerSlot.One
                ? game.PlayerOneTowerHeightPx
                : game.PlayerTwoTowerHeightPx;

            double dropOffsetY = 0.0;

            if (game.IsFalling)
            {
                const double dropStartHeight = 300.0;

                dropOffsetY = Math.Clamp(towerHeight + dropStartHeight - game.FallY, 0.0, dropStartHeight);
            }

            SlotOneIngredientDropTransform.Y = game.CurrentPlayer == PlayerSlot.One ? dropOffsetY : 0.0;
            SlotTwoIngredientDropTransform.Y = game.CurrentPlayer == PlayerSlot.Two ? dropOffsetY : 0.0;
        });
    }

    private void LayerBorder_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Border border && border.DataContext is PlacedLayer layer)
        {
            border.RenderTransform = new TranslateTransform(-layer.Ingredient.Width / 2.0, 0.0);
        }
    }

    private void OnInvalidActionOccurred(PlayerSlot slot)
    {
        Dispatcher.Invoke(() =>
        {
            var key = slot == PlayerSlot.One ? "ShakeSlotOneStoryboard" : "ShakeSlotTwoStoryboard";
            var target = slot == PlayerSlot.One ? SlotOneBorder : SlotTwoBorder;
            if (TryFindResource(key) is Storyboard sb)
            {
                sb.Begin(target, true);
            }
        });
    }


    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
         if (e.Key == Key.Space &&
            !e.Handled &&
            _viewModel.IsGameVisible &&
            !_viewModel.Game.IsFinished)
        {
            e.Handled = true;

            _viewModel.Game.DropCommand
                .Execute(Unit.Default)
                .Subscribe();
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_viewModel.IsGameVisible || _viewModel.Game.IsFinished)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject dep &&
            FindParent<Button>(dep) is not null)
        {
            return;
        }

        _viewModel.Game.DropCommand
            .Execute(Unit.Default)
            .Subscribe();
    }


    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        var current = child;
        while (current is not null)
        {
            if (current is T found)
            {
                return found;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}