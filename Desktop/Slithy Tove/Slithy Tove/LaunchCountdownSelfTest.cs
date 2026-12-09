using System.Globalization;

namespace Slithy_Tove;

internal static class LaunchCountdownSelfTest
{
    internal static bool Run(string? screenshotDirectory = null)
    {
        int checks = 0;
        void Check(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
            checks++;
        }

        try
        {
            DateTimeOffset launch = LaunchCountdown.LaunchUtc;
            Check(launch.Offset == TimeSpan.Zero && launch == new DateTimeOffset(2027, 1, 1, 17, 0, 0, TimeSpan.Zero),
                "The schedule is fixed to the agreed UTC instant.");
            Check(LaunchCountdown.TextAt(launch.AddDays(-1)) == "Launch countdown: 1d 00h 00m 00s", "Day boundary.");
            Check(LaunchCountdown.TextAt(launch.AddSeconds(-1)) == "Launch countdown: 0d 00h 00m 01s", "Last second.");
            Check(LaunchCountdown.TextAt(launch.AddMilliseconds(-1)) == "Launch countdown: 0d 00h 00m 01s", "No early zero.");
            Check(LaunchCountdown.TextAt(launch) == LaunchCountdown.ReachedText, "Exact launch time.");
            Check(LaunchCountdown.TextAt(launch.AddDays(30)) == LaunchCountdown.ReachedText, "Past launch never becomes negative.");
            DateTimeOffset before = new(2026, 12, 31, 23, 59, 59, TimeSpan.Zero);
            Check(LaunchCountdown.TextAt(before) == "Launch countdown: 0d 17h 00m 01s", "Year boundary.");
            Check(LaunchCountdown.TextAt(before) == LaunchCountdown.TextAt(before.ToOffset(TimeSpan.FromHours(5.5))),
                "Offset does not change the remaining time.");
            Check(LaunchCountdown.TextAt(launch.AddHours(-2)) == LaunchCountdown.TextAt(launch.AddHours(-2).ToOffset(TimeSpan.FromHours(-5))),
                "Eastern and UTC clocks use the same instant.");
            Check(LaunchCountdown.LocalDateText(TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"))
                == "January 1, 2027 at 12:00 PM UTC-05:00", "Eastern launch time is noon.");
            CultureInfo originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
                Check(LaunchCountdown.TextAt(launch.AddHours(-2)) == "Launch countdown: 0d 02h 00m 00s", "Stable digits in other cultures.");
            }
            finally { CultureInfo.CurrentCulture = originalCulture; }

            using Form preview = new()
            {
                AutoScaleMode = AutoScaleMode.None, Text = "Slithy launch countdown test",
                FormBorderStyle = FormBorderStyle.FixedToolWindow, ShowInTaskbar = false
            };
            using LaunchCountdownStrip strip = new() { Dock = DockStyle.Top };
            preview.Controls.Add(strip);
            preview.StartPosition = FormStartPosition.Manual;
            preview.Location = new Point(-10000, -10000);
            preview.Show();
            Application.DoEvents();
            if (screenshotDirectory is not null) Directory.CreateDirectory(screenshotDirectory);
            foreach (int logicalWidth in new[] { 360, 640, 760, 1024 })
            {
                int width = (int)Math.Round(logicalWidth * preview.DeviceDpi / 96d);
                preview.ClientSize = new Size(width, 250);
                foreach (bool reached in new[] { false, true })
                {
                    strip.UpdateCountdown(reached ? launch : launch.AddDays(-22).AddHours(-3).AddMinutes(-14).AddSeconds(-9));
                    preview.PerformLayout();
                    strip.PerformLayout();
                    Control[] controls = strip.Controls.Cast<Control>().ToArray();
                    foreach (Control control in controls)
                    {
                        Check(control.Left >= 0 && control.Top >= 0 && control.Right <= strip.Width && control.Bottom <= strip.Height,
                            $"{control.Name} fits at width {logicalWidth}, reached={reached}.");
                        if (control is Label label)
                        {
                            int textHeight = TextRenderer.MeasureText(label.Text, label.Font,
                                new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak).Height;
                            Check(textHeight <= label.Height, $"{label.Name} text is not clipped at width {logicalWidth}, reached={reached}.");
                        }
                    }
                    for (int first = 0; first < controls.Length; first++)
                        for (int second = first + 1; second < controls.Length; second++)
                            Check(!controls[first].Bounds.IntersectsWith(controls[second].Bounds),
                                $"Countdown labels do not overlap at width {logicalWidth}, reached={reached}.");
                    if (screenshotDirectory is not null)
                    {
                        using Bitmap image = new(strip.Width, strip.Height);
                        strip.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                        image.Save(Path.Combine(screenshotDirectory, $"countdown-{logicalWidth}-{(reached ? "reached" : "waiting")}.png"));
                    }
                }
            }
            Console.WriteLine($"Launch countdown: {checks} checks passed.");
            return true;
        }
        catch (Exception error)
        {
            Console.WriteLine("Launch countdown test failed: " + error.Message);
            return false;
        }
    }
}
