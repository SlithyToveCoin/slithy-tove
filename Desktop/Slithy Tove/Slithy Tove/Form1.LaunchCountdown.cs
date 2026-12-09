namespace Slithy_Tove;

public partial class Form1
{
    private void InitializeLaunchCountdown()
    {
        LaunchCountdownStrip countdown = new() { Dock = DockStyle.Top };
        Controls.Add(countdown);
        // Docking follows the control order. Keep this just below the header.
        Controls.SetChildIndex(countdown, Controls.GetChildIndex(headerPanel));
        mainTabControl.BringToFront();
    }
}
