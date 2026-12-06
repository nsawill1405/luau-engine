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
    private string statesText = string.Empty;

    [ObservableProperty]
    private string transitionsText = string.Empty;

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

        StatesText = string.Join("\n", data.States.Select(state =>
            state.Name + " | " + state.Clip + " | " + state.Speed.ToString(CultureInfo.InvariantCulture)));
        TransitionsText = string.Join("\n", data.Transitions.Select(transition =>
            transition.From + " | " + transition.To + " | " + transition.Parameter + " | " +
            ConditionName(transition.Condition) + " | " + transition.Value.ToString(CultureInfo.InvariantCulture)));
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

        if (!TryReadStates(clips, out IReadOnlyList<SpriteAnimationStateData> states, out error) ||
            !TryReadTransitions(states, out IReadOnlyList<SpriteAnimationTransitionData> transitions, out error))
        {
            return false;
        }

        animation = new SpriteAnimationData(
            texture,
            frameWidth,
            frameHeight,
            spacing,
            margin,
            clips,
            states,
            transitions);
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

    private bool TryReadStates(
        IReadOnlyList<SpriteAnimationClipData> clips,
        out IReadOnlyList<SpriteAnimationStateData> states,
        out string error)
    {
        List<SpriteAnimationStateData> parsed = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (string line in ReadLines(StatesText))
        {
            string[] parts = line.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length != 3 ||
                string.IsNullOrWhiteSpace(parts[0]) ||
                string.IsNullOrWhiteSpace(parts[1]) ||
                !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double speed) ||
                !double.IsFinite(speed) || speed <= 0.0)
            {
                states = Array.Empty<SpriteAnimationStateData>();
                error = "States must use: name | clip | positive speed.";
                return false;
            }

            if (!names.Add(parts[0]))
            {
                states = Array.Empty<SpriteAnimationStateData>();
                error = "State name '" + parts[0] + "' is used twice.";
                return false;
            }

            if (!clips.Any(clip => clip.Name == parts[1]))
            {
                states = Array.Empty<SpriteAnimationStateData>();
                error = "State '" + parts[0] + "' uses missing clip '" + parts[1] + "'.";
                return false;
            }

            parsed.Add(new SpriteAnimationStateData(parts[0], parts[1], speed));
        }

        states = parsed;
        error = string.Empty;
        return true;
    }

    private bool TryReadTransitions(
        IReadOnlyList<SpriteAnimationStateData> states,
        out IReadOnlyList<SpriteAnimationTransitionData> transitions,
        out string error)
    {
        List<SpriteAnimationTransitionData> parsed = new();
        foreach (string line in ReadLines(TransitionsText))
        {
            string[] parts = line.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length != 5)
            {
                transitions = Array.Empty<SpriteAnimationTransitionData>();
                error = "Transitions must use: from | to | parameter | condition | value.";
                return false;
            }

            SpriteAnimationTransitionCondition? condition = parts[3] switch
            {
                "greater" => SpriteAnimationTransitionCondition.Greater,
                "less" => SpriteAnimationTransitionCondition.Less,
                "equal" => SpriteAnimationTransitionCondition.Equal,
                "notEqual" => SpriteAnimationTransitionCondition.NotEqual,
                _ => null
            };
            bool validStates = (parts[0] == "*" || states.Any(state => state.Name == parts[0])) &&
                states.Any(state => state.Name == parts[1]);
            if (condition is null || !validStates || string.IsNullOrWhiteSpace(parts[2]) ||
                !double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                !double.IsFinite(value))
            {
                transitions = Array.Empty<SpriteAnimationTransitionData>();
                error = "Transition '" + line + "' is invalid. Conditions: greater, less, equal, notEqual.";
                return false;
            }

            parsed.Add(new SpriteAnimationTransitionData(
                parts[0],
                parts[1],
                parts[2],
                condition.Value,
                value));
        }

        transitions = parsed;
        error = string.Empty;
        return true;
    }

    private static IEnumerable<string> ReadLines(string text)
    {
        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string ConditionName(SpriteAnimationTransitionCondition condition)
    {
        return condition switch
        {
            SpriteAnimationTransitionCondition.Greater => "greater",
            SpriteAnimationTransitionCondition.Less => "less",
            SpriteAnimationTransitionCondition.Equal => "equal",
            _ => "notEqual"
        };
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
