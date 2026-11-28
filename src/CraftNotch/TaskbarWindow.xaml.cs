using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using CraftNotch.Models;
using CraftNotch.Services;
using CraftNotch.ViewModels;

namespace CraftNotch;

public partial class TaskbarWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly TaskbarService _taskbarService;
    private IntPtr _hwnd;
    private bool _occluded;

    public TaskbarWindow(MainViewModel viewModel, TaskbarService taskbarService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _taskbarService = taskbarService;
        DataContext = viewModel;

        AppsList.ItemsSource = taskbarService.Apps;
        TxtClock.Text = taskbarService.TimeText;
        TxtDate.Text = taskbarService.DateText;

        taskbarService.ClockTicked += () =>
        {
            TxtClock.Text = _taskbarService.TimeText;
            TxtDate.Text = _taskbarService.DateText;
        };

        Loaded += (_, _) =>
        {
            ApplyAppearance();
            Reposition();
        };

        SizeChanged += (_, _) => Reposition();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = Win32Helper.GetWindowLongPtr(_hwnd, Win32Helper.GWL_EXSTYLE).ToInt64();
        exStyle |= Win32Helper.WS_EX_TOOLWINDOW | Win32Helper.WS_EX_TOPMOST | Win32Helper.WS_EX_NOACTIVATE;
        Win32Helper.SetWindowLongPtr(_hwnd, Win32Helper.GWL_EXSTYLE, new IntPtr(exStyle));
        Win32Helper.MakeTopMost(_hwnd);
    }

    public void ApplyAppearance()
    {
        var settings = _viewModel.SettingsService.Settings;
        double scale = Math.Clamp(settings.CornerRoundness / 100.0, 0.0, 1.0);
        DockBorder.CornerRadius = new CornerRadius(Math.Round(16 * scale, 1));

        (string bg, string border) = settings.Look switch
        {
            IslandLook.PureBlack => ("#FF000000", "#22FFFFFF"),
            IslandLook.Graphite => ("#EE1A1F2B", "#2CFFFFFF"),
            IslandLook.Glass => ("#BF0D1422", "#52FFFFFF"),
            IslandLook.Acrylic => ("#D4151B28", "#38FFFFFF"),
            IslandLook.Rose => ("#D62B121D", "#58FF9EBE"),
            IslandLook.Lavender => ("#D61C1532", "#58C3A6FF"),
            IslandLook.Peach => ("#D62D1A11", "#58FFB38A"),
            IslandLook.Sakura => ("#D62E1422", "#58FFC4D2"),
            IslandLook.CandyGlass => ("#C82A1638", "#68FF9BD2"),
            _ => ("#EC080A10", "#2AFFFFFF")
        };

        DockBorder.Background = (Brush)new BrushConverter().ConvertFromString(bg)!;
        DockBorder.BorderBrush = (Brush)new BrushConverter().ConvertFromString(border)!;
        UpdateVisibilityState();
    }

    public void SetOccluded(bool occluded)
    {
        _occluded = occluded;
        UpdateVisibilityState();
    }

    public void UpdateVisibilityState()
    {
        var settings = _viewModel.SettingsService.Settings;
        bool shouldHide = !settings.TaskbarEnabled || (settings.TaskbarHideOverMaximized && _occluded);
        Visibility = shouldHide ? Visibility.Collapsed : Visibility.Visible;
        if (!shouldHide) Reposition();
    }

    public void Reposition()
    {
        double screenWidth = SystemParameters.PrimaryScreenWidth;
        double screenHeight = SystemParameters.PrimaryScreenHeight;
        double workBottom = SystemParameters.WorkArea.Bottom;

        bool winTaskbarHidden = _viewModel.SettingsService.Settings.HideWindowsTaskbar;
        double anchorBottom = winTaskbarHidden || workBottom >= screenHeight - 2
            ? screenHeight - 4
            : workBottom - 2;

        Left = Math.Max(0, (screenWidth - ActualWidth) / 2.0);
        Top = Math.Max(0, anchorBottom - ActualHeight);
    }

    private void BtnStart_Click(object sender, RoutedEventArgs e) => TaskbarService.OpenStartMenu();

    private void AppButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TaskbarAppItem item })
            _taskbarService.ActivateOrLaunch(item);
    }

    private void AppButton_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TaskbarAppItem item } && !string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            _taskbarService.TogglePin(item);
            e.Handled = true;
        }
    }

    private void MediaThumb_Click(object sender, MouseButtonEventArgs e)
    {
        _viewModel.SelectedPanel = CardPanel.Media;
        _viewModel.Mode = IslandMode.Expanded;
    }

    private async void BtnMediaPlayPause_Click(object sender, RoutedEventArgs e) => await _viewModel.PlayPauseAsync();

    private void BtnOpenControls_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectedPanel = CardPanel.Controls;
        _viewModel.Mode = IslandMode.Expanded;
    }

    private void BtnMute_Click(object sender, RoutedEventArgs e) => _viewModel.AudioService.ToggleMute();

    private void BtnOpenWidgets_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectedPanel = CardPanel.Widgets;
        _viewModel.Mode = IslandMode.Expanded;
    }

    private void BtnOpenNotices_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SelectedPanel = CardPanel.Notifications;
        _viewModel.Mode = IslandMode.Expanded;
    }
}
