using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Runtime;

namespace LuauEngine.Editor.Core.ViewModels;

// editor card for the project .inputmap asset; rows edit names and comma-separated bindings, then save strict json
public sealed partial class InputMapAssetEditorViewModel : ObservableObject
{
    private readonly string fullPath;
    private readonly Action onSaved;

    [ObservableProperty]
    private string assetName = string.Empty;

    [ObservableProperty]
    private string relativePath = string.Empty;

    [ObservableProperty]
    private string validationError = string.Empty;

    [ObservableProperty]
    private bool hasValidationError;

    private InputMapAssetEditorViewModel(string fullPath, string relativePath, Action onSaved)
    {
        this.fullPath = fullPath;
        RelativePath = relativePath;
        AssetName = Path.GetFileNameWithoutExtension(fullPath);
        this.onSaved = onSaved;
    }

    public ObservableCollection<InputActionRowViewModel> Actions { get; } = new();

    public ObservableCollection<InputAxisRowViewModel> Axes { get; } = new();

    public static InputMapAssetEditorViewModel? Load(string fullPath, string relativePath, Action onSaved)
    {
        InputMapAssetEditorViewModel editor = new(fullPath, relativePath, onSaved);
        try
        {
            editor.ReadFile();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            editor.ValidationError = exception.Message;
            editor.HasValidationError = true;
        }

        return editor;
    }

    [RelayCommand]
    private void AddAction()
    {
        Actions.Add(new InputActionRowViewModel("new_action", "Space", RemoveAction));
    }

    [RelayCommand]
    private void AddAxis()
    {
        Axes.Add(new InputAxisRowViewModel("new_axis", "A", "D", "S", "W", RemoveAxis));
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        LoadMap(InputMap.Default);
        ValidationError = string.Empty;
        HasValidationError = false;
    }

    [RelayCommand]
    private void Save()
    {
        if (!TryBuildMap(out InputMap? map, out string error))
        {
            ValidationError = error;
            HasValidationError = true;
            return;
        }

        ValidationError = string.Empty;
        HasValidationError = false;
        File.WriteAllText(fullPath, InputMapSerializer.Serialize(map!));
        onSaved();
    }

    private void ReadFile()
    {
        InputMap map = InputMapSerializer.Deserialize(File.ReadAllText(fullPath), fullPath);
        LoadMap(map);
    }

    private void LoadMap(InputMap map)
    {
        Actions.Clear();
        foreach (InputAction action in map.Actions)
        {
            Actions.Add(new InputActionRowViewModel(
                action.Name,
                JoinBindings(action.Bindings),
                RemoveAction));
        }

        Axes.Clear();
        foreach (InputAxis axis in map.Axes)
        {
            Axes.Add(new InputAxisRowViewModel(
                axis.Name,
                JoinBindings(axis.NegativeX),
                JoinBindings(axis.PositiveX),
                JoinBindings(axis.NegativeY),
                JoinBindings(axis.PositiveY),
                RemoveAxis));
        }
    }

    private bool TryBuildMap(out InputMap? map, out string error)
    {
        map = null;
        List<InputAction> actions = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (InputActionRowViewModel row in Actions)
        {
            if (!ValidateName(row.Name, names, out error))
            {
                return false;
            }

            string owner = "action '" + row.Name + "'";
            if (!TryParseBindings(row.BindingsText, owner, out InputBinding[] bindings, out error))
            {
                return false;
            }

            if (bindings.Length == 0)
            {
                error = "Action '" + row.Name + "' needs at least one binding.";
                return false;
            }

            actions.Add(new InputAction(row.Name.Trim(), bindings));
        }

        List<InputAxis> axes = new();
        foreach (InputAxisRowViewModel row in Axes)
        {
            if (!ValidateName(row.Name, names, out error))
            {
                return false;
            }

            string owner = "axis '" + row.Name + "'";
            if (!TryParseBindings(row.NegativeXText, owner + " negativeX", out InputBinding[] negativeX, out error) ||
                !TryParseBindings(row.PositiveXText, owner + " positiveX", out InputBinding[] positiveX, out error) ||
                !TryParseBindings(row.NegativeYText, owner + " negativeY", out InputBinding[] negativeY, out error) ||
                !TryParseBindings(row.PositiveYText, owner + " positiveY", out InputBinding[] positiveY, out error))
            {
                return false;
            }

            axes.Add(new InputAxis(row.Name.Trim(), negativeX, positiveX, negativeY, positiveY));
        }

        try
        {
            map = new InputMap(actions, axes);
        }
        catch (ArgumentException exception)
        {
            error = exception.Message;
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool ValidateName(string name, HashSet<string> names, out string error)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Action and axis names cannot be empty.";
            return false;
        }

        if (!names.Add(name.Trim()))
        {
            error = "Input name '" + name.Trim() + "' is used twice.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryParseBindings(
        string text,
        string owner,
        out InputBinding[] bindings,
        out string error)
    {
        List<InputBinding> parsed = new();
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                parsed.Add(InputMapSerializer.ParseBinding(part, "input map editor", owner));
            }
            catch (InvalidOperationException exception)
            {
                bindings = Array.Empty<InputBinding>();
                error = exception.Message;
                return false;
            }
        }

        bindings = parsed.ToArray();
        error = string.Empty;
        return true;
    }

    private static string JoinBindings(IReadOnlyList<InputBinding> bindings)
    {
        return string.Join(", ", bindings.Select(binding => binding.ToString()));
    }

    private void RemoveAction(InputActionRowViewModel row)
    {
        Actions.Remove(row);
    }

    private void RemoveAxis(InputAxisRowViewModel row)
    {
        Axes.Remove(row);
    }
}

public sealed partial class InputActionRowViewModel : ObservableObject
{
    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private string bindingsText;

    public InputActionRowViewModel(string name, string bindingsText, Action<InputActionRowViewModel> remove)
    {
        this.name = name;
        this.bindingsText = bindingsText;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public IRelayCommand RemoveCommand { get; }
}

public sealed partial class InputAxisRowViewModel : ObservableObject
{
    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private string negativeXText;

    [ObservableProperty]
    private string positiveXText;

    [ObservableProperty]
    private string negativeYText;

    [ObservableProperty]
    private string positiveYText;

    public InputAxisRowViewModel(
        string name,
        string negativeXText,
        string positiveXText,
        string negativeYText,
        string positiveYText,
        Action<InputAxisRowViewModel> remove)
    {
        this.name = name;
        this.negativeXText = negativeXText;
        this.positiveXText = positiveXText;
        this.negativeYText = negativeYText;
        this.positiveYText = positiveYText;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public IRelayCommand RemoveCommand { get; }
}
