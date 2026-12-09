using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Reflection;

namespace Slithy.Linux;

internal static class UiSelfTest
{
    public static int Run(string[] args)
    {
        string output = args.SkipWhile(a => a != "--screenshots").Skip(1).FirstOrDefault()
            ?? Path.Combine(Path.GetTempPath(), "slithy-gui-screenshots");
        Directory.CreateDirectory(output);
        try
        {
            string release = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
                .InformationalVersion.Split('+')[0];
            if (Branding.Release != release || Branding.Release.Contains('+'))
                throw new InvalidOperationException("The displayed and update-check release must match the running assembly version without build metadata.");
            _ = LinuxGuiVersion.Parse(Branding.Release);
            Console.WriteLine("PASS: displayed and update-check release matches the running assembly version: " + release);
            if (Branding.ApplicationImage.PixelSize != new Avalonia.PixelSize(256, 256) || Branding.WindowIcon == null)
                throw new InvalidOperationException("The application icon was not loaded from the embedded artwork.");
            Branding.ApplicationImage.Save(Path.Combine(output, "application-icon.png"));
            var dialog = Dialogs.CreateWindow("Icon check");
            if (!ReferenceEquals(dialog.Icon, Branding.WindowIcon)) throw new InvalidOperationException("Dialog icon missing.");
            dialog.Close();
            Console.WriteLine("PASS: branded application and dialog icons load from embedded artwork.");
            string mining = MainWindow.MiningStatusText(new Slithy_Tove.MiningInfo(true, 250, 4, "test-address", "yespower", 2), 2000);
            if (!mining.Contains((2001).ToString("N0")) || !mining.Contains("Blocks found this session: 2"))
                throw new InvalidOperationException("Mining status confused rewards found with chain height.");
            Console.WriteLine("PASS: mining status separates chain height from blocks found.");
            string settingsRoot = Path.Combine(Path.GetTempPath(), "slithy-gui-invalid-settings-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new LinuxSettingsStore(settingsRoot);
                Directory.CreateDirectory(store.ConfigDirectory);
                File.WriteAllText(store.SettingsPath, "{broken");
                var damaged = new MainWindow(store: store);
                if (!damaged.DisplayedStatus.Contains("Settings could not be loaded") || File.ReadAllText(store.SettingsPath) != "{broken")
                    throw new InvalidOperationException("Damaged settings were not preserved for review.");
                Console.WriteLine("PASS: damaged settings produce a visible message without overwriting data.");
            }
            finally { Directory.Delete(settingsRoot, true); }
            foreach (string invalid in new[] { "", "null", "{}", "{\"Transfer\":null,\"Address\":\"test\",\"Amount\":1}" })
                if (MainWindow.PendingRecordIsValid(invalid)) throw new InvalidOperationException("Damaged payment record accepted.");
            string valid = System.Text.Json.JsonSerializer.Serialize(new
            {
                Transfer = new { TransactionHash = new string('a', 64), FeeAtomic = 1UL, TransactionMetadata = "00aa" },
                Address = "validation-fixture", Amount = 1m
            });
            if (!MainWindow.PendingRecordIsValid(valid) || MainWindow.PendingRecordIsValid(valid.Replace("00aa", "not-hex")))
                throw new InvalidOperationException("Payment record checks failed.");
            Console.WriteLine("PASS: pending payment records reject missing fields and malformed data.");
            CheckWalletPicker(output);
            UiWalletSelfTest.Run(output);
            UiMiningStatusSelfTest.Run();
            CheckSavedMiningShortcut(output);
            foreach (int width in new[] { 1200, 980, 760 })
            {
                MainWindow window = new(preview: true) { Width = width, Height = width == 760 ? 620 : 720 };
                if (!ReferenceEquals(window.Icon, Branding.WindowIcon)) throw new InvalidOperationException("Main window icon missing.");
                window.Show();
                Dispatcher.UIThread.RunJobs();
                if (!window.GetVisualDescendants().OfType<TextBlock>().Any(c => c.Text == "Linux GUI " + release))
                    throw new InvalidOperationException("The Home header must show the running assembly release.");
                CheckStartupOnce(window);
                var logo = window.GetVisualDescendants().OfType<Image>().Single(c => c.Name == "SlithyHeaderLogo");
                if (!ReferenceEquals(logo.Source, Branding.HeaderMark)) throw new InvalidOperationException("Header artwork missing.");
                TabControl? tabs = window.GetVisualDescendants().OfType<TabControl>().FirstOrDefault();
                if (tabs == null) throw new InvalidOperationException("The main tabs are missing.");
                CheckMiningShortcut(window, output, width, expectedThreads: 1);
                for (int index = 0; index < tabs.ItemCount; index++)
                {
                    tabs.SelectedIndex = index;
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    using var image = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No rendered frame.");
                    image.Save(Path.Combine(output, $"linux-{width}-tab-{index}.png"));
                    if (index == 1) UiWalletSelfTest.CheckActivity(window, output, width);
                    if (index == 0)
                    {
                        var home = window.GetVisualDescendants().OfType<Control>().ToArray();
                        var balance = home.OfType<TextBlock>().Single(c => c.Name == "WalletBalance");
                        var mine = home.OfType<Button>().Single(c => c.Name == "MiningToggle");
                        if (balance.Bounds.Width < 200 || mine.Bounds.Width < 180)
                            throw new InvalidOperationException("Home controls lost their usable width.");
                        if (home.OfType<ComboBox>().Any() || home.OfType<Slider>().Any())
                            throw new InvalidOperationException("CPU selection belongs in Settings, not Home.");
                    }
                }
                var controls = window.GetVisualDescendants().OfType<Control>().ToArray();
                CheckMiningSettings(window, output, width);
                var autoLock = controls.OfType<CheckBox>().Single(c => c.Name == "AutoLockEnabled");
                var minutes = controls.OfType<NumericUpDown>().Single(c => c.Name == "AutoLockMinutes");
                if (autoLock.IsChecked != true || !minutes.IsEnabled) throw new InvalidOperationException("Auto-lock should start enabled.");
                autoLock.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                if (minutes.IsEnabled) throw new InvalidOperationException("Timeout input should be disabled when auto-lock is off.");
                autoLock.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                if (!minutes.IsEnabled) throw new InvalidOperationException("Timeout input should return when auto-lock is on.");
                CheckUpdateNotice(window, tabs, output, width);
                CheckUpdateMiningControls(window);
                CheckWindowChrome(window);
                if (OperatingSystem.IsLinux())
                    window.GetVisualDescendants().OfType<Button>().Single(c => c.Name == "CloseWindow")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else window.Close();
                Dispatcher.UIThread.RunJobs();
                Console.WriteLine($"PASS: Linux GUI renders all tabs and toggles auto-lock at {width}px.");
            }
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("FAIL: GUI render test: " + e.Message);
            return 1;
        }
    }

