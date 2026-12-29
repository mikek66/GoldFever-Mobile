using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Window;

namespace GoldFever;

/// <summary>
/// The Android entry point: it unpacks the artwork, builds the game surface and hands the whole
/// screen over to Gold Fever in landscape. The back gesture opens the pause card instead of leaving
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

    /// <summary>The listener Android 13 and later delivers the back gesture to.</summary>
    private BackInvoker? _back;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        AppStorage.Prepare(this);

        _view = new GameView(this);
        SetContentView(_view);

        HideSystemBars();

        // the app targets Android 13 and later, so the system hands the back gesture to the
        // dispatcher instead of calling OnBackPressed: without a callback here, back would leave the
        // shift at once and the pause-first rule would never get a chance to run
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _back = new BackInvoker(this);
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(IOnBackInvokedDispatcher.PriorityDefault, _back);
        }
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

    /// <summary>The back press on Android 12 and older, which still calls this override.</summary>
    public override void OnBackPressed() => HandleSystemBack();

    /// <summary>
    /// One rule for both roads the back gesture can take: the game gets the first say (it closes the
    /// open card, or pauses a running shift) and only the title screen lets the press leave.
    /// </summary>
    private void HandleSystemBack()
    {
        if (_view.HandleBack()) return;
        Finish();
    }

    /// <summary>The back-invoked callback Android 13 and later fires, forwarding to the same rule.</summary>
    private sealed class BackInvoker : Java.Lang.Object, IOnBackInvokedCallback
    {
        private readonly MainActivity _activity;

        public BackInvoker(MainActivity activity) => _activity = activity;

        public void OnBackInvoked() => _activity.HandleSystemBack();
    }
}
