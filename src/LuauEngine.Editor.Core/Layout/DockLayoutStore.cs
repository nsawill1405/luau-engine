using System.Text.Json;

namespace LuauEngine.Editor.Core.Layout;

// loads and saves the dock layout json, failing silently so layout io can never crash the editor
public sealed class DockLayoutStore
{
    private readonly string filePath;

    public DockLayoutStore(string? filePath = null)
    {
        this.filePath = filePath ?? DefaultPath();
    }

    public static string DefaultPath()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(profile, ".config", "luau-engine", "dock-layout.json");
    }

    public DockLayoutState? Load()
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return null;
            }

            string json = File.ReadAllText(filePath);
            if (DockLayoutState.TryDeserialize(json, out DockLayoutState state))
            {
                return state;
            }

            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(DockLayoutState state)
    {
        try
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, state.Serialize());
        }
        catch (IOException)
        {
            // layout persistence must never crash the editor
        }
        catch (UnauthorizedAccessException)
        {
            // layout persistence must never crash the editor
        }
    }
}
