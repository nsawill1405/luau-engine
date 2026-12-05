using LuauEngine.Editor.Core.Services;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneHistoryTests
{
    private static readonly Guid FirstSelection = Guid.NewGuid();
    private static readonly Guid SecondSelection = Guid.NewGuid();

    [Fact]
    public void UndoReturnsEntriesNewestFirstAndRedoReplaysThem()
    {
        SceneHistory history = new();
        history.Record("First", "state-a", FirstSelection);
        history.Record("Second", "state-b", SecondSelection);

        Assert.True(history.TryUndo("state-c", null, out SceneHistoryEntry? second));
        Assert.True(history.TryUndo("state-b", SecondSelection, out SceneHistoryEntry? first));
        Assert.False(history.TryUndo("state-a", FirstSelection, out _));
        Assert.True(history.TryRedo("state-a", FirstSelection, out SceneHistoryEntry? redoFirst));
        Assert.True(history.TryRedo("state-b", SecondSelection, out SceneHistoryEntry? redoSecond));
        Assert.False(history.TryRedo("state-c", null, out _));

        Assert.Equal("state-b", second.SceneJson);
        Assert.Equal(SecondSelection, second.SelectedObjectId);
        Assert.Equal("state-a", first.SceneJson);
        Assert.Equal(FirstSelection, first.SelectedObjectId);
        Assert.Equal("state-b", redoFirst.SceneJson);
        Assert.Equal("state-c", redoSecond.SceneJson);
        Assert.Null(redoSecond.SelectedObjectId);
    }

    [Fact]
    public void RecordingClearsRedo()
    {
        SceneHistory history = new();
        history.Record("First", "state-a", null);
        history.TryUndo("state-b", null, out _);
        Assert.True(history.CanRedo);

        history.Record("Other", "state-a", null);

        Assert.False(history.CanRedo);
        Assert.Equal(0, history.RedoCount);
    }

    [Fact]
    public void SameCoalesceKeyCollapsesIntoOneStep()
    {
        SceneHistory history = new();
        history.Record("Edit Transform", "state-a", null, "transform:x");
        history.Record("Edit Transform", "state-b", null, "transform:x");

        Assert.Equal(1, history.UndoCount);
        Assert.True(history.TryUndo("state-c", null, out SceneHistoryEntry? restore));
        Assert.Equal("state-a", restore.SceneJson);
    }

    [Fact]
    public void DifferentCoalesceKeyRecordsNewStep()
    {
        SceneHistory history = new();
        history.Record("Edit Transform", "state-a", null, "transform:x");
        history.Record("Edit Transform", "state-b", null, "transform:y");
        history.Record("Delete", "state-c", null);
        history.Record("Delete", "state-d", null);

        Assert.Equal(4, history.UndoCount);
    }

    [Fact]
    public void CoalescingStopsAfterUndo()
    {
        SceneHistory history = new();
        history.Record("Rename", "state-a", null, "rename:1");
        history.Record("Rename", "state-b", null, "rename:2");
        history.TryUndo("state-c", null, out _);

        history.Record("Rename", "state-b2", null, "rename:1");

        Assert.Equal(2, history.UndoCount);
    }

    [Fact]
    public void UndoStackDropsOldestPastCap()
    {
        SceneHistory history = new();
        int recordCount = SceneHistory.MaximumUndoSteps + 5;
        for (int index = 0; index < recordCount; index += 1)
        {
            history.Record("Step " + index, "state-" + index, null);
        }

        Assert.Equal(SceneHistory.MaximumUndoSteps, history.UndoCount);
        SceneHistoryEntry? oldest = null;
        while (history.TryUndo("current", null, out SceneHistoryEntry? entry))
        {
            oldest = entry;
        }

        Assert.NotNull(oldest);
        Assert.Equal("state-5", oldest.SceneJson);
    }

    [Fact]
    public void ClearEmptiesBothStacksAndRaisesChanged()
    {
        SceneHistory history = new();
        history.Record("First", "state-a", null);
        history.Record("Second", "state-b", null);
        history.TryUndo("state-c", null, out _);
        int changeCount = 0;
        history.Changed += (_, _) => changeCount += 1;

        history.Clear();

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Null(history.UndoLabel);
        Assert.Null(history.RedoLabel);
        Assert.Equal(1, changeCount);
    }

    [Fact]
    public void LabelsFollowTopOfEachStack()
    {
        SceneHistory history = new();
        Assert.Null(history.UndoLabel);

        history.Record("Add Mesh", "state-a", null);
        history.Record("Rename Player", "state-b", null);
        Assert.Equal("Rename Player", history.UndoLabel);
        Assert.Null(history.RedoLabel);

        history.TryUndo("state-c", null, out _);
        Assert.Equal("Add Mesh", history.UndoLabel);
        Assert.Equal("Rename Player", history.RedoLabel);
    }
}
