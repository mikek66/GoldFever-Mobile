using System.IO;
using System.Text.Json;

namespace GoldFever.Audio;

/// <summary>
/// The player's feedback settings — sound on/off, the master volume and the vibration motor — kept
/// beside the save slots, so they survive a restart. A missing or broken file simply means the
/// defaults are used; nothing here can keep the game from starting. On Android the file lives in the
/// app's private storage folder; on a PC it is the desktop game's <c>%APPDATA%\GoldFever\sound.json</c>.
/// </summary>
public static class SoundSettings
{
    /// <summary>Volume a player who has never touched the slider starts with.</summary>
    public const double DefaultVolume = 0.7;

    /// <summary>
    /// The settings file's shape (public members so the serializer can handle it). A file written
    /// before vibration was a setting has no <see cref="Haptics"/> in it and loads with the default
    /// of on, which is what the motor should be doing for a player who has never switched it off.
    /// </summary>
    public sealed class Document
    {
        public bool Enabled { get; set; } = true;
        public double Volume { get; set; } = DefaultVolume;
        public bool Haptics { get; set; } = true;
    }

    /// <summary>The game's own folder: private app storage on Android, %APPDATA%\GoldFever on a PC.</summary>
    public static string Directory
    {
        get
        {
            if (!string.IsNullOrEmpty(AppStorage.Root))
            {
                System.IO.Directory.CreateDirectory(AppStorage.SettingsDir);
                return AppStorage.SettingsDir;
            }
            string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(root)) root = AppContext.BaseDirectory;
            return Path.Combine(root, "GoldFever");
        }
    }

    public static string FilePath => Path.Combine(Directory, "sound.json");

    /// <summary>
    /// Applies the saved settings to <paramref name="audio"/> and <paramref name="haptics"/> (defaults
    /// when there are none). The motor is optional: a caller with no vibration to set up passes only
    /// the mixer.
    /// </summary>
    public static void Load(AudioEngine audio, HapticEngine? haptics = null)
    {
        audio.Enabled = true;
        audio.Volume = DefaultVolume;
        if (haptics != null) haptics.Enabled = true;
        try
        {
            string path = FilePath;
            if (!File.Exists(path)) return;
            Document? saved = JsonSerializer.Deserialize<Document>(File.ReadAllText(path));
            if (saved == null) return;
            audio.Enabled = saved.Enabled;
            audio.Volume = Math.Clamp(saved.Volume, 0.0, 1.0);
            if (haptics != null) haptics.Enabled = saved.Haptics;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // unreadable settings: keep the defaults
        }
    }

    /// <summary>Writes the current settings to disk; failures are ignored (they are only a preference).</summary>
    public static void Save(AudioEngine audio, HapticEngine? haptics = null)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            Document document = new()
            {
                Enabled = audio.Enabled,
                Volume = audio.Volume,
                Haptics = haptics?.Enabled ?? true,
            };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(document));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // a preference that cannot be written is not worth interrupting the game for
        }
    }
}
