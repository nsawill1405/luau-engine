using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string UndoText = "Undo";
    private const string RedoText = "Redo";

    private readonly SceneHistory history;
    private string savedSceneJson;

    public string UndoMenuText => BuildMenuText(UndoText, history.UndoLabel);

    public string RedoMenuText => BuildMenuText(RedoText, history.RedoLabel);

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        string currentJson = SceneSerializer.Serialize(Document);
        if (!history.TryUndo(currentJson, SelectedObjectId, out SceneHistoryEntry? restore))
        {
            return;
        }

        RestoreEntry(restore);
        LogInfo("Undid " + restore.Label + ".");
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        string currentJson = SceneSerializer.Serialize(Document);
        if (!history.TryRedo(currentJson, SelectedObjectId, out SceneHistoryEntry? restore))
        {
            return;
        }

        RestoreEntry(restore);
        LogInfo("Redid " + restore.Label + ".");
    }

    private bool CanUndo()
    {
        return history.CanUndo && CanEditScene;
    }

    private bool CanRedo()
    {
        return history.CanRedo && CanEditScene;
    }

    private Guid? SelectedObjectId => SelectedNode?.SceneObject?.Id.Value;

    private void RecordHistory(string label, string? coalesceKey = null)
    {
        string currentJson = SceneSerializer.Serialize(Document);
        history.Record(label, currentJson, SelectedObjectId, coalesceKey);
    }

    private void RestoreEntry(SceneHistoryEntry entry)
    {
        Document = SceneSerializer.Deserialize(entry.SceneJson);
        RebuildSceneNodes();
        SelectedNode = FindNodeByObjectId(RootNodes[0], entry.SelectedObjectId);
        RefreshDirtyState();
    }

    private void ResetHistory(string savedJson)
    {
        history.Clear();
        MarkSaved(savedJson);
    }

    private void ResetHistory()
    {
        string currentJson = SceneSerializer.Serialize(Document);
        ResetHistory(currentJson);
    }

    private void MarkSaved(string savedJson)
    {
        savedSceneJson = savedJson;
        RefreshDirtyState();
    }

    private void RefreshDirtyState()
    {
        string currentJson = SceneSerializer.Serialize(Document);
        IsDirty = currentJson != savedSceneJson;
        AdvanceSceneVersion();
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(UndoMenuText));
        OnPropertyChanged(nameof(RedoMenuText));
    }

    private static string BuildMenuText(string verb, string? label)
    {
        if (label is null)
        {
            return verb;
        }

        return verb + " " + label;
    }

    private static SceneNode FindNodeByObjectId(SceneNode root, Guid? objectId)
    {
        if (objectId is null)
        {
            return root;
        }

        SceneNode? match = FindDescendant(root, objectId.Value);
        if (match is null)
        {
            return root;
        }

        return match;
    }

    private static SceneNode? FindDescendant(SceneNode parent, Guid objectId)
    {
        foreach (SceneNode child in parent.Children)
        {
            if (child.SceneObject?.Id.Value == objectId)
            {
                return child;
            }

            SceneNode? match = FindDescendant(child, objectId);
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }
}
