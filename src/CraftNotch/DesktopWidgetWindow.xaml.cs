using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using CraftNotch.Models;
using CraftNotch.Services;
using CraftNotch.ViewModels;

namespace CraftNotch;

public partial class DesktopWidgetWindow : Window
{
    private static readonly IntPtr HWND_BOTTOM = new(1);

    private readonly MainViewModel _viewModel;
    private readonly string _kind;
    private IntPtr _hwnd;
    private Point _dragStartScreen;
    private bool _moved;

    public event EventHandler<string>? WidgetClosed;
    public event EventHandler<(string Kind, double Left, double Top)>? WidgetMoved;

    public DesktopWidgetWindow(MainViewModel viewModel, string kind, double left, double top)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _kind = kind;
        DataContext = viewModel;
        Left = left;
        Top = top;

        switch (kind)
        {
            case "Clock": ViewClock.Visibility = Visibility.Visible; break;
            case "Calendar": ViewCalendar.Visibility = Visibility.Visible; break;
            case "Weather": ViewWeather.Visibility = Visibility.Visible; break;
            case "Focus": ViewFocus.Visibility = Visibility.Visible; break;
            case "Stats": ViewStats.Visibility = Visibility.Visible; break;
        }

        Loaded += (_, _) => ApplyAppearance();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        var ex = Win32Helper.GetWindowLongPtr(_hwnd, Win32Helper.GWL_EXSTYLE).ToInt64();
        ex |= Win32Helper.WS_EX_TOOLWINDOW | Win32Helper.WS_EX_NOACTIVATE;
        Win32Helper.SetWindowLongPtr(_hwnd, Win32Helper.GWL_EXSTYLE, new IntPtr(ex));
        SendToDesktopLayer();
    }

    public void SendToDesktopLayer()
    {
        if (_hwnd == IntPtr.Zero) return;
        Win32Helper.SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0,
            Win32Helper.SWP_NOMOVE | Win32Helper.SWP_NOSIZE | Win32Helper.SWP_NOACTIVATE);
    }

    public void ApplyAppearance()
    {
        var settings = _viewModel.SettingsService.Settings;
        double scale = Math.Clamp(settings.CornerRoundness / 100.0, 0.0, 1.0);
        CardBorder.CornerRadius = new CornerRadius(Math.Round(20 * scale, 1));

        (string c1, string c2, string border) = settings.Look switch
        {
            IslandLook.PureBlack => ("#FF000000", "#FF050608", "#24FFFFFF"),
            IslandLook.Graphite => ("#EB1B202C", "#EB141822", "#30FFFFFF"),
            IslandLook.Glass => ("#BD121B2E", "#B20B111E", "#52FFFFFF"),
            IslandLook.Acrylic => ("#CC1A2233", "#C4121824", "#3EFFFFFF"),
            IslandLook.Rose => ("#D42E1420", "#CC1E0C14", "#58FF9EBE"),
            IslandLook.Lavender => ("#D4201836", "#CC151025", "#58C3A6FF"),
            IslandLook.Peach => ("#D42F1C14", "#CC20120D", "#58FFB38A"),
            IslandLook.Sakura => ("#D4321626", "#CC210E19", "#58FFC4D2"),
            IslandLook.CandyGlass => ("#C82C183B", "#C01D102A", "#68FF9BD2"),
            _ => ("#E60D111A", "#E2080B11", "#2CFFFFFF")
        };

        var conv = new BrushConverter();
        CardBorder.Background = new LinearGradientBrush(
            ((SolidColorBrush)conv.ConvertFromString(c1)!).Color,
            ((SolidColorBrush)conv.ConvertFromString(c2)!).Color,
            35);
        CardBorder.BorderBrush = (Brush)conv.ConvertFromString(border)!;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        _dragStartScreen = PointToScreen(e.GetPosition(this));
        _moved = false;
        DragMove();
        var after = new Point(Left, Top);
        if (Math.Abs(after.X - _dragStartScreen.X) > 1 || Math.Abs(after.Y - _dragStartScreen.Y) > 1 || _moved)
        {
            WidgetMoved?.Invoke(this, (_kind, Left, Top));
        }
        SendToDesktopLayer();
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        WidgetMoved?.Invoke(this, (_kind, Left, Top));
        SendToDesktopLayer();
    }

    private void BtnCloseWidget_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        WidgetClosed?.Invoke(this, _kind);
    }

    private void BtnFocusToggle_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _viewModel.TogglePomodoro();
    }

    private void BtnFocusMinus_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _viewModel.StepFocusMinutes(-5);
    }

    private void BtnFocusPlus_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _viewModel.StepFocusMinutes(5);
    }
}
