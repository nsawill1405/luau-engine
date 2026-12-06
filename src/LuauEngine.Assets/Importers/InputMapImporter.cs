using LuauEngine.Runtime;

namespace LuauEngine.Assets.Importers;

internal static class InputMapImporter
{
    internal static InputMap Import(string path)
    {
        try
        {
            return InputMapSerializer.Deserialize(File.ReadAllText(path), path);
        }
        catch (InvalidOperationException exception)
        {
            throw new AssetImportException(exception.Message, exception);
        }
    }
}
