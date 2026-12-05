namespace LuauEngine.Editor.Tests;

internal sealed class TempAssetProject : IDisposable
{
    public TempAssetProject()
    {
        RootPath = Path.Combine(Path.GetTempPath(), "luau-engine-assets-test-" + Guid.NewGuid().ToString("N"));
        AssetsPath = Path.Combine(RootPath, "assets");
        Directory.CreateDirectory(AssetsPath);
    }

    public string RootPath { get; }

    public string AssetsPath { get; }

    public string WriteAsset(string relativePath, string contents)
    {
        string fullPath = Path.Combine(AssetsPath, relativePath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, contents);
        return fullPath;
    }

    public string WriteAssetBytes(string relativePath, byte[] contents)
    {
        string fullPath = Path.Combine(AssetsPath, relativePath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(fullPath, contents);
        return fullPath;
    }

    public void Dispose()
    {
        if (Directory.Exists(RootPath))
        {
            Directory.Delete(RootPath, recursive: true);
        }
    }
}
