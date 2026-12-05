using ModelContextProtocol;

namespace LuauEngine.Mcp.Workspace;

public sealed class WorkspaceRoot
{
    public const string SceneExtension = ".scene";
    public const string PngExtension = ".png";

    public WorkspaceRoot(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException("Workspace root '" + fullPath + "' does not exist.");
        }

        FullPath = fullPath;
    }

    public string FullPath { get; }

    public string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new McpException("A path is required.");
        }

        string candidate = Path.GetFullPath(Path.Combine(FullPath, relativePath));
        string rootWithSeparator = FullPath + Path.DirectorySeparatorChar;
        bool isInsideRoot = candidate.StartsWith(rootWithSeparator, StringComparison.Ordinal);
        if (!isInsideRoot)
        {
            throw new McpException("Path '" + relativePath + "' is outside the workspace root.");
        }

        return candidate;
    }

    public string ResolveScene(string relativePath)
    {
        return ResolveWithExtension(relativePath, SceneExtension);
    }

    public string ResolvePng(string relativePath)
    {
        return ResolveWithExtension(relativePath, PngExtension);
    }

    public string ToRelative(string fullPath)
    {
        string relativePath = Path.GetRelativePath(FullPath, fullPath);
        return relativePath.Replace(Path.DirectorySeparatorChar, '/');
    }

    private string ResolveWithExtension(string relativePath, string extension)
    {
        string fullPath = Resolve(relativePath);
        bool hasExtension = fullPath.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
        if (!hasExtension)
        {
            throw new McpException("Path '" + relativePath + "' must end in " + extension + ".");
        }

        return fullPath;
    }
}