    private static void CheckSavedMiningShortcut(string output)
    {
        string root = Path.Combine(Path.GetTempPath(), "slithy-gui-mining-shortcut-" + Guid.NewGuid().ToString("N"));
        MainWindow? window = null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            var store = new LinuxSettingsStore(root);
            int selected = Math.Min(3, Environment.ProcessorCount);
            store.Save(new LinuxSettings { MiningThreads = selected });
            byte[] original = File.ReadAllBytes(store.SettingsPath);
            window = new MainWindow(store: store) { Width = 760, Height = 620 };
            // Load preferences without starting a node or opening a wallet.
            typeof(MainWindow).GetField("_startupStarted", flags)!.SetValue(window, true);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            CheckMiningShortcut(window, output, 760, selected, "-saved");
            if (!original.SequenceEqual(File.ReadAllBytes(store.SettingsPath)))
                throw new InvalidOperationException("Opening mining settings must not rewrite saved preferences.");
            Console.WriteLine("PASS: the Home shortcut preserves an existing saved thread count and leaves its file unchanged.");
        }
        finally
        {
            if (window != null)
            {
                typeof(MainWindow).GetField("_closing", flags)!.SetValue(window, true);
                window.Close();
            }
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void CheckMiningShortcut(MainWindow window, string output, int width, int expectedThreads, string suffix = "")
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object Field(string name) => typeof(MainWindow).GetField(name, flags)!.GetValue(window)!;
        var tabs = (TabControl)Field("_mainTabs");
        var link = (Button)Field("_miningSettingsLink");
        var label = (TextBlock)link.Content!;
        var slider = (Slider)Field("_miningThreads");
        var settings = (LinuxSettings)Field("_settings");
        var toggle = (Button)Field("_miningButton");
        var title = (TextBlock)Field("_miningTitle");
        var status = (TextBlock)Field("_miningStatus");
        string? originalTitle = title.Text, originalStatus = status.Text;
        var miningField = typeof(MainWindow).GetField("_mining", flags)!;
        object? originalMining = miningField.GetValue(window);
        var refresh = typeof(MainWindow).GetMethod("UpdateControls", flags)!;
        string originalSettings = System.Text.Json.JsonSerializer.Serialize(settings);
        try
        {
            if (settings.GetMiningThreadCount() != expectedThreads || slider.Value != expectedThreads)
                throw new InvalidOperationException("The Home shortcut changed the default or saved thread count.");
            if (!link.Focusable || !link.IsTabStop || Avalonia.Automation.AutomationProperties.GetName(link) != "Change CPU mining threads in Settings")
                throw new InvalidOperationException("The Home mining shortcut needs keyboard access and an accessible name.");
            foreach (bool active in new[] { false, true })
            {
                var mining = new Slithy_Tove.MiningInfo(active, active ? 250UL : 0UL, active ? 4 : 0, "test-address", "yespower", 2);
                miningField.SetValue(window, mining);
                title.Text = active ? "Mining is on" : "Earn Slithy";
                status.Text = MainWindow.MiningStatusText(mining, 2153);
                refresh.Invoke(window, null);
                string expectedLabel = active
                    ? $"Next start: {expectedThreads} thread{(expectedThreads == 1 ? "" : "s")}. Settings"
                    : $"{expectedThreads} CPU thread{(expectedThreads == 1 ? "" : "s")}. Change in Settings";
                if (label.Text != expectedLabel)
                    throw new InvalidOperationException("The Home link must show the saved choice, not the active worker count.");
                foreach (string activation in new[] { "mouse", "enter", "space" })
                {
                    tabs.SelectedIndex = 0;
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    var homeScroll = link.GetVisualAncestors().OfType<ScrollViewer>().First();
                    var position = link.TranslatePoint(new Avalonia.Point(), homeScroll)!.Value;
                    if (!link.IsVisible || link.Bounds.Width < 180 || position.X < 0 || position.Y < 0 ||
                        position.X + link.Bounds.Width > homeScroll.Viewport.Width + 1 || position.Y + link.Bounds.Height > homeScroll.Viewport.Height + 1 ||
                        label.Bounds.Width > link.Bounds.Width || label.Bounds.Height > link.Bounds.Height)
                    {
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(output, $"linux-{width}-mining-shortcut-overflow.png"));
                        throw new InvalidOperationException($"The Home mining shortcut must fit and remain visible without scrolling. " +
                            $"Window {window.Width}x{window.Height}, active={active}, viewport={homeScroll.Viewport}, " +
                            $"position={position}, link={link.Bounds.Size}, text={label.Bounds.Size}.");
                    }
                    object? originalToggle = toggle.Content;
                    if (activation == "mouse")
                    {
                        using var homeImage = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No Home mining shortcut frame.");
                        homeImage.Save(Path.Combine(output, $"linux-{width}-mining-shortcut-home-{(active ? "active" : "stopped")}{suffix}.png"));
                        var point = link.TranslatePoint(new Avalonia.Point(link.Bounds.Width / 2, link.Bounds.Height / 2), window)!.Value;
                        window.MouseDown(point, MouseButton.Left);
                        window.MouseUp(point, MouseButton.Left);
                    }
                    else
                    {
                        if (toggle.IsEnabled)
                        {
                            toggle.Focus(NavigationMethod.Tab);
                            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                            if (!link.IsFocused)
                                throw new InvalidOperationException("Tab must move from the mining button to its Settings shortcut.");
                        }
                        else link.Focus(NavigationMethod.Tab);
                        var key = activation == "enter" ? PhysicalKey.Enter : PhysicalKey.Space;
                        window.KeyPressQwerty(key, RawInputModifiers.None);
                        window.KeyReleaseQwerty(key, RawInputModifiers.None);
                    }
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    var settingsScroll = slider.GetVisualAncestors().OfType<ScrollViewer>().First();
                    position = slider.TranslatePoint(new Avalonia.Point(), settingsScroll)!.Value;
                    if (tabs.SelectedItem != Field("_settingsTab") || !slider.IsFocused || position.Y < 0 ||
                        position.Y + slider.Bounds.Height > settingsScroll.Viewport.Height + 1)
                        throw new InvalidOperationException($"The {activation} mining shortcut must open Settings, reveal the slider and focus it.");
                    if (!ReferenceEquals(miningField.GetValue(window), mining) || !Equals(toggle.Content, originalToggle) ||
                        slider.Value != expectedThreads || System.Text.Json.JsonSerializer.Serialize(settings) != originalSettings)
                        throw new InvalidOperationException("Opening mining settings must not change preferences or active mining.");
                }
                using var image = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No mining shortcut frame.");
                image.Save(Path.Combine(output, $"linux-{width}-mining-shortcut-{(active ? "active" : "stopped")}{suffix}.png"));
            }
        }
        finally
        {
            miningField.SetValue(window, originalMining);
            title.Text = originalTitle; status.Text = originalStatus;
            refresh.Invoke(window, null);
            tabs.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
        }
        Console.WriteLine($"PASS: Home mining shortcut supports mouse, Enter and Space at {width}x{window.Height}, focuses the visible slider and leaves stopped/active mining unchanged.");
    }

    private static void CheckMiningSettings(MainWindow window, string output, int width)
    {
        var controls = window.GetVisualDescendants().OfType<Control>().ToArray();
        var slider = controls.OfType<Slider>().Single(c => c.Name == "MiningThreads");
        var count = controls.OfType<TextBlock>().Single(c => c.Name == "MiningThreadCount");
        var card = controls.OfType<Border>().Single(c => c.Name == "MiningSettings");
        var scroll = slider.GetVisualAncestors().OfType<ScrollViewer>().First();
        var field = typeof(MainWindow).GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var settings = (LinuxSettings)field.GetValue(window)!;
        var shortcut = (TextBlock)((Button)typeof(MainWindow).GetField("_miningSettingsLink", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!).Content!;
        if (slider.Minimum != 1 || slider.Maximum != Environment.ProcessorCount || !slider.IsSnapToTickEnabled || slider.TickFrequency != 1)
            throw new InvalidOperationException("The thread slider must cover whole numbers from one to the available CPU count.");
        foreach (double requested in new[] { 1d, Math.Min(3.4, slider.Maximum), slider.Maximum })
        {
            slider.Value = requested;
            Dispatcher.UIThread.RunJobs();
            int expected = Math.Clamp((int)Math.Round(requested), 1, Environment.ProcessorCount);
            if (slider.Value != expected || settings.GetMiningThreadCount() != expected || !count.Text!.StartsWith(expected + " CPU thread"))
                throw new InvalidOperationException("The selected thread count was not applied to the next-start setting.");
            if (!shortcut.Text!.StartsWith($"Next start: {expected} thread"))
                throw new InvalidOperationException("The Home shortcut must track the next-start choice while mining remains active.");
        }
        if (!slider.IsEnabled) throw new InvalidOperationException("Mining settings should remain editable while mining, for the next start.");
        slider.Value = 1;
        slider.Focus();
        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        if (settings.GetMiningThreadCount() != Math.Min(2, Environment.ProcessorCount))
            throw new InvalidOperationException("The right arrow must select the next CPU thread.");
        window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        if (settings.GetMiningThreadCount() != 1)
            throw new InvalidOperationException("The left arrow must return to one CPU thread.");
        if (Avalonia.Automation.AutomationProperties.GetName(slider) != "CPU mining threads")
            throw new InvalidOperationException("The mining slider needs an accessible name.");
        scroll.Offset = new Avalonia.Vector(0, card.Bounds.Top);
        Dispatcher.UIThread.RunJobs();
        if (slider.Bounds.Width < 300 || slider.Bounds.Right > card.Bounds.Width)
            throw new InvalidOperationException("The CPU slider does not fit the settings card.");
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var image = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No mining settings frame.");
        image.Save(Path.Combine(output, $"linux-{width}-mining-settings.png"));
        Console.WriteLine($"PASS: whole-number CPU slider, bounds, accessible name and next-start setting at {width}px.");
    }

    private static void CheckStartupOnce(MainWindow window)
    {
        var status = window.GetVisualDescendants().OfType<TextBlock>().Single(c => c.Name == "NetworkStatus");
        string? original = status.Text;
        int opened = 0;
        EventHandler handler = (_, _) => opened++;
        window.Opened += handler;
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                status.Text = "Tray restore test";
                window.Hide();
                window.Show();
                Dispatcher.UIThread.RunJobs();
                if (status.Text != "Tray restore test")
                    throw new InvalidOperationException("Restoring from the tray repeated startup and replaced the current display.");
            }
            if (opened != 2)
                throw new InvalidOperationException("The tray restore test must exercise repeated Opened events.");
        }
        finally
        {
            window.Opened -= handler;
            status.Text = original;
        }
        Console.WriteLine("PASS: repeated tray hide/show restores the window without running startup again.");
    }

    private static void CheckWindowChrome(MainWindow window)
    {
        if (!OperatingSystem.IsLinux()) return;
        var controls = window.GetVisualDescendants().OfType<Control>().ToArray();
        var logo = controls.OfType<Image>().Single(c => c.Name == "SlithyTitlebarLogo");
        var maximize = controls.OfType<Button>().Single(c => c.Name == "MaximizeWindow");
        var grips = controls.Where(c => c.Name?.StartsWith("WindowResize", StringComparison.Ordinal) == true).ToArray();
        if (window.SystemDecorations != SystemDecorations.None || !ReferenceEquals(logo.Source, Branding.ApplicationImage) || grips.Length != 8)
            throw new InvalidOperationException("The Linux titlebar needs its logo and resize handles.");
        maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        if (window.WindowState != WindowState.Maximized || grips.Any(c => c.IsVisible))
            throw new InvalidOperationException("A maximized window must hide its resize handles.");
        maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        if (window.WindowState != WindowState.Normal || grips.Any(c => !c.IsVisible))
            throw new InvalidOperationException("Restoring the window must restore its resize handles.");
        Console.WriteLine("PASS: branded Linux titlebar and maximize/restore controls.");
    }

    private static void CheckUpdateMiningControls(MainWindow window)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var fields = new[] { "_ready", "_busy", "_installingUpdate", "_updateAllowsStop", "_stoppingMiningForUpdate", "_mining" }
            .ToDictionary(name => name, name => typeof(MainWindow).GetField(name, flags)
                ?? throw new InvalidOperationException("Missing mining state field: " + name));
        var original = fields.ToDictionary(entry => entry.Key, entry => entry.Value.GetValue(window));
        var refresh = typeof(MainWindow).GetMethod("UpdateControls", flags)
            ?? throw new InvalidOperationException("Mining controls could not be refreshed for the UI test.");
        var button = window.GetVisualDescendants().OfType<Button>().Single(c => c.Name == "MiningToggle");
        try
        {
            fields["_ready"].SetValue(window, true);
            fields["_busy"].SetValue(window, true);
            fields["_installingUpdate"].SetValue(window, true);
            fields["_updateAllowsStop"].SetValue(window, true);
            fields["_stoppingMiningForUpdate"].SetValue(window, false);
            fields["_mining"].SetValue(window, new Slithy_Tove.MiningInfo(true, 250, 4, "test-address", "yespower", 2));
            refresh.Invoke(window, null);
            if (!button.IsEnabled || (string?)button.Content != "Stop mining")
                throw new InvalidOperationException("Active mining must remain stoppable during the update download.");
            var shortcut = (Button)typeof(MainWindow).GetField("_miningSettingsLink", flags)!.GetValue(window)!;
            var slider = (Slider)typeof(MainWindow).GetField("_miningThreads", flags)!.GetValue(window)!;
            if (shortcut.IsEnabled || slider.IsEnabled)
                throw new InvalidOperationException("The mining shortcut must respect the slider's existing busy/update guard.");

            fields["_updateAllowsStop"].SetValue(window, false);
            refresh.Invoke(window, null);
            if (button.IsEnabled) throw new InvalidOperationException("Mining controls must wait during the update handoff.");

            fields["_updateAllowsStop"].SetValue(window, true);
            fields["_stoppingMiningForUpdate"].SetValue(window, true);
            refresh.Invoke(window, null);
            if (button.IsEnabled) throw new InvalidOperationException("A mining stop already in progress must not be sent again.");

            fields["_stoppingMiningForUpdate"].SetValue(window, false);
            fields["_mining"].SetValue(window, new Slithy_Tove.MiningInfo(false, 0, 0, "", "yespower", 2));
            refresh.Invoke(window, null);
            if (button.IsEnabled) throw new InvalidOperationException("An update must not allow mining to start while the wallet is busy.");
        }
        finally
        {
            foreach (var entry in original) fields[entry.Key].SetValue(window, entry.Value);
            refresh.Invoke(window, null);
        }
        Console.WriteLine("PASS: Stop mining stays available during download and waits during handoff or an existing stop request.");
    }

    private static void CheckUpdateNotice(MainWindow window, TabControl tabs, string output, int width)
    {
        var controls = window.GetVisualDescendants().OfType<Control>().ToArray();
        var automatic = controls.OfType<CheckBox>().Single(c => c.Name == "AutomaticUpdateChecks");
        var badge = controls.OfType<Button>().Single(c => c.Name == "UpdateAvailableBadge");
        var notice = controls.OfType<Border>().Single(c => c.Name == "UpdateNotification");
        if (automatic.IsChecked != true || badge.IsVisible || notice.IsVisible)
            throw new InvalidOperationException("Update checks must start enabled without an available-update notice.");
        var update = new LinuxGuiUpdateManifest("0.1.99-beta.1",
            "https://slithy.io/downloads/slithy-linux-gui-test-fixture.tar.gz", new string('a', 64),
            "UI fixture", DateTimeOffset.UtcNow, LinuxGuiUpdateService.Platform,
            LinuxGuiUpdateService.Network, LinuxGuiUpdateService.Genesis);
        string installedRelease = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];
        window.ApplyUpdateNotice(update with { Version = installedRelease });
        if (badge.IsVisible || notice.IsVisible)
            throw new InvalidOperationException("The running assembly's release must not offer itself as an update.");
        window.ApplyUpdateNotice(update);
        Dispatcher.UIThread.RunJobs();
        var updateCard = automatic.GetVisualAncestors().OfType<Border>().First();
        var settingsScroll = automatic.GetVisualAncestors().OfType<ScrollViewer>().First();
        settingsScroll.Offset = new Avalonia.Vector(0, updateCard.Bounds.Top);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using (var image = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No update settings frame."))
            image.Save(Path.Combine(output, $"linux-{width}-update-settings.png"));
        tabs.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        if (!badge.IsVisible || !notice.IsVisible)
            throw new InvalidOperationException("A newer release must show the update badge and notification.");
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using (var image = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No update notification frame."))
            image.Save(Path.Combine(output, $"linux-{width}-update.png"));
        var later = notice.GetVisualDescendants().OfType<Button>().Single(c => c.Content as string == "Later");
        later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        if (notice.IsVisible || !badge.IsVisible)
            throw new InvalidOperationException("Later must dismiss the notice without hiding the update badge.");
        window.ApplyUpdateNotice(update);
        if (notice.IsVisible || !badge.IsVisible)
            throw new InvalidOperationException("A repeat check must not show the same notice again.");
        Console.WriteLine($"PASS: update badge, dismissible notification and repeat-check behavior at {width}px.");
    }

    private static void CheckWalletPicker(string output)
    {
        foreach (var fixture in new[]
        {
            (Names: new[] { "test2", "dan1", "dan1" }, Preferred: "test2", Expected: "test2"),
            (Names: new[] { "test2", "dan1" }, Preferred: "missing", Expected: "dan1"),
            (Names: Array.Empty<string>(), Preferred: "missing", Expected: (string?)null)
        })
        {
            var dialog = Dialogs.CreateWalletDialog("Open wallet", fixture.Names, fixture.Preferred);
            dialog.Show(); Dispatcher.UIThread.RunJobs();
            var controls = dialog.GetVisualDescendants().OfType<Control>().ToArray();
            var picker = controls.OfType<ComboBox>().Single(c => c.Name == "WalletPicker");
            var submit = controls.OfType<Button>().Single(c => c.Name == "WalletSubmit");
            if (OperatingSystem.IsLinux() && (dialog.SystemDecorations != SystemDecorations.None ||
                !controls.OfType<Image>().Any(c => c.Name == "SlithyTitlebarLogo" && ReferenceEquals(c.Source, Branding.ApplicationImage))))
                throw new InvalidOperationException("The wallet dialog titlebar is missing its Slithy logo.");
            if ((string?)picker.SelectedItem != fixture.Expected)
                throw new InvalidOperationException("The wallet picker did not select the saved or first wallet.");
            if (controls.OfType<TextBox>().Any(c => c.Name == "WalletName"))
                throw new InvalidOperationException("Opening an existing wallet must not ask for a typed name.");
            if (picker.ItemCount != fixture.Names.Distinct(StringComparer.Ordinal).Count() || submit.IsEnabled != (fixture.Expected != null))
                throw new InvalidOperationException("The wallet picker mishandled duplicates or an empty list.");
            if (!controls.OfType<Button>().Any(c => c.Content as string == "Create wallet") ||
                !controls.OfType<Button>().Any(c => c.Content as string == "Restore recovery words") ||
                !controls.OfType<Button>().Any(c => c.Content as string == "Restore wallet file"))
                throw new InvalidOperationException("Wallet creation or restore is missing from the open screen.");
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var image = dialog.CaptureRenderedFrame() ?? throw new InvalidOperationException("No wallet picker frame.");
            image.Save(Path.Combine(output, fixture.Expected == null ? "wallet-picker-empty.png" : "wallet-picker.png"));
            dialog.Close(); Dispatcher.UIThread.RunJobs();
        }
        var create = Dialogs.CreateWalletDialog("Create wallet");
        create.Show(); Dispatcher.UIThread.RunJobs();
        if (!create.GetVisualDescendants().OfType<TextBox>().Any(c => c.Name == "WalletName"))
            throw new InvalidOperationException("New wallets still need an editable name.");
        create.Close(); Dispatcher.UIThread.RunJobs();
        Console.WriteLine("PASS: existing-wallet dropdown, saved selection, empty list and create/restore routes.");
    }
}
