using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string SmartInsertObjectCategory = "3D Object";
    private const string SmartInsertLightCategory = "Light";
    private const string SmartInsertContainerCategory = "Container";
    private const string SmartInsertUiCategory = "2D/UI";

    private static readonly SmartInsertOption[] ObjectInsertOptions =
    {
        new("Part", "Mesh", SmartInsertObjectCategory, "Textured 3D mesh part"),
        new("Sprite", "Sprite", SmartInsertObjectCategory, "2D image in the scene"),
        new("Camera", "Camera", SmartInsertObjectCategory, "Scene camera"),
        new("Directional Light", "DirectionalLight", SmartInsertLightCategory, "Sun-like directional light"),
        new("Empty", "Empty", SmartInsertContainerCategory, "Empty organizational object"),
        new("ScreenGui", "ScreenGui", SmartInsertUiCategory, "Top-level screen UI container")
    };

    private static readonly SmartInsertOption[] GuiInsertOptions =
    {
        new("Frame", "Frame", SmartInsertUiCategory, "Rectangular UI container"),
        new("TextLabel", "TextLabel", SmartInsertUiCategory, "Read-only text label"),
        new("TextButton", "TextButton", SmartInsertUiCategory, "Clickable text button"),
        new("ProgressBar", "ProgressBar", SmartInsertUiCategory, "Horizontal progress bar")
    };

    private readonly List<SmartInsertOption> allSmartInsertOptions = new();

    [ObservableProperty]
    private SceneNode? smartInsertTargetNode;

    [ObservableProperty]
    private bool isSmartInsertOpen;

    [ObservableProperty]
    private string smartInsertFilter = string.Empty;

    [ObservableProperty]
    private string smartInsertTargetName = string.Empty;

    public ObservableCollection<SmartInsertOption> FilteredSmartInsertOptions { get; } = new();

    [RelayCommand]
    private void OpenSmartInsert(SceneNode? node)
    {
        SceneNode target = node ?? SelectedNode ?? RootNodes[0];
        SmartInsertTargetNode = target;
        SmartInsertTargetName = "Into \"" + target.Name + "\"";
        allSmartInsertOptions.Clear();
        foreach (SmartInsertOption option in BuildSmartInsertOptions(target))
        {
            allSmartInsertOptions.Add(option);
        }

        SmartInsertFilter = string.Empty;
        RefreshFilteredSmartInsertOptions();
        IsSmartInsertOpen = true;
    }

    [RelayCommand]
    private void CloseSmartInsert()
    {
        IsSmartInsertOpen = false;
        SmartInsertTargetNode = null;
        SmartInsertTargetName = string.Empty;
        SmartInsertFilter = string.Empty;
        allSmartInsertOptions.Clear();
        RefreshFilteredSmartInsertOptions();
    }

    [RelayCommand]
    private void InsertSmartOption(SmartInsertOption? option)
    {
        if (option is null)
        {
            return;
        }

        SceneNode? target = SmartInsertTargetNode;
        if (target is not null)
        {
            SelectedNode = target;
        }

        if (option.Kind == "ScreenGui")
        {
            AddScreenGui();
        }
        else if (IsGuiElementOption(option))
        {
            AddGuiElement(option.Kind);
        }
        else
        {
            AddNode(option.Kind);
        }

        CloseSmartInsert();
    }

    public bool InsertFirstFilteredOption()
    {
        SmartInsertOption? first = null;
        foreach (SmartInsertOption option in FilteredSmartInsertOptions)
        {
            first = option;
            break;
        }

        if (first is null)
        {
            return false;
        }

        InsertSmartOption(first);
        return true;
    }

    partial void OnSmartInsertFilterChanged(string value)
    {
        RefreshFilteredSmartInsertOptions();
    }

    private void RefreshFilteredSmartInsertOptions()
    {
        FilteredSmartInsertOptions.Clear();
        string filter = SmartInsertFilter.Trim();
        foreach (SmartInsertOption option in allSmartInsertOptions)
        {
            if (!MatchesSmartInsertFilter(option, filter))
            {
                continue;
            }

            FilteredSmartInsertOptions.Add(option);
        }
    }

    private static bool MatchesSmartInsertFilter(SmartInsertOption option, string filter)
    {
        if (filter.Length == 0)
        {
            return true;
        }

        bool matchesName = option.Name.Contains(filter, StringComparison.OrdinalIgnoreCase);
        bool matchesCategory = option.Category.Contains(filter, StringComparison.OrdinalIgnoreCase);
        return matchesName || matchesCategory;
    }

    private static List<SmartInsertOption> BuildSmartInsertOptions(SceneNode target)
    {
        List<SmartInsertOption> options = new();
        if (IsGuiSmartInsertTarget(target))
        {
            options.AddRange(GuiInsertOptions);
        }
        else
        {
            options.AddRange(ObjectInsertOptions);
        }

        options.Sort(CompareSmartInsertOptions);
        return options;
    }

    private static bool IsGuiSmartInsertTarget(SceneNode target)
    {
        bool isScreenGui = target.HasComponent<ScreenGuiComponent>();
        bool isGuiElement = target.HasComponent<GuiElementComponent>();
        return isScreenGui || isGuiElement;
    }

    private static bool IsGuiElementOption(SmartInsertOption option)
    {
        return option.Kind is "Frame" or "TextLabel" or "TextButton" or "ProgressBar";
    }

    private static int CompareSmartInsertOptions(SmartInsertOption left, SmartInsertOption right)
    {
        int leftPriority = SmartInsertCategoryPriority(left.Category);
        int rightPriority = SmartInsertCategoryPriority(right.Category);
        int categoryCompare = leftPriority.CompareTo(rightPriority);
        if (categoryCompare != 0)
        {
            return categoryCompare;
        }

        return string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static int SmartInsertCategoryPriority(string category)
    {
        return category switch
        {
            SmartInsertObjectCategory => 0,
            SmartInsertLightCategory => 1,
            SmartInsertContainerCategory => 2,
            SmartInsertUiCategory => 3,
            _ => 4
        };
    }
}
