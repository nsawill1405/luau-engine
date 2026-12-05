using LuauEngine.Mcp.Workspace;

namespace LuauEngine.Editor.Tests;

internal sealed class TempWorkspace : IDisposable
{
    public TempWorkspace()
    {
        string directoryName = "luau-engine-mcp-test-" + Guid.NewGuid().ToString("N");
        DirectoryPath = Path.Combine(Path.GetTempPath(), directoryName);
        Directory.CreateDirectory(DirectoryPath);
        Root = new WorkspaceRoot(DirectoryPath);
    }

    public string DirectoryPath { get; }

    public WorkspaceRoot Root { get; }

    public void WriteFile(string relativePath, string contents)
    {
        string fullPath = Path.Combine(DirectoryPath, relativePath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, contents);
    }

    public void Dispose()
    {
        Directory.Delete(DirectoryPath, recursive: true);
    }
}
