using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHierarchyFilter))]
    private string hierarchyFilter = string.Empty;

    public bool HasHierarchyFilter => !string.IsNullOrWhiteSpace(HierarchyFilter);

    [RelayCommand]
    private void ClearHierarchyFilter()
    {
        HierarchyFilter = string.Empty;
    }

    partial void OnHierarchyFilterChanged(string value)
    {
        ApplyHierarchyFilter();
    }

    private void ApplyHierarchyFilter()
    {
        if (RootNodes.Count == 0)
        {
            return;
        }

        string query = HierarchyFilter.Trim();
        SceneNode root = RootNodes[0];
        root.IsFilterVisible = true;
        foreach (SceneNode child in root.Children)
        {
            UpdateNodeFilterVisibility(child, query);
        }
    }

    private static bool UpdateNodeFilterVisibility(SceneNode node, string query)
    {
        bool anyChildVisible = false;
        foreach (SceneNode child in node.Children)
        {
            if (UpdateNodeFilterVisibility(child, query))
            {
                anyChildVisible = true;
            }
        }

        if (query.Length == 0)
        {
            node.IsFilterVisible = true;
            return true;
        }

        bool selfMatches = node.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || node.KindText.Contains(query, StringComparison.OrdinalIgnoreCase)
            || node.Components.Any(
                component => component.Name.Contains(query, StringComparison.OrdinalIgnoreCase));
        bool visible = selfMatches || anyChildVisible;
        node.IsFilterVisible = visible;
        return visible;
    }
}
