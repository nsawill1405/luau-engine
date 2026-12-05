using Avalonia.Headless;

namespace LuauEngine.Editor.Headless;

public sealed class EditorSnapshotRenderer : IDisposable
{
    public const int MinimumSize = 64;
    public const int MaximumSize = 8192;

    private static readonly object ActiveRendererLock = new();
    private static bool isRendererActive;

    private readonly HeadlessUnitTestSession session;
    private bool isDisposed;

    public EditorSnapshotRenderer()
    {
        lock (ActiveRendererLock)
        {
            // avalonia keeps its services in process-wide statics, so two sessions would fight over them
            if (isRendererActive)
            {
                throw new InvalidOperationException("Only one EditorSnapshotRenderer can be active per process.");
            }

            session = HeadlessUnitTestSession.StartNew(typeof(HeadlessEditorAppBuilder));
            isRendererActive = true;
        }
    }

    public Task<EditorSnapshot> RenderAsync(string? scenePath, int width, int height, string outputPngPath)
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPngPath);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, MinimumSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaximumSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, MinimumSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaximumSize);

        string fullOutputPath = Path.GetFullPath(outputPngPath);
        string? fullScenePath = null;
        if (scenePath is not null)
        {
            fullScenePath = Path.GetFullPath(scenePath);
        }

        return session.Dispatch(
            () => EditorWindowCapture.CaptureAsync(fullScenePath, width, height, fullOutputPath),
            CancellationToken.None);
    }

    public void Dispose()
    {
        if (isDisposed)
        {
            return;
        }

        isDisposed = true;
        session.Dispose();
        lock (ActiveRendererLock)
        {
            isRendererActive = false;
        }
    }
}
