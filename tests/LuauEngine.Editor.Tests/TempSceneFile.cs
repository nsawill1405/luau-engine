namespace LuauEngine.Editor.Tests;

internal sealed class TempSceneFile : IDisposable
{
    public TempSceneFile()
    {
        string fileName = "luau-engine-test-" + Guid.NewGuid().ToString("N") + ".scene";
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), fileName);
    }

    public string Path { get; }

    public void Dispose()
    {
        if (File.Exists(Path))
        {
            File.Delete(Path);
        }
    }
}
