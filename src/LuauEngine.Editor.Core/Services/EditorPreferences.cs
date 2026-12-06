using System.Text.Json;

namespace LuauEngine.Editor.Core.Services;

// persisted editor preferences; corrupt files fall back to defaults rather than blocking startup
public sealed class EditorPreferences
{
    public double CameraOrbitSensitivity { get; set; } = 1.0;

    public bool InvertCameraY { get; set; }

    public double CameraZoomSensitivity { get; set; } = 1.0;

    public bool SnapEnabled { get; set; }

    public double MoveSnapStep { get; set; } = 0.5;

    public double RotateSnapDegrees { get; set; } = 15.0;

    public double ScaleSnapStep { get; set; } = 0.1;

    public double AssetTileSize { get; set; } = 84.0;

    public bool HotReloadEnabled { get; set; } = true;

    public bool ShowOverlays { get; set; } = true;

    public bool ShowScreenGuiPreview { get; set; } = true;

    public bool ShowPlayDiagnostics { get; set; }

    public static EditorPreferences Sanitized(EditorPreferences value)
    {
        return new EditorPreferences
        {
            CameraOrbitSensitivity = ClampFinite(value.CameraOrbitSensitivity, 0.1, 5.0, 1.0),
            InvertCameraY = value.InvertCameraY,
            CameraZoomSensitivity = ClampFinite(value.CameraZoomSensitivity, 0.1, 5.0, 1.0),
            SnapEnabled = value.SnapEnabled,
            MoveSnapStep = ClampFinite(value.MoveSnapStep, 0.01, 100.0, 0.5),
            RotateSnapDegrees = ClampFinite(value.RotateSnapDegrees, 0.1, 180.0, 15.0),
            ScaleSnapStep = ClampFinite(value.ScaleSnapStep, 0.01, 10.0, 0.1),
            AssetTileSize = ClampFinite(value.AssetTileSize, 56.0, 120.0, 84.0),
            HotReloadEnabled = value.HotReloadEnabled,
            ShowOverlays = value.ShowOverlays,
            ShowScreenGuiPreview = value.ShowScreenGuiPreview,
            ShowPlayDiagnostics = value.ShowPlayDiagnostics
        };
    }

    private static double ClampFinite(double value, double minimum, double maximum, double fallback)
    {
        if (!double.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, minimum, maximum);
    }
}

public sealed class EditorPreferencesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
    private readonly string filePath;

    public EditorPreferencesStore(string? filePath = null)
    {
        this.filePath = filePath ?? DefaultPath();
    }

    public string FilePath => filePath;

    public static string DefaultPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".config",
            "luau-engine",
            "editor-preferences.json");
    }

    public EditorPreferences Load()
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return new EditorPreferences();
            }

            EditorPreferences? loaded = JsonSerializer.Deserialize<EditorPreferences>(
                File.ReadAllText(filePath),
                JsonOptions);
            return EditorPreferences.Sanitized(loaded ?? new EditorPreferences());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new EditorPreferences();
        }
    }

    public void Save(EditorPreferences preferences)
    {
        try
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            EditorPreferences sanitized = EditorPreferences.Sanitized(preferences);
            File.WriteAllText(filePath, JsonSerializer.Serialize(sanitized, JsonOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // preferences are convenience state; failing to save must never interrupt editing
        }
    }
}
