using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Slithy.Linux;

internal sealed partial class MainWindow
{
    private readonly DispatcherTimer _launchCountdownTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly TextBlock _launchCountdown = new()
    {
        Name = "LaunchCountdown", FontSize = 14, FontWeight = FontWeight.SemiBold,
        Foreground = Dialogs.Ink, VerticalAlignment = VerticalAlignment.Center
    };
    private readonly TextBlock _launchCountdownDate = new()
    {
        Name = "LaunchCountdownDate", Text = LaunchCountdown.LaunchDate, FontSize = 12,
        Foreground = Dialogs.Ink, VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right
    };
    private readonly Border _launchCountdownBanner = new()
    {
        Name = "LaunchCountdownBanner", Background = Dialogs.Gold, Padding = new Thickness(22, 8),
        BorderBrush = Brush.Parse("#d8d3bf"), BorderThickness = new Thickness(0, 0, 0, 1), MinHeight = 40
    };
    private bool _launchCountdownClosed;
    internal Func<DateTimeOffset> LaunchCountdownClock { get; set; } = () => DateTimeOffset.UtcNow;
    internal bool LaunchCountdownTimerRunning => _launchCountdownTimer.IsEnabled;

    private Control GetLaunchCountdownBanner()
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 18 };
        row.Children.Add(_launchCountdown);
        Grid.SetColumn(_launchCountdownDate, 1);
        row.Children.Add(_launchCountdownDate);
        _launchCountdownBanner.Child = row;
        string hint = LaunchCountdown.TimingHint(TimeZoneInfo.Local);
        ToolTip.SetTip(_launchCountdownBanner, hint);
        AutomationProperties.SetHelpText(_launchCountdown, hint);
        // Keep the countdown readable on demand without announcing every tick.
        AutomationProperties.SetLiveSetting(_launchCountdown, AutomationLiveSetting.Off);
        RefreshLaunchCountdown();
        return _launchCountdownBanner;
    }

    private void InitializeLaunchCountdown()
    {
        _launchCountdownTimer.Tick += (_, _) => RefreshLaunchCountdown();
        Opened += (_, _) => UpdateLaunchCountdownTimer();
        PropertyChanged += (_, change) =>
        {
            if (change.Property == IsVisibleProperty || change.Property == WindowStateProperty)
                UpdateLaunchCountdownTimer();
        };
        Closed += (_, _) => { _launchCountdownClosed = true; _launchCountdownTimer.Stop(); };
    }

    private void UpdateLaunchCountdownTimer()
    {
        bool visible = !_launchCountdownClosed && IsVisible && WindowState != WindowState.Minimized;
        if (!visible) { _launchCountdownTimer.Stop(); return; }
        RefreshLaunchCountdown();
        _launchCountdownTimer.Start();
    }

    internal void RefreshLaunchCountdown()
    {
        // Read the clock each time. Sleep, tray restore, or a clock correction
        // must not leave the display counting down from an old value.
        DateTimeOffset now = LaunchCountdownClock();
        string text = LaunchCountdown.TextAt(now);
        if (_launchCountdown.Text == text) return;
        bool reached = now >= LaunchCountdown.LaunchAt;
        _launchCountdownDate.IsVisible = !reached;
        Grid.SetColumnSpan(_launchCountdown, reached ? 2 : 1);
        _launchCountdown.TextWrapping = reached ? TextWrapping.Wrap : TextWrapping.NoWrap;
        _launchCountdown.Text = text;
    }
}
