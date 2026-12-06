using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;

namespace LuauEngine.Editor.Core.ViewModels;

// inspector editor for .spriteanim assets: atlas dimensions plus editable clip rows saved as strict json
public sealed partial class SpriteAnimationAssetEditorViewModel : ObservableObject
{
    private readonly string fullPath;
    private readonly Action onSaved;

    [ObservableProperty]
    private string assetName = string.Empty;

    [ObservableProperty]
    private string relativePath = string.Empty;

    [ObservableProperty]
    private string textureAssetId = string.Empty;

    [ObservableProperty]
    private string frameWidthText = "16";

    [ObservableProperty]
    private string frameHeightText = "16";

    [ObservableProperty]
    private string spacingText = "0";

    [ObservableProperty]
    private string marginText = "0";

    [ObservableProperty]
    private string validationError = string.Empty;

    [ObservableProperty]
    private bool hasValidationError;

    private SpriteAnimationAssetEditorViewModel(string fullPath, string relativePath, Action onSaved)
    {
        this.fullPath = fullPath;
        RelativePath = relativePath;
        AssetName = Path.GetFileNameWithoutExtension(fullPath);
        this.onSaved = onSaved;
    }

    public ObservableCollection<SpriteAnimationClipRowViewModel> Clips { get; } = new();

    public static SpriteAnimationAssetEditorViewModel Load(string fullPath, string relativePath, Action onSaved)
    {
        SpriteAnimationAssetEditorViewModel editor = new(fullPath, relativePath, onSaved);
        try
        {
            editor.ReadFile();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or AssetImportException)
        {
            editor.ValidationError = exception.Message;
            editor.HasValidationError = true;
        }

        return editor;
    }

    [RelayCommand]
    private void AddClip()
    {
        Clips.Add(new SpriteAnimationClipRowViewModel("new_clip", "0", "4", true, RemoveClip));
    }

    [RelayCommand]
    private void Save()
    {
        if (!TryBuildAnimation(out SpriteAnimationData? animation, out string error))
        {
            ValidationError = error;
            HasValidationError = true;
            return;
        }

        ValidationError = string.Empty;
        HasValidationError = false;
        File.WriteAllText(fullPath, SpriteAnimationSerializer.Serialize(animation!));
        onSaved();
    }

    private void ReadFile()
    {
        SpriteAnimationData data = SpriteAnimationSerializer.Deserialize(File.ReadAllText(fullPath), fullPath);
        TextureAssetId = data.Texture?.ToString() ?? string.Empty;
        FrameWidthText = data.FrameWidth.ToString(CultureInfo.InvariantCulture);
        FrameHeightText = data.FrameHeight.ToString(CultureInfo.InvariantCulture);
        SpacingText = data.Spacing.ToString(CultureInfo.InvariantCulture);
        MarginText = data.Margin.ToString(CultureInfo.InvariantCulture);
        Clips.Clear();
        foreach (SpriteAnimationClipData clip in data.Clips)
        {
            Clips.Add(new SpriteAnimationClipRowViewModel(
                clip.Name,
                string.Join(", ", clip.Frames),
                clip.FramesPerSecond.ToString(CultureInfo.InvariantCulture),
                clip.Loop,
                RemoveClip));
        }
    }

    private bool TryBuildAnimation(out SpriteAnimationData? animation, out string error)
    {
        animation = null;
        AssetId? texture = null;
        if (!string.IsNullOrWhiteSpace(TextureAssetId))
        {
            if (!Guid.TryParseExact(TextureAssetId.Trim(), "D", out Guid textureGuid) || textureGuid == Guid.Empty)
            {
                error = "Texture asset id must be empty or a non-empty GUID in D format.";
                return false;
            }

            texture = new AssetId(textureGuid);
        }

        if (!TryReadInt(FrameWidthText, "Frame width", 1, out int frameWidth, out error) ||
            !TryReadInt(FrameHeightText, "Frame height", 1, out int frameHeight, out error) ||
            !TryReadInt(SpacingText, "Spacing", 0, out int spacing, out error) ||
            !TryReadInt(MarginText, "Margin", 0, out int margin, out error))
        {
            return false;
        }

        List<SpriteAnimationClipData> clips = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (SpriteAnimationClipRowViewModel row in Clips)
        {
            string name = row.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Clip names cannot be empty.";
                return false;
            }

            if (!names.Add(name))
            {
                error = "Clip name '" + name + "' is used twice.";
                return false;
            }

            if (!TryReadFrames(row.FramesText, name, out IReadOnlyList<int> frames, out error) ||
                !TryReadPositiveDouble(row.FramesPerSecondText, name, out double framesPerSecond, out error))
            {
                return false;
            }

            clips.Add(new SpriteAnimationClipData(name, frames, framesPerSecond, row.Loop));
        }

        if (clips.Count == 0)
        {
            error = "Add at least one clip.";
            return false;
        }

        animation = new SpriteAnimationData(texture, frameWidth, frameHeight, spacing, margin, clips);
        error = string.Empty;
        return true;
    }

    private static bool TryReadInt(
        string text,
        string label,
        int minimum,
        out int value,
        out string error)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || value < minimum)
        {
            error = label + " must be an integer greater than or equal to " + minimum + ".";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryReadPositiveDouble(
        string text,
        string clipName,
        out double value,
        out string error)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
            !double.IsFinite(value) ||
            value <= 0.0)
        {
            error = "Clip '" + clipName + "' frames per second must be finite and positive.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryReadFrames(
        string text,
        string clipName,
        out IReadOnlyList<int> frames,
        out string error)
    {
        List<int> parsed = new();
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int frame) || frame < 0)
            {
                frames = Array.Empty<int>();
                error = "Clip '" + clipName + "' frames must be comma-separated non-negative integers.";
                return false;
            }

            parsed.Add(frame);
        }

        if (parsed.Count == 0)
        {
            frames = Array.Empty<int>();
            error = "Clip '" + clipName + "' needs at least one frame.";
            return false;
        }

        frames = parsed;
        error = string.Empty;
        return true;
    }

    private void RemoveClip(SpriteAnimationClipRowViewModel row)
    {
        Clips.Remove(row);
    }
}

public sealed partial class SpriteAnimationClipRowViewModel : ObservableObject
{
    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private string framesText;

    [ObservableProperty]
    private string framesPerSecondText;

    [ObservableProperty]
    private bool loop;

    public SpriteAnimationClipRowViewModel(
        string name,
        string framesText,
        string framesPerSecondText,
        bool loop,
        Action<SpriteAnimationClipRowViewModel> remove)
    {
        this.name = name;
        this.framesText = framesText;
        this.framesPerSecondText = framesPerSecondText;
        this.loop = loop;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public IRelayCommand RemoveCommand { get; }
}
