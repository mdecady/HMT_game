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
    private const double CameraStartHeight = 210.0;
    private const double MaxCameraDropY = 140.0;

    private MainViewModel? _viewModel;
    private double _slotOneDropOffsetY;
    private double _slotTwoDropOffsetY;
    private double _slotOneCameraOffsetY;
    private double _slotTwoCameraOffsetY;
    private bool _slotOneMissAnimating;
    private bool _slotTwoMissAnimating;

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
        ResetDropState();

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

    private void ResetDropState()
    {
        _slotOneDropOffsetY = 0.0;
        _slotTwoDropOffsetY = 0.0;
        _slotOneCameraOffsetY = 0.0;
        _slotTwoCameraOffsetY = 0.0;
        _slotOneMissAnimating = false;
        _slotTwoMissAnimating = false;

        SlotOneCameraTransform.BeginAnimation(TranslateTransform.YProperty, null);
        SlotTwoCameraTransform.BeginAnimation(TranslateTransform.YProperty, null);
        SlotOneCameraTransform.Y = 0.0; //сдвиг камеры
        SlotTwoCameraTransform.Y = 0.0;
        SlotOneClawTransform.X = 0.0;
        SlotTwoClawTransform.X = 0.0;

        ResetSingleIngredientVisual(SlotOneIngredient, SlotOneIngredientDropTransform);
        ResetSingleIngredientVisual(SlotTwoIngredient, SlotTwoIngredientDropTransform);
    }

    private static void ResetSingleIngredientVisual(
        FrameworkElement ingredient,
        TranslateTransform dropTransform)
    {
        dropTransform.BeginAnimation(TranslateTransform.YProperty, null);
        ingredient.BeginAnimation(UIElement.OpacityProperty, null);
        dropTransform.Y = 0.0;
        ingredient.Opacity = 1.0;
        ingredient.Visibility = Visibility.Visible;
    }

    private void OnGamePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (
            nameof(GameViewModel.FallProgress) or
            nameof(GameViewModel.IsFalling) or
            nameof(GameViewModel.Phase) or
            nameof(GameViewModel.CurrentPlayer) or
            nameof(GameViewModel.LastDropResult) or
            nameof(GameViewModel.PlayerOneTowerHeightPx) or
            nameof(GameViewModel.PlayerTwoTowerHeightPx) or
            nameof(GameViewModel.ClawX) or
            nameof(GameViewModel.IsPlayerOneActive) or  
            nameof(GameViewModel.IsPlayerTwoActive)))
        {
            return;
        }

        Dispatcher.InvokeAsync(() =>
        {
            var game = _viewModel?.Game;
            if (game is null)
                return;

            if (game.IsPlayerOneActive)
            {
                SlotOneClawTransform.X = game.ClawX;
            }

            if (game.IsPlayerTwoActive)
            {
                SlotTwoClawTransform.X = game.ClawX;
            }

            double slotOneCameraY = UpdateCameraOffset(
                game.PlayerOneTowerHeightPx,
                SlotOneCameraTransform,
                ref _slotOneCameraOffsetY);

            double slotTwoCameraY = UpdateCameraOffset(
                game.PlayerTwoTowerHeightPx,
                SlotTwoCameraTransform,
                ref _slotTwoCameraOffsetY);

            UpdateIngredientDrop(
                game,
                PlayerSlot.One,
                SlotOneClawGroup,
                SlotOneIngredient,
                SlotOneIngredientDropTransform,
                slotOneCameraY,
                ref _slotOneDropOffsetY,
                ref _slotOneMissAnimating);

            UpdateIngredientDrop(
                game,
                PlayerSlot.Two,
                SlotTwoClawGroup,
                SlotTwoIngredient,
                SlotTwoIngredientDropTransform,
                slotTwoCameraY,
                ref _slotTwoDropOffsetY,
                ref _slotTwoMissAnimating);
        });
    }

    private static double UpdateCameraOffset(
        double towerHeight,
        TranslateTransform cameraTransform,
        ref double currentCameraY)
    {
        double targetCameraY = CalculateCameraOffsetY(towerHeight);

        if (Math.Abs(targetCameraY - currentCameraY) > 0.1)
        {
            currentCameraY = targetCameraY;

            var anim = new DoubleAnimation
            {
                To = targetCameraY,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            cameraTransform.BeginAnimation(TranslateTransform.YProperty, anim);
        }

        return targetCameraY;
    }

    private static double CalculateCameraOffsetY(double towerHeight)
    {
        if (towerHeight <= CameraStartHeight)
            return 0.0;

        return Math.Clamp(towerHeight - CameraStartHeight, 0.0, MaxCameraDropY);
    }

    private static void UpdateIngredientDrop(
        GameViewModel game,
        PlayerSlot slot,
        FrameworkElement clawGroup,
        FrameworkElement ingredient,
        TranslateTransform dropTransform,
        double cameraOffsetY,
        ref double currentOffsetY,
        ref bool missAnimating)
    {
        if (game.CurrentPlayer != slot)
        {
            currentOffsetY = 0.0;
            missAnimating = false;
            ResetSingleIngredientVisual(ingredient, dropTransform);
            return;
        }

        if (!game.IsFalling)
        {
            bool isMiss = game.LastDropResult?.Outcome == DropOutcome.Miss;

            if (isMiss && game.Phase == GamePhase.Resolving)
            {
                if (!missAnimating)
                {
                    missAnimating = true;
                    AnimateMissFall(clawGroup, ingredient, dropTransform, currentOffsetY);
                }
                return;
            }

            if (game.Phase == GamePhase.Swinging)
            {
                currentOffsetY = 0.0;
                missAnimating = false;
                ResetSingleIngredientVisual(ingredient, dropTransform);
                return;
            }

            ingredient.Visibility = Visibility.Collapsed;
            dropTransform.Y = currentOffsetY;
            return;
        }

        missAnimating = false;
        dropTransform.BeginAnimation(TranslateTransform.YProperty, null);
        ingredient.BeginAnimation(UIElement.OpacityProperty, null);
        ingredient.Opacity = 1.0;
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

            // сдвиг камеры опускает башню вниз на cameraOffsetY (точка посадки смещается ниже)
            double targetBottom = canvas.ActualHeight - PlateHeight - towerHeight + cameraOffsetY;
            maxTravelY = Math.Max(0.0, targetBottom - baseIngredientBottom);
        }

        double progress = Math.Clamp(game.FallProgress, 0.0, 1.0);
        currentOffsetY = maxTravelY * progress;
        dropTransform.Y = currentOffsetY;
    }

    private static void AnimateMissFall(
        FrameworkElement clawGroup,
        FrameworkElement ingredient,
        TranslateTransform dropTransform,
        double currentOffsetY)
    {
        ingredient.Visibility = Visibility.Visible;
        ingredient.Opacity = 1.0;

        double missTargetY = currentOffsetY + 140.0;
        var canvas = FindParent<Canvas>(clawGroup);

        if (canvas is not null && canvas.ActualHeight > 0 && ingredient.IsLoaded)
        {
            double currentTop = ingredient
                .TransformToAncestor(canvas)
                .Transform(new Point(0, 0))
                .Y;

            double extraToBottom = Math.Max(60.0, canvas.ActualHeight - currentTop + ingredient.ActualHeight + 30.0);
            missTargetY = currentOffsetY + extraToBottom;
        }

        var duration = TimeSpan.FromMilliseconds(350);

        var moveAnim = new DoubleAnimation
        {
            From = currentOffsetY,
            To = missTargetY,
            Duration = duration,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        var fadeAnim = new DoubleAnimation
        {
            From = 1.0,
            To = 0.0,
            BeginTime = TimeSpan.FromMilliseconds(120),
            Duration = TimeSpan.FromMilliseconds(230)
        };

        moveAnim.Completed += (_, _) =>
        {
            ingredient.Visibility = Visibility.Collapsed;
        };

        dropTransform.BeginAnimation(TranslateTransform.YProperty, moveAnim);
        ingredient.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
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