namespace LuauEngine.Editor.Core.Services;

// watches the project assets directory and raises a debounced change event with the
// asset-relative paths that changed; .meta files and temp files are ignored
public sealed class AssetHotReloader : IDisposable
{
    private readonly FileSystemWatcher watcher;
    private readonly string assetsRoot;
    private readonly object gate = new();
    private readonly List<string> pending = new();
    private Timer? debounceTimer;

    public AssetHotReloader(string assetsRoot)
    {
        this.assetsRoot = assetsRoot;
        watcher = new FileSystemWatcher(assetsRoot)
        {
            IncludeSubdirectories = true,
            EnableRaisingEvents = true,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName
        };
        watcher.Changed += OnFileEvent;
        watcher.Created += OnFileEvent;
        watcher.Deleted += OnFileEvent;
        watcher.Renamed += OnRenamed;
    }

    public event Action<IReadOnlyList<string>>? AssetsChanged;

    public void Dispose()
    {
        watcher.EnableRaisingEvents = false;
        watcher.Dispose();
        lock (gate)
        {
            debounceTimer?.Dispose();
            debounceTimer = null;
            pending.Clear();
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs args)
    {
        Queue(args.FullPath);
    }

    private void OnRenamed(object sender, RenamedEventArgs args)
    {
        Queue(args.FullPath);
    }

    private void Queue(string fullPath)
    {
        string fileName = Path.GetFileName(fullPath);
        if (fileName.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) ||
            fileName.StartsWith('.') ||
            fileName.StartsWith('~') ||
            fileName.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string relative = Path.GetRelativePath(assetsRoot, fullPath);
        lock (gate)
        {
            if (!pending.Contains(relative))
            {
                pending.Add(relative);
            }

            debounceTimer?.Dispose();
            debounceTimer = new Timer(Flush, null, TimeSpan.FromMilliseconds(150), Timeout.InfiniteTimeSpan);
        }
    }

    private void Flush(object? state)
    {
        List<string> batch;
        lock (gate)
        {
            if (pending.Count == 0)
            {
                return;
            }

            batch = new List<string>(pending);
            pending.Clear();
        }

        AssetsChanged?.Invoke(batch);
    }
}
