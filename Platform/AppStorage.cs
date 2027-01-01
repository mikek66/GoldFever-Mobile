using Android.Content;

namespace GoldFever;

/// <summary>
/// Where the game keeps its files on the phone. The sprite sheets travel inside the APK as Android
/// assets; on the first launch they are unpacked into the app's own files folder, so the desktop
/// atlas loader can read them with ordinary file IO. The three save slots and the sound settings
/// live beside them, in the app's private storage.
/// </summary>
public static class AppStorage
{
    /// <summary>Bump this when the artwork itself changes, to force a fresh unpack.</summary>
    /// <remarks>2: the two loose decoration pictures (Horses.jpeg, Wagon.jpeg) joined the sheets.</remarks>
    private const int AssetVersion = 2;

    private const string AssetFolderName = "assets";
    private const string StampFileName = "assets.version";

    /// <summary>The app's private files directory (set once at start-up).</summary>
    public static string Root { get; private set; } = "";

    /// <summary>Flat folder holding Sheet1..15.jpeg, the two decoration pictures and the program artwork.</summary>
    public static string AssetDir => Path.Combine(Root, AssetFolderName);

    /// <summary>The three save slots.</summary>
    public static string SaveDir => Path.Combine(Root, "saves");

    /// <summary>Where the sound preferences are kept.</summary>
    public static string SettingsDir => Path.Combine(Root, "settings");

    public static void Prepare(Context context)
    {
        Root = context.FilesDir?.AbsolutePath ?? Path.GetTempPath();
        Directory.CreateDirectory(SaveDir);
        Directory.CreateDirectory(SettingsDir);
        ExtractAssets(context);
    }

    /// <summary>Copies the packed artwork into <see cref="AssetDir"/> (once per asset version).</summary>
    private static void ExtractAssets(Context context)
    {
        Directory.CreateDirectory(AssetDir);
        string stampPath = Path.Combine(Root, StampFileName);
        try
        {
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == AssetVersion.ToString())
                return;
        }
        catch (IOException)
        {
            // an unreadable stamp just means the assets are unpacked again
        }

        Android.Content.Res.AssetManager? assets = context.Assets;
        if (assets == null) return;

        // the APK may keep the artwork under "assets/" or under "assets/Assets/" depending on how
        // the build packed it; either way every file is flattened into AssetDir
        foreach (string folder in new[] { AssetFolderName, "Assets", "" })
        {
            string[]? files = null;
            try { files = assets.List(folder); }
            catch (Exception) { files = null; }
            if (files == null || files.Length == 0) continue;

            foreach (string name in files)
            {
                string assetPath = string.IsNullOrEmpty(folder) ? name : $"{folder}/{name}";
                try
                {
                    using Stream input = assets.Open(assetPath);
                    using FileStream output = File.Create(Path.Combine(AssetDir, name));
                    input.CopyTo(output);
                }
                catch (Exception)
                {
                    // a folder entry or an unreadable file: skip it, the loader reports what is missing
                }
            }

            if (File.Exists(Path.Combine(AssetDir, "Sheet1.jpeg"))) break;
        }

        try { File.WriteAllText(stampPath, AssetVersion.ToString()); }
        catch (IOException) { }
    }
}
