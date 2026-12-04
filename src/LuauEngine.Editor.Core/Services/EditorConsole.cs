using System.Collections.ObjectModel;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.Services;

public sealed class EditorConsole
{
    private const int MaximumEntries = 500;

    public EditorConsole()
    {
        Entries = new ObservableCollection<EditorConsoleEntry>();
    }

    public ObservableCollection<EditorConsoleEntry> Entries { get; }

    public void Info(string message)
    {
        Add(EditorConsoleSeverity.Info, message);
    }

    public void Warning(string message)
    {
        Add(EditorConsoleSeverity.Warning, message);
    }

    public void Error(string message)
    {
        Add(EditorConsoleSeverity.Error, message);
    }

    public void Clear()
    {
        Entries.Clear();
    }

    private void Add(EditorConsoleSeverity severity, string message)
    {
        Entries.Add(new EditorConsoleEntry(severity, message));

        while (Entries.Count > MaximumEntries)
        {
            Entries.RemoveAt(0);
        }
    }
}
