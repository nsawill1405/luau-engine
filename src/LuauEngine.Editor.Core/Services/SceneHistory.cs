using System.Diagnostics.CodeAnalysis;

namespace LuauEngine.Editor.Core.Services;

public sealed class SceneHistory
{
    public const int MaximumUndoSteps = 100;

    private readonly LinkedList<SceneHistoryEntry> undoEntries = new();
    private readonly Stack<SceneHistoryEntry> redoEntries = new();
    private bool canCoalesceWithTop;

    public event EventHandler? Changed;

    public bool CanUndo => undoEntries.Count > 0;

    public bool CanRedo => redoEntries.Count > 0;

    public int UndoCount => undoEntries.Count;

    public int RedoCount => redoEntries.Count;

    public string? UndoLabel => undoEntries.Last?.Value.Label;

    public string? RedoLabel
    {
        get
        {
            if (redoEntries.Count == 0)
            {
                return null;
            }

            return redoEntries.Peek().Label;
        }
    }

    public void Record(string label, string sceneJson, Guid? selectedObjectId, string? coalesceKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(sceneJson);

        if (ShouldCoalesce(coalesceKey))
        {
            return;
        }

        SceneHistoryEntry entry = new(label, sceneJson, selectedObjectId, coalesceKey);
        PushUndo(entry);
        redoEntries.Clear();
        canCoalesceWithTop = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TryUndo(string currentJson, Guid? currentSelection, [NotNullWhen(true)] out SceneHistoryEntry? restore)
    {
        ArgumentNullException.ThrowIfNull(currentJson);

        LinkedListNode<SceneHistoryEntry>? top = undoEntries.Last;
        if (top is null)
        {
            restore = null;
            return false;
        }

        restore = top.Value;
        undoEntries.RemoveLast();
        SceneHistoryEntry current = new(restore.Label, currentJson, currentSelection, restore.CoalesceKey);
        redoEntries.Push(current);
        canCoalesceWithTop = false;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TryRedo(string currentJson, Guid? currentSelection, [NotNullWhen(true)] out SceneHistoryEntry? restore)
    {
        ArgumentNullException.ThrowIfNull(currentJson);

        if (redoEntries.Count == 0)
        {
            restore = null;
            return false;
        }

        restore = redoEntries.Pop();
        SceneHistoryEntry current = new(restore.Label, currentJson, currentSelection, restore.CoalesceKey);
        PushUndo(current);
        canCoalesceWithTop = false;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Clear()
    {
        undoEntries.Clear();
        redoEntries.Clear();
        canCoalesceWithTop = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool ShouldCoalesce(string? coalesceKey)
    {
        if (coalesceKey is null || !canCoalesceWithTop)
        {
            return false;
        }

        SceneHistoryEntry? top = undoEntries.Last?.Value;
        if (top is null)
        {
            return false;
        }

        return top.CoalesceKey == coalesceKey;
    }

    private void PushUndo(SceneHistoryEntry entry)
    {
        undoEntries.AddLast(entry);
        if (undoEntries.Count > MaximumUndoSteps)
        {
            undoEntries.RemoveFirst();
        }
    }
}
