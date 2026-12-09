using System.Diagnostics;

namespace Slithy_Tove;

internal sealed class LaunchCountdownStrip : UserControl
{
    private readonly Label _countdown = new BufferedCountdownLabel();
    private readonly Label _date = new BufferedCountdownLabel();
    private readonly LinkLabel _details = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly ToolTip _help = new();
    private bool _layingOut;
    private bool _reached;

    internal LaunchCountdownStrip()
    {
        Name = "launchCountdownStrip";
        DoubleBuffered = true;
        BackColor = Color.FromArgb(243, 233, 210);
        ForeColor = Color.FromArgb(48, 68, 56);
        Font = new Font("Segoe UI", 9F);
        AccessibleName = "Live-network launch countdown";
        AccessibleDescription = LaunchCountdown.DateText + ". The countdown uses this computer's clock.";

        _countdown.Name = "launchCountdownText";
        _countdown.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
        _countdown.ForeColor = ForeColor;
        _countdown.TextAlign = ContentAlignment.MiddleLeft;
        _countdown.AutoSize = false;
        _countdown.TabStop = false;
        _date.Name = "launchCountdownDate";
        _date.Text = LaunchCountdown.DateText;
        _date.ForeColor = ForeColor;
        _date.TextAlign = ContentAlignment.MiddleLeft;
        _date.AutoSize = false;
        _date.TabStop = false;
        _details.Name = "launchCountdownDetails";
        _details.Text = "Launch details";
        _details.LinkColor = ForeColor;
        _details.ActiveLinkColor = ForeColor;
        _details.VisitedLinkColor = ForeColor;
        _details.LinkBehavior = LinkBehavior.HoverUnderline;
        _details.TextAlign = ContentAlignment.MiddleRight;
        _details.AccessibleName = "Read the launch announcement on slithy.io";
        _details.TabStop = true;
        _details.LinkClicked += (_, _) => OpenLaunchWebsite();
        Controls.AddRange([_countdown, _date, _details]);

        _help.SetToolTip(this,
            $"Launch ceremony: {LaunchCountdown.DateText}.\nYour time: {LaunchCountdown.LocalDateText(TimeZoneInfo.Local)}.\n"
            + "The live network needs its final checks and launch announcement. This timer does not change your test wallet.");
        _help.SetToolTip(_date, _help.GetToolTip(this));
        _timer.Tick += (_, _) => UpdateCountdown(DateTimeOffset.UtcNow);
        UpdateCountdown(DateTimeOffset.UtcNow);
    }

    internal void UpdateCountdown(DateTimeOffset now)
    {
        string text = LaunchCountdown.TextAt(now);
        bool reached = now >= LaunchCountdown.LaunchUtc;
        bool relayout = _countdown.Text.Length == 0 || reached != _reached;
        _reached = reached;
        // Only this label repaints. The wallet, tabs and progress bars stay put.
        if (_countdown.Text != text) _countdown.Text = text;
        if (relayout) PerformLayout();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            UpdateCountdown(DateTimeOffset.UtcNow);
            _timer.Start();
        }
        else _timer.Stop();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_layingOut || _countdown is null) return;
        _layingOut = true;
        try
        {
            int Scale(int value) => (int)Math.Round(value * DeviceDpi / 96d);
            int padding = Scale(18), gap = Scale(14), vertical = Scale(6);
            int available = Math.Max(1, ClientSize.Width - padding * 2);
            int lineHeight = Math.Max(Scale(22), TextRenderer.MeasureText("Ag", _countdown.Font).Height);
            int linkWidth = TextRenderer.MeasureText(_details.Text, _details.Font).Width + Scale(4);
            int dateWidth = TextRenderer.MeasureText(_date.Text, _date.Font).Width + Scale(4);
            int timerWidth = TextRenderer.MeasureText("Launch countdown: 999d 23h 59m 59s", _countdown.Font).Width;
            int textWidth = Math.Max(1, available - linkWidth - gap);
            bool oneLine = !_reached && timerWidth + dateWidth + linkWidth + gap * 2 <= available;
            int messageHeight = Math.Max(lineHeight, TextRenderer.MeasureText(_countdown.Text, _countdown.Font,
                new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak).Height);

            _details.SetBounds(ClientSize.Width - padding - linkWidth, vertical, linkWidth, lineHeight);
            if (oneLine)
            {
                _countdown.SetBounds(padding, vertical, timerWidth, lineHeight);
                _date.SetBounds(padding + timerWidth + gap, vertical, dateWidth, lineHeight);
            }
            else
            {
                _countdown.SetBounds(padding, vertical, textWidth, messageHeight);
                _date.SetBounds(padding, vertical + messageHeight, available, lineHeight);
            }
            int wantedHeight = vertical * 2 + (oneLine ? lineHeight : messageHeight + lineHeight);
            if (Height != wantedHeight) Height = wantedHeight;
        }
        finally { _layingOut = false; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using Pen border = new(Color.FromArgb(222, 211, 184));
        e.Graphics.DrawLine(border, 0, Height - 1, Width, Height - 1);
    }

    private void OpenLaunchWebsite()
    {
        try { Process.Start(new ProcessStartInfo("https://slithy.io/") { UseShellExecute = true }); }
        catch (Exception failure) when (failure is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, "Open slithy.io in your browser for the launch announcement.",
                "Launch details", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _help.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class BufferedCountdownLabel : Label
    {
        internal BufferedCountdownLabel() => DoubleBuffered = true;
    }
}
