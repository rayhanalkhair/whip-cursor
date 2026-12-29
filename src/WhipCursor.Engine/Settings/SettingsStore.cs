using System.Text.Json;
using System.Text.Json.Serialization;

namespace WhipCursor.Engine.Settings;

/// <summary>
/// Reads and writes the settings file. A file without a "Version" was written by v0.1.0 and is converted
/// while reading; the original is copied aside before the first write replaces it.
/// </summary>
public sealed class SettingsStore(string path, Action<string> log)
{
    private const int CurrentVersion = 2;
    private const int ReadAttempts = 4;
    private const int ReadRetryMilliseconds = 50;

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path = Path.GetFullPath(path);
    private bool _originalIsSafe;

    /// <summary>True when the file exists but could not be read, so <see cref="Load"/> gave defaults instead.</summary>
    public bool LoadFailed { get; private set; }

    /// <summary>Never throws. A missing or unreadable file gives the defaults.</summary>
    public WhipSettings Load()
    {
        LoadFailed = false;
        try
        {
            if (!File.Exists(_path)) return new WhipSettings();

            string text = ReadPatiently();
            if (Parse(text) is { } root) return (IsV1(root) ? ReadV1(root) : ReadV2(root)).Clamped();

            File.Copy(_path, SiblingPath("bad"), overwrite: true);
            log("The settings file could not be understood. Using defaults; the file was copied to settings.bad.json.");
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            LoadFailed = true;
            _originalIsSafe = false;
            log($"The settings file could not be read. Using defaults. {ex.Message}");
        }
        return new WhipSettings();
    }

    /// <summary>Writes to a temporary file, then replaces the old one, so a failure never leaves half a file.</summary>
    public bool TrySave(WhipSettings settings, out string? error)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            KeepOriginal();
            string temp = _path + ".tmp";
            File.WriteAllText(temp, Write(settings.Clamped()));
            File.Move(temp, _path, overwrite: true);
            error = null;
            return true;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            error = ex.Message;
            log($"The settings could not be saved. {ex.Message}");
            return false;
        }
    }

    // Antivirus and sync tools can hold a file for a moment, just when the app starts with Windows.
    private string ReadPatiently()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(_path);
            }
            catch (IOException) when (attempt < ReadAttempts)
            {
                Thread.Sleep(ReadRetryMilliseconds);
            }
        }
    }

    private void KeepOriginal()
    {
        if (_originalIsSafe) return;
        if (File.Exists(_path))
        {
            // The settings about to be written started from defaults, not from this file.
            if (LoadFailed) File.Copy(_path, SiblingPath("unread"), overwrite: true);

            var root = Parse(File.ReadAllText(_path));
            if (root is null) File.Copy(_path, SiblingPath("bad"), overwrite: true);
            else if (IsV1(root.Value) && !File.Exists(SiblingPath("v1"))) File.Copy(_path, SiblingPath("v1"));
        }
        _originalIsSafe = true;
    }

    private string SiblingPath(string tag) =>
        Path.Combine(Path.GetDirectoryName(_path)!, $"{Path.GetFileNameWithoutExtension(_path)}.{tag}.json");

    private static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException;

    /// <summary>The root object, or null when the text is not a JSON object.</summary>
    private static JsonElement? Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsV1(JsonElement root) => Find(root, "Version") is null;

    private static WhipSettings ReadV1(JsonElement root)
    {
        var defaults = new WhipSettings();
        return defaults with
        {
            Enabled = ReadBool(root, "Enabled", defaults.Enabled),
            VolumePercent = ReadWord(root, "Volume") switch
            {
                "MUTE" => 0, "LOW" => 25, "MEDIUM" => 50, "HIGH" => 85, _ => defaults.VolumePercent,
            },
            LengthDip = ReadWord(root, "Length") switch
            {
                "SHORT" => 80, "MEDIUM" => 120, "LONG" => 180, _ => defaults.LengthDip,
            },
            FlickSpeedDip = ReadWord(root, "Sensitivity") switch
            {
                "LOW" => 7000, "MEDIUM" => 5000, "HIGH" => 3500, _ => defaults.FlickSpeedDip,
            },
            CrackEffect = ReadBool(root, "SparksEnabled", defaults.CrackEffect),
            StartWithWindows = ReadBool(root, "StartWithWindows", defaults.StartWithWindows),
        };
    }

    private static WhipSettings ReadV2(JsonElement root)
    {
        var defaults = new WhipSettings();
        return new WhipSettings
        {
            Enabled = ReadBool(root, nameof(WhipSettings.Enabled), defaults.Enabled),
            Style = ReadEnum(root, nameof(WhipSettings.Style), defaults.Style),
            VolumePercent = ReadInt(root, nameof(WhipSettings.VolumePercent), defaults.VolumePercent),
            LengthDip = ReadInt(root, nameof(WhipSettings.LengthDip), defaults.LengthDip),
            FlickSpeedDip = ReadInt(root, nameof(WhipSettings.FlickSpeedDip), defaults.FlickSpeedDip),
            CrackEffect = ReadBool(root, nameof(WhipSettings.CrackEffect), defaults.CrackEffect),
            StartWithWindows = ReadBool(root, nameof(WhipSettings.StartWithWindows), defaults.StartWithWindows),
            Shortcut = Find(root, nameof(WhipSettings.Shortcut)) is { ValueKind: JsonValueKind.Object } shortcut
                ? new Shortcut(
                    ReadEnum(shortcut, nameof(Shortcut.Modifiers), ShortcutModifiers.None),
                    ReadInt(shortcut, nameof(Shortcut.Key), 0))
                : defaults.Shortcut,
        };
    }

    private static string Write(WhipSettings s) => JsonSerializer.Serialize(
        new
        {
            Version = CurrentVersion,
            s.Enabled,
            s.Style,
            s.VolumePercent,
            s.LengthDip,
            s.FlickSpeedDip,
            s.CrackEffect,
            s.StartWithWindows,
            Shortcut = new { s.Shortcut.Modifiers, s.Shortcut.Key },
        },
        WriteOptions);

    // v0.1.0 ignored case in names, so a hand-edited file keeps working.
    private static JsonElement? Find(JsonElement root, string name)
    {
        foreach (var property in root.EnumerateObject())
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property.Value;
        return null;
    }

    private static bool ReadBool(JsonElement root, string name, bool fallback) =>
        Find(root, name)?.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => fallback };

    private static int ReadInt(JsonElement root, string name, int fallback) =>
        Find(root, name) is { ValueKind: JsonValueKind.Number } value
            ? (int)Math.Clamp(Math.Round(value.GetDouble()), int.MinValue, int.MaxValue)
            : fallback;

    private static T ReadEnum<T>(JsonElement root, string name, T fallback) where T : struct, Enum =>
        Find(root, name) is { ValueKind: JsonValueKind.String } value && Enum.TryParse(value.GetString(), true, out T parsed)
            ? parsed
            : fallback;

    private static string? ReadWord(JsonElement root, string name) =>
        Find(root, name) is { ValueKind: JsonValueKind.String } value ? value.GetString()!.Trim().ToUpperInvariant() : null;
}
