using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;

namespace GoldFever;

/// <summary>
/// The Android entry point: it unpacks the artwork, builds the game surface and hands the whole
/// screen over to Gold Fever in landscape. The back button opens the pause card instead of leaving
/// mid-shift (a second press from the pause card still exits).
/// </summary>
[Activity(Label = "Gold Fever",
          Theme = "@style/GoldFeverTheme",
          MainLauncher = true,
          ScreenOrientation = ScreenOrientation.SensorLandscape,
          ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden,
          HardwareAccelerated = true)]
public sealed class MainActivity : Activity
{
    private GameView _view = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        AppStorage.Prepare(this);

        _view = new GameView(this);
        SetContentView(_view);

        HideSystemBars();
    }

    protected override void OnResume()
    {
        base.OnResume();
        HideSystemBars();
        _view.Resume();
    }

    protected override void OnPause()
    {
        _view.Pause();
        base.OnPause();
    }

    /// <summary>Immersive full-screen: the HUD owns every corner of the display.</summary>
    private void HideSystemBars()
    {
        if (Window?.DecorView == null) return;
#pragma warning disable CA1422 // the immersive flags still work on every supported release
        Window.DecorView.SystemUiFlags = SystemUiFlags.ImmersiveSticky | SystemUiFlags.HideNavigation
            | SystemUiFlags.Fullscreen | SystemUiFlags.LayoutStable
            | SystemUiFlags.LayoutHideNavigation | SystemUiFlags.LayoutFullscreen;
#pragma warning restore CA1422
    }

    public override void OnBackPressed()
    {
        if (_view.HandleBack()) return;
        base.OnBackPressed();
    }
}
