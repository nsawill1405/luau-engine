namespace LuauEngine.Assets.Importers;

internal static class ScriptImporter
{
    internal static ScriptSource Import(string path)
    {
        return new ScriptSource(File.ReadAllText(path));
    }
}
