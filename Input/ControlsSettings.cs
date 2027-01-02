using System.IO;
using System.Text.Json;

namespace GoldFever.Input;

/// <summary>
/// The player's control preferences — for now how the thumb controls are handed — kept beside the
/// save slots and the sound settings, so they survive a restart. A missing or broken file simply
/// means the defaults are used; nothing here can keep the game from starting. On Android the file
/// lives in the app's private storage folder; on a PC it is <c>%APPDATA%\GoldFever\controls.json</c>.
/// </summary>
public static class ControlsSettings
{
    /// <summary>
    /// The settings file's shape (public members so the serializer can handle it). A player who has
    /// never switched the controls over is right-handed, which is how the phone build has always
    /// laid the thumb controls out: the stick bottom-left, the buttons bottom-right.
    /// </summary>
    public sealed class Document
    {
        public bool LeftHanded { get; set; }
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

    public static string FilePath => Path.Combine(Directory, "controls.json");

    /// <summary>True when the saved preference is left-handed; right-handed when there is no file.</summary>
    public static bool Load()
    {
        try
        {
            string path = FilePath;
            if (!File.Exists(path)) return false;
            Document? saved = JsonSerializer.Deserialize<Document>(File.ReadAllText(path));
            return saved?.LeftHanded ?? false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;   // unreadable settings: keep the default
        }
    }

    /// <summary>Writes the preference to disk; failures are ignored (it is only a preference).</summary>
    public static void Save(bool leftHanded)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Document { LeftHanded = leftHanded }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // a preference that cannot be written is not worth interrupting the game for
        }
    }
}
