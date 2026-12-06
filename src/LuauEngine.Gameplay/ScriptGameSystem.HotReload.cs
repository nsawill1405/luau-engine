using LuauEngine.Assets;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    // recompiles one script asset and swaps every live instance over to the new module.
    // a syntax error keeps the running instances untouched so play mode survives a bad save
    public void ReloadScript(AssetId scriptAssetId)
    {
        if (assets is null || context is null || stopped)
        {
            return;
        }

        string key = scriptAssetId.ToString();
        string? assetPath = null;
        if (assets.TryGetRecord(scriptAssetId, out AssetRecord record))
        {
            assetPath = record.RelativePath;
        }

        ScriptSource source;
        try
        {
            source = assets.Load<ScriptSource>(scriptAssetId);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or KeyNotFoundException)
        {
            Log(ScriptLogLevel.Error, exception.Message, assetPath, entityName: null);
            return;
        }

        LuauModule newModule;
        try
        {
            newModule = runtime.LoadModule(assetPath ?? key, source.Text);
        }
        catch (LuauScriptException exception)
        {
            Log(ScriptLogLevel.Error, exception.Message, assetPath, entityName: null);
            return;
        }

        if (moduleCache.TryGetValue(key, out LuauModule? oldModule))
        {
            moduleCache[key] = newModule;
        }
        else
        {
            moduleCache[key] = newModule;
        }

        GameContext current = RequireContext();
        var affected = new List<ScriptInstance>();
        foreach (ScriptInstance instance in instances.Values)
        {
            if (instance.ScriptAssetId == key)
            {
                affected.Add(instance);
            }
        }

        foreach (ScriptInstance instance in affected)
        {
            LuauInstance newHandle = runtime.CreateInstance(newModule);
            LuauInstance oldHandle = instance.Handle;
            instance.Handle = newHandle;
            runtime.SetNumber(newHandle, "entity", instance.Entity.Id);
            if (instance.EntityName is not null)
            {
                runtime.SetString(newHandle, "name", instance.EntityName);
            }

            if (current.World.TryGetComponent(instance.Entity, out ScriptComponent? component) && component is not null)
            {
                ApplyScriptFields(runtime, instance, component, source.Text);
            }

            oldHandle.Dispose();
        }

        if (oldModule is not null)
        {
            oldModule.Dispose();
        }

        Log(ScriptLogLevel.Info, "Hot-reloaded script '" + (assetPath ?? key) + "'", assetPath, entityName: null);
    }
}
