using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Slithy.Linux;

internal static class LaunchCountdownSelfTest
{
    internal static int Run(string[] args)
    {
        string output = args.SkipWhile(a => a != "--screenshots").Skip(1).FirstOrDefault()
            ?? Path.Combine(Path.GetTempPath(), "slithy-launch-countdown");
        Directory.CreateDirectory(output);
        try
        {
            CheckTimeMath();
            foreach (int width in new[] { 1200, 980, 760 }) CheckWindow(width, output);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: launch countdown: " + error.Message);
            return 1;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void CheckTimeMath()
    {
        DateTimeOffset target = LaunchCountdown.LaunchAt;
        Require(target.Offset == TimeSpan.Zero && target.ToUnixTimeSeconds() == 1798822800,
            "The launch instant must be January 1, 2027 at 17:00 UTC.");
        var cases = new[]
        {
            (target.AddDays(-22).AddHours(-3).AddMinutes(-14).AddSeconds(-9), "Launch countdown: 22d 03h 14m 09s"),
            (target.AddDays(-1), "Launch countdown: 1d 00h 00m 00s"),
            (target.AddSeconds(-1), "Launch countdown: 0d 00h 00m 01s"),
            (target.AddTicks(-1), "Launch countdown: 0d 00h 00m 01s"),
            (target, LaunchCountdown.ReachedText),
            (target.AddYears(1), LaunchCountdown.ReachedText)
        };
        foreach (var (time, expected) in cases)
            Require(LaunchCountdown.TextAt(time) == expected, "Boundary countdown text does not match.");
        DateTimeOffset sameTime = target.AddHours(-12);
        foreach (double hours in new[] { -12d, -5d, 0d, 5.5d, 14d })
            Require(LaunchCountdown.TextAt(sameTime.ToOffset(TimeSpan.FromHours(hours))) ==
                LaunchCountdown.TextAt(sameTime), "Time zones must not change the remaining time.");
        var eastern = TimeZoneInfo.CreateCustomTimeZone("test-east", TimeSpan.FromHours(-5), "test-east", "test-east");
        var india = TimeZoneInfo.CreateCustomTimeZone("test-india", TimeSpan.FromHours(5.5), "test-india", "test-india");
        Require(LaunchCountdown.TimingHint(eastern).Contains("12:00 (UTC-05:00)") &&
            LaunchCountdown.TimingHint(india).Contains("22:30 (UTC+05:30)"), "Local launch times must convert from UTC.");
        Console.WriteLine("PASS: launch instant, day rollover, final second, reached state, and time-zone conversion.");
    }

    private static void CheckWindow(int width, string output)
    {
        DateTimeOffset clock = LaunchCountdown.LaunchAt.AddDays(-22).AddHours(-3).AddMinutes(-14).AddSeconds(-9);
        var window = new MainWindow(preview: true) { Width = width, Height = width == 760 ? 620 : 720 };
        window.LaunchCountdownClock = () => clock;
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var banner = window.GetVisualDescendants().OfType<Border>().Single(c => c.Name == "LaunchCountdownBanner");
            var text = window.GetVisualDescendants().OfType<TextBlock>().Single(c => c.Name == "LaunchCountdown");
            var date = window.GetVisualDescendants().OfType<TextBlock>().Single(c => c.Name == "LaunchCountdownDate");
            Require(text.Text == "Launch countdown: 22d 03h 14m 09s", "The visible countdown must use the current clock.");
            Require(window.LaunchCountdownTimerRunning, "The countdown should tick while the window is visible.");
            Require(AutomationProperties.GetLiveSetting(text) == AutomationLiveSetting.Off,
                "Countdown ticks must not interrupt a screen reader.");
            Require(date.IsVisible && date.Text == LaunchCountdown.LaunchDate, "Keep the exact UTC time visible before launch.");
            Save(window, output, $"linux-launch-{width}-before.png");
            Require(text.TextLayout.Width <= text.Bounds.Width + 1 && date.TextLayout.Width <= date.Bounds.Width + 1 && banner.Bounds.Height <= 55,
                $"The countdown must fit in a compact strip ({text.Bounds.Width:N0}/{text.TextLayout.Width:N0}, {date.Bounds.Width:N0}/{date.TextLayout.Width:N0}, height {banner.Bounds.Height:N0}).");

            window.Hide();
            Dispatcher.UIThread.RunJobs();
            Require(!window.LaunchCountdownTimerRunning, "A hidden window should stop its display timer.");
            clock = LaunchCountdown.LaunchAt.AddSeconds(1);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Require(window.LaunchCountdownTimerRunning && text.Text == LaunchCountdown.ReachedText,
                "Restoring the window must refresh from the clock, not a saved tick count.");
            Require(!date.IsVisible && Grid.GetColumnSpan(text) == 2, "The reached message needs the full strip width.");
            Require(banner.Bounds.Height < 85, "The reached message should wrap without a tall banner.");
            Save(window, output, $"linux-launch-{width}-reached.png");

            clock = LaunchCountdown.LaunchAt.AddHours(-1);
            window.RefreshLaunchCountdown();
            Dispatcher.UIThread.RunJobs();
            Require(date.IsVisible && text.Text == "Launch countdown: 0d 01h 00m 00s",
                "A clock correction must restore the countdown without changing network state.");
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
        Require(!window.LaunchCountdownTimerRunning, "The countdown timer must stop when the window closes.");
        Console.WriteLine($"PASS: countdown layout, tray restore, clock correction, accessibility, and disposal at {width}px.");
    }

    private static void Save(MainWindow window, string output, string filename)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var image = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No countdown frame was rendered.");
        image.Save(Path.Combine(output, filename));
    }
}
