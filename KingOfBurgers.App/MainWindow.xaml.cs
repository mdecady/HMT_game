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
    private const double PlateHeight = 14.0;
    private const double DefaultDropStartHeight = 300.0;

    private MainViewModel? _viewModel;
    private double _slotOneDropOffsetY;
    private double _slotTwoDropOffsetY;

    public MainWindow()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        Closed += OnWindowClosed;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel oldViewModel)
        {
            oldViewModel.Game.InvalidActionOccurred -= OnInvalidActionOccurred;
            oldViewModel.Game.PropertyChanged -= OnGamePropertyChanged;
        }

        _viewModel = e.NewValue as MainViewModel;
        ResetDropOffsets();

        if (_viewModel is not null)
        {
            _viewModel.Game.InvalidActionOccurred += OnInvalidActionOccurred;
            _viewModel.Game.PropertyChanged += OnGamePropertyChanged;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        DataContextChanged -= OnDataContextChanged;
        Closed -= OnWindowClosed;

        if (_viewModel is not null)
        {
            _viewModel.Game.InvalidActionOccurred -= OnInvalidActionOccurred;
            _viewModel.Game.PropertyChanged -= OnGamePropertyChanged;
            _viewModel = null;
        }
    }

    private void ClawGroup_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender == SlotOneClawGroup)
        {
            SlotOneClawCenterTransform.X = -e.NewSize.Width / 2.0;
        }
        else if (sender == SlotTwoClawGroup)
        {
            SlotTwoClawCenterTransform.X = -e.NewSize.Width / 2.0;
        }
    }

    private void ResetDropOffsets()
    {
        _slotOneDropOffsetY = 0.0;
        _slotTwoDropOffsetY = 0.0;
        SlotOneIngredientDropTransform.Y = 0.0;
        SlotTwoIngredientDropTransform.Y = 0.0;
        SlotOneIngredient.Visibility = Visibility.Visible;
        SlotTwoIngredient.Visibility = Visibility.Visible;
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
            var game = _viewModel?.Game;
            if (game is null)
                return;

            UpdateIngredientDrop(
                game,
                PlayerSlot.One,
                SlotOneClawGroup,
                SlotOneIngredient,
                SlotOneIngredientDropTransform,
                ref _slotOneDropOffsetY);

            UpdateIngredientDrop(
                game,
                PlayerSlot.Two,
                SlotTwoClawGroup,
                SlotTwoIngredient,
                SlotTwoIngredientDropTransform,
                ref _slotTwoDropOffsetY);
        });
    }

    private static void UpdateIngredientDrop(
    GameViewModel game,
    PlayerSlot slot,
    FrameworkElement clawGroup,
    FrameworkElement ingredient,
    TranslateTransform dropTransform,
    ref double currentOffsetY)
    {
        if (game.CurrentPlayer != slot)
        {
            currentOffsetY = 0.0;
            dropTransform.Y = 0.0;
            ingredient.Visibility = Visibility.Visible;
            return;
        }

        if (game.Phase == GamePhase.Swinging && !game.IsFalling)
        {
            currentOffsetY = 0.0;
            dropTransform.Y = 0.0;
            ingredient.Visibility = Visibility.Visible;
            return;
        }

        if (!game.IsFalling)
        {
            // в фазе Resolving -завершении падения, скрыть падающий элемент (не дублировал в стопке слой)
            ingredient.Visibility = Visibility.Collapsed;
            dropTransform.Y = currentOffsetY;
            return;
        }
        
        ingredient.Visibility = Visibility.Visible;

        var canvas = FindParent<Canvas>(clawGroup);
        double towerHeight = slot == PlayerSlot.One
            ? game.PlayerOneTowerHeightPx
            : game.PlayerTwoTowerHeightPx;

        double maxTravelY = 0.0;

        if (canvas is not null && canvas.ActualHeight > 0 && ingredient.IsLoaded)
        {
            double baseIngredientBottom = ingredient
                .TransformToAncestor(canvas)
                .Transform(new Point(0, ingredient.ActualHeight))
                .Y - currentOffsetY;

            double targetBottom = canvas.ActualHeight - PlateHeight - towerHeight;
            maxTravelY = Math.Max(0.0, targetBottom - baseIngredientBottom);
        }

        double progress = CalculateFallProgress(game.FallY, towerHeight);
        currentOffsetY = maxTravelY * progress;
        dropTransform.Y = currentOffsetY;
    }

    private static double CalculateFallProgress(double fallY, double towerHeight)
    {
        double startY = Math.Max(DefaultDropStartHeight, towerHeight + 1.0);
        double span = Math.Max(1.0, startY - towerHeight);
        return Math.Clamp((startY - fallY) / span, 0.0, 1.0);
    }

    private void LayerBorder_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Border border && border.DataContext is PlacedLayer layer)
        {
            border.RenderTransform =
                new TranslateTransform(-layer.Ingredient.Width / 2.0, 0.0);
        }
    }

    private void OnInvalidActionOccurred(PlayerSlot slot)
    {
        Dispatcher.Invoke(() =>
        {
            var key = slot == PlayerSlot.One
                ? "ShakeSlotOneStoryboard"
                : "ShakeSlotTwoStoryboard";

            var target = slot == PlayerSlot.One
                ? SlotOneBorder
                : SlotTwoBorder;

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
            _viewModel is not null &&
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
        if (_viewModel is null ||
            !_viewModel.IsGameVisible ||
            _viewModel.Game.IsFinished)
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

    private static T? FindParent<T>(DependencyObject child)
        where T : DependencyObject
    {
        var current = child;

        while (current is not null)
        {
            if (current is T found)
                return found;

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}