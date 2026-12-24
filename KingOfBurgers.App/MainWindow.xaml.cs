using KingOfBurgers.App.ViewModels;
using KingOfBurgers.Core;
using System.ComponentModel;
using System.Reactive;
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
    private const double MaxLeanAngleDeg = 2.0;

    private static readonly HashSet<string> RelevantGameProperties =
    [
        nameof(GameViewModel.ClawX),
        nameof(GameViewModel.FallProgress),
        nameof(GameViewModel.IsFalling),
        nameof(GameViewModel.Phase),
        nameof(GameViewModel.CurrentPlayer),
        nameof(GameViewModel.LastDropResult),
        nameof(GameViewModel.PlayerOneTowerHeightPx),
        nameof(GameViewModel.PlayerTwoTowerHeightPx),
        nameof(GameViewModel.PlayerOneLeanRatio),
        nameof(GameViewModel.PlayerTwoLeanRatio),
        nameof(GameViewModel.IsTowerCollapsed),
        nameof(GameViewModel.CollapsedPlayer),
        nameof(GameViewModel.IsPlayerOneActive),
        nameof(GameViewModel.IsPlayerTwoActive),
        nameof(GameViewModel.RoundNumber),
        nameof(GameViewModel.IsFinished)
    ];

    private MainViewModel? _viewModel;
    private double _slotOneDropOffsetY;
    private double _slotTwoDropOffsetY;
    private double _slotOneCameraOffsetY;
    private double _slotTwoCameraOffsetY;
    private bool _slotOneMissAnimating;
    private bool _slotTwoMissAnimating;
    private bool _slotOneCollapsedStarted;
    private bool _slotTwoCollapsedStarted;
    private bool _slotOneTremorActive;
    private bool _slotTwoTremorActive;
    private bool _lastIsFinished;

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
            oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            oldViewModel.Game.InvalidActionOccurred -= OnInvalidActionOccurred;
            oldViewModel.Game.PropertyChanged -= OnGamePropertyChanged;
        }

        _viewModel = e.NewValue as MainViewModel;
        ResetDropState();
        
        if (_viewModel is not null)
        {
            _lastIsFinished = _viewModel.Game.IsFinished;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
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
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Game.InvalidActionOccurred -= OnInvalidActionOccurred;
            _viewModel.Game.PropertyChanged -= OnGamePropertyChanged;
            _viewModel = null;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsGameVisible) || _viewModel is null)
            return;

        if (_viewModel.IsGameVisible)
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (_viewModel?.IsGameVisible == true)
                {
                    _lastIsFinished = _viewModel.Game.IsFinished;
                    ResetDropState();
                }
            });
        }
    }

    private void ClawGroup_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender == SlotOneClawGroup)
            SlotOneClawCenterTransform.X = -e.NewSize.Width / 2.0;
        else if (sender == SlotTwoClawGroup)
            SlotTwoClawCenterTransform.X = -e.NewSize.Width / 2.0;
    }

    private void ResetDropState()
    {
        _slotOneDropOffsetY = 0.0;
        _slotTwoDropOffsetY = 0.0;
        _slotOneCameraOffsetY = 0.0;
        _slotTwoCameraOffsetY = 0.0;
        _slotOneMissAnimating = false;
        _slotTwoMissAnimating = false;
        _slotOneCollapsedStarted = false;
        _slotTwoCollapsedStarted = false;
        _slotOneTremorActive = false;
        _slotTwoTremorActive = false;

        SlotOneCameraTransform.BeginAnimation(TranslateTransform.YProperty, null);
        SlotTwoCameraTransform.BeginAnimation(TranslateTransform.YProperty, null);
        SlotOneCameraTransform.Y = 0.0;
        SlotTwoCameraTransform.Y = 0.0;
        SlotOneClawTransform.X = 0.0;
        SlotTwoClawTransform.X = 0.0;

        ResetTowerVisual(SlotOneTowerRoot, SlotOneLeanRotate, SlotOneTremorTranslate, SlotOneCollapseRotate, SlotOneCollapseTranslate, SlotOneLeanWarningText);
        ResetTowerVisual(SlotTwoTowerRoot, SlotTwoLeanRotate, SlotTwoTremorTranslate, SlotTwoCollapseRotate, SlotTwoCollapseTranslate, SlotTwoLeanWarningText);

        ResetSingleIngredientVisual(SlotOneIngredient, SlotOneIngredientDropTransform, SlotOneIngredientRotateTransform);
        ResetSingleIngredientVisual(SlotTwoIngredient, SlotTwoIngredientDropTransform, SlotTwoIngredientRotateTransform);
    }

    private static void ResetTowerVisual(
        FrameworkElement towerRoot,
        RotateTransform leanRotate,
        TranslateTransform tremorTranslate,
        RotateTransform collapseRotate,
        TranslateTransform collapseTranslate,
        TextBlock warningText)
    {
        towerRoot.BeginAnimation(UIElement.OpacityProperty, null);
        leanRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        tremorTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        collapseRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        collapseTranslate.BeginAnimation(TranslateTransform.YProperty, null);

        towerRoot.Opacity = 1.0;
        leanRotate.Angle = 0.0;
        tremorTranslate.X = 0.0;
        collapseRotate.Angle = 0.0;
        collapseTranslate.Y = 0.0;
        warningText.Visibility = Visibility.Collapsed;
    }

    private static void ResetSingleIngredientVisual(
        FrameworkElement ingredient,
        TranslateTransform dropTransform,
        RotateTransform rotateTransform)
    {
        dropTransform.BeginAnimation(TranslateTransform.XProperty, null);
        dropTransform.BeginAnimation(TranslateTransform.YProperty, null);
        rotateTransform.BeginAnimation(RotateTransform.AngleProperty, null);
        ingredient.BeginAnimation(UIElement.OpacityProperty, null);

        dropTransform.X = 0.0;
        dropTransform.Y = 0.0;
        rotateTransform.Angle = 0.0;
        ingredient.Opacity = 1.0;
        ingredient.ClearValue(UIElement.VisibilityProperty); 
    } 

    private void OnGamePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.PropertyName) && !RelevantGameProperties.Contains(e.PropertyName))
            return;

        Dispatcher.InvokeAsync(() =>
        {
            var game = _viewModel?.Game;
            if (game is null)
                return;

            bool restartedFromFinish = _lastIsFinished && !game.IsFinished;
            _lastIsFinished = game.IsFinished;

            if (restartedFromFinish ||
                (game.RoundNumber == 1 && game.Phase == GamePhase.Swinging && !game.IsFinished &&
                 (_slotOneCollapsedStarted || _slotTwoCollapsedStarted)))
            {
                ResetDropState();
            }

            if (game.IsPlayerOneActive)
                SlotOneClawTransform.X = game.ClawX;

            if (game.IsPlayerTwoActive)
                SlotTwoClawTransform.X = game.ClawX;

            double slotOneCameraY = UpdateCameraOffset(
                game.PlayerOneTowerHeightPx,
                SlotOneCameraTransform,
                ref _slotOneCameraOffsetY);

            double slotTwoCameraY = UpdateCameraOffset(
                game.PlayerTwoTowerHeightPx,
                SlotTwoCameraTransform,
                ref _slotTwoCameraOffsetY);

            UpdateLeanAndCollapse(game);

            UpdateIngredientDrop(
                game,
                PlayerSlot.One,
                SlotOneClawGroup,
                SlotOneIngredient,
                SlotOneIngredientDropTransform,
                SlotOneIngredientRotateTransform,
                slotOneCameraY,
                ref _slotOneDropOffsetY,
                ref _slotOneMissAnimating);

            UpdateIngredientDrop(
                game,
                PlayerSlot.Two,
                SlotTwoClawGroup,
                SlotTwoIngredient,
                SlotTwoIngredientDropTransform,
                SlotTwoIngredientRotateTransform,
                slotTwoCameraY,
                ref _slotTwoDropOffsetY,
                ref _slotTwoMissAnimating);
        });
    }

    private void UpdateLeanAndCollapse(GameViewModel game)
    {
        UpdateSlotLean(
            game.PlayerOneLeanRatio,
            game.IsTowerCollapsed,
            SlotOneLeanRotate,
            SlotOneTremorTranslate,
            SlotOneLeanWarningText,
            ref _slotOneTremorActive);

        UpdateSlotLean(
            game.PlayerTwoLeanRatio,
            game.IsTowerCollapsed,
            SlotTwoLeanRotate,
            SlotTwoTremorTranslate,
            SlotTwoLeanWarningText,
            ref _slotTwoTremorActive);

        if (game.IsTowerCollapsed && game.CollapsedPlayer == PlayerSlot.One && !_slotOneCollapsedStarted)
        {
            _slotOneCollapsedStarted = true;
            _slotOneTremorActive = false;
            double dir = game.PlayerOneLeanRatio < 0 ? -1.0 : 1.0;
            PlayCollapseAnimation(SlotOneTowerRoot, SlotOneCollapseRotate, SlotOneCollapseTranslate, dir);
        }

        if (game.IsTowerCollapsed && game.CollapsedPlayer == PlayerSlot.Two && !_slotTwoCollapsedStarted)
        {
            _slotTwoCollapsedStarted = true;
            _slotTwoTremorActive = false;
            double dir = game.PlayerTwoLeanRatio < 0 ? -1.0 : 1.0;
            PlayCollapseAnimation(SlotTwoTowerRoot, SlotTwoCollapseRotate, SlotTwoCollapseTranslate, dir);
        }
    }

    private static void UpdateSlotLean(
        double leanRatio,
        bool isCollapsed,
        RotateTransform leanRotate,
        TranslateTransform tremorTranslate,
        TextBlock warningText,
        ref bool tremorActive)
    {
        double clamped = Math.Clamp(leanRatio, -1.0, 1.0);
        leanRotate.Angle = clamped * MaxLeanAngleDeg;

        bool danger = !isCollapsed && Math.Abs(clamped) >= 0.65;
        warningText.Visibility = danger ? Visibility.Visible : Visibility.Collapsed;

        if (danger)
        {
            if (!tremorActive)
            {
                tremorActive = true;
                var tremor = new DoubleAnimationUsingKeyFrames
                {
                    RepeatBehavior = RepeatBehavior.Forever
                };
                tremor.KeyFrames.Add(new EasingDoubleKeyFrame(-2.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
                tremor.KeyFrames.Add(new EasingDoubleKeyFrame(2.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
                tremor.KeyFrames.Add(new EasingDoubleKeyFrame(-1.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
                tremor.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))));
                tremorTranslate.BeginAnimation(TranslateTransform.XProperty, tremor);
            }
        }
        else if (tremorActive)
        {
            tremorActive = false;
            tremorTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            tremorTranslate.X = 0.0;
        }
    }

    private static void PlayCollapseAnimation(
        FrameworkElement towerRoot,
        RotateTransform collapseRotate,
        TranslateTransform collapseTranslate,
        double direction)
    {
        var rotateAnim = new DoubleAnimation
        {
            To = direction * 75.0,
            Duration = TimeSpan.FromMilliseconds(750),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        var dropAnim = new DoubleAnimation
        {
            To = 65.0,
            Duration = TimeSpan.FromMilliseconds(750),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };

        var fadeAnim = new DoubleAnimation
        {
            From = 1.0,
            To = 0.0,
            BeginTime = TimeSpan.FromMilliseconds(350),
            Duration = TimeSpan.FromMilliseconds(450)
        };

        collapseRotate.BeginAnimation(RotateTransform.AngleProperty, rotateAnim);
        collapseTranslate.BeginAnimation(TranslateTransform.YProperty, dropAnim);
        towerRoot.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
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

        return Math.Max(0.0, towerHeight - CameraStartHeight);
    }

    private static void UpdateIngredientDrop(
        GameViewModel game,
        PlayerSlot slot,
        FrameworkElement clawGroup,
        FrameworkElement ingredient,
        TranslateTransform dropTransform,
        RotateTransform rotateTransform,
        double cameraOffsetY,
        ref double currentOffsetY,
        ref bool missAnimating)
    {
        if (game.CurrentPlayer != slot || game.IsFinished)
        {
            currentOffsetY = 0.0;
            missAnimating = false;
            ResetSingleIngredientVisual(ingredient, dropTransform, rotateTransform);
            ingredient.Visibility = Visibility.Collapsed;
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
                    AnimateMissFall(clawGroup, ingredient, dropTransform, rotateTransform, currentOffsetY);
                }
                return;
            }

            if (game.Phase == GamePhase.Swinging)
            {
                currentOffsetY = 0.0;
                missAnimating = false;
                ResetSingleIngredientVisual(ingredient, dropTransform, rotateTransform);
                return;
            }

            ingredient.Visibility = Visibility.Collapsed;
            dropTransform.Y = currentOffsetY;
            return;
        }

        missAnimating = false;
        dropTransform.BeginAnimation(TranslateTransform.XProperty, null);
        dropTransform.BeginAnimation(TranslateTransform.YProperty, null);
        rotateTransform.BeginAnimation(RotateTransform.AngleProperty, null);
        ingredient.BeginAnimation(UIElement.OpacityProperty, null);
        ingredient.Opacity = 1.0;
        ingredient.Visibility = Visibility.Visible;

        var canvas = FindParent<Canvas>(clawGroup);
        double towerHeight = slot == PlayerSlot.One
            ? game.PlayerOneTowerHeightPx
            : game.PlayerTwoTowerHeightPx;
        double leanRatio = slot == PlayerSlot.One
            ? game.PlayerOneLeanRatio
            : game.PlayerTwoLeanRatio;

        double maxTravelY = 0.0;

        if (canvas is not null && canvas.ActualHeight > 0 && ingredient.IsLoaded)
        {
            double baseIngredientBottom = ingredient
                .TransformToAncestor(canvas)
                .Transform(new Point(ingredient.ActualWidth / 2.0, ingredient.ActualHeight))
                .Y - currentOffsetY;

            double targetBottom = canvas.ActualHeight - PlateHeight - towerHeight + cameraOffsetY;
            maxTravelY = Math.Max(0.0, targetBottom - baseIngredientBottom);
        }

        double progress = Math.Clamp(game.FallProgress, 0.0, 1.0);
        currentOffsetY = maxTravelY * progress;

        double leanAngleDeg = Math.Clamp(leanRatio, -1.0, 1.0) * MaxLeanAngleDeg;
        double leanRad = leanAngleDeg * Math.PI / 180.0;
        double targetLeanShiftX = towerHeight * Math.Sin(leanRad);

        dropTransform.Y = currentOffsetY;
        dropTransform.X = targetLeanShiftX * progress;
        rotateTransform.Angle = leanAngleDeg * progress;
    }

    private static void AnimateMissFall(
        FrameworkElement clawGroup,
        FrameworkElement ingredient,
        TranslateTransform dropTransform,
        RotateTransform rotateTransform,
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

        var unrotateAnim = new DoubleAnimation
        {
            To = 0.0,
            Duration = duration,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        moveAnim.Completed += (_, _) => ingredient.Visibility = Visibility.Collapsed;

        rotateTransform.BeginAnimation(RotateTransform.AngleProperty, unrotateAnim);
        dropTransform.BeginAnimation(TranslateTransform.YProperty, moveAnim);
        ingredient.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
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
                sb.Begin(target, true);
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
            _viewModel.Game.DropCommand.Execute(Unit.Default).Subscribe();
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel is null || !_viewModel.IsGameVisible || _viewModel.Game.IsFinished)
            return;

        if (e.OriginalSource is DependencyObject dep && FindParent<Button>(dep) is not null)
            return;

        _viewModel.Game.DropCommand.Execute(Unit.Default).Subscribe();
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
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