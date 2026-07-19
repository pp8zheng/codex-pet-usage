using System.Windows;
using CodexPetUsage.App.Services;

namespace CodexPetUsage.App;

public partial class App : System.Windows.Application
{
    private OverlayWindow? overlay;
    private PetWindowTracker? tracker;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsService = new SettingsService();
        var settings = settingsService.Load();
        overlay = new OverlayWindow(settings.OverlayGapPx);
        var locator = new PetWindowLocator(settings.ManualPetFingerprint);
        tracker = new PetWindowTracker(locator, overlay, settingsService, settings);
        tracker.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tracker?.Dispose();
        overlay?.Close();
        base.OnExit(e);
    }
}
