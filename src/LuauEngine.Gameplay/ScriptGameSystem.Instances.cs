using LuauEngine.Assets;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private static void ApplyScriptFields(
        LuauRuntime runtime,
        ScriptInstance instance,
        ScriptComponent script,
        string sourceText)
    {
        foreach (ScriptPropertyDefinition definition in ScriptPropertyParser.Parse(sourceText))
        {
            ApplyScriptFieldValue(runtime, instance.Handle, definition.Name, definition.DefaultValue);
        }

        foreach (KeyValuePair<string, ScriptFieldValue> entry in script.Properties)
        {
            ApplyScriptFieldValue(runtime, instance.Handle, entry.Key, entry.Value);
        }
    }

    private static void ApplyScriptFieldValue(
        LuauRuntime runtime,
        LuauInstance handle,
        string key,
        ScriptFieldValue value)
    {
        switch (value.Kind)
        {
            case ScriptFieldKind.Number:
                runtime.SetNumber(handle, key, value.NumberValue);
                break;
            case ScriptFieldKind.Boolean:
                runtime.SetBoolean(handle, key, value.BooleanValue);
                break;
            case ScriptFieldKind.String:
                runtime.SetString(handle, key, value.StringValue);
                break;
            case ScriptFieldKind.Vector3:
                runtime.SetVector(handle, key, ScriptVector.ToNumerics(value.VectorValue));
                break;
        }
    }

    private void StartNewInstances()
    {
        GameContext current = RequireContext();
        var candidates = new List<(Entity Entity, ScriptComponent Script)>();
        foreach ((Entity entity, ScriptComponent script) in current.World.Query<ScriptComponent>())
        {
            if (runOnFilter is not null && script.RunOn != runOnFilter.Value &&
                ExtraEligibility?.Invoke(entity) != true)
            {
                continue;
            }

            if (!instances.ContainsKey(entity) && !skippedEntities.Contains(entity))
            {
                candidates.Add((entity, script));
            }
        }

        candidates.Sort((first, second) => first.Entity.Id.CompareTo(second.Entity.Id));
        foreach ((Entity entity, ScriptComponent script) in candidates)
        {
            StartInstance(entity, script);
        }
    }

    private void StartInstance(Entity entity, ScriptComponent script)
    {
        GameContext current = RequireContext();
        string? entityName = null;
        if (current.World.TryGetComponent(entity, out NameComponent? name))
        {
            entityName = name.Value;
        }

        ScriptSource? source = TryResolveScript(script.ScriptAssetId, entityName, out string? assetPath);
        if (source is null || assetPath is null)
        {
            skippedEntities.Add(entity);
            return;
        }

        LuauModule module;
        try
        {
            if (!moduleCache.TryGetValue(script.ScriptAssetId, out LuauModule? cached))
            {
                cached = runtime.LoadModule(assetPath, source.Text);
                moduleCache[script.ScriptAssetId] = cached;
            }

            module = cached;
        }
        catch (LuauScriptException exception)
        {
            Log(ScriptLogLevel.Error, exception.Message, assetPath, entityName);
            skippedEntities.Add(entity);
            return;
        }

        LuauInstance handle = runtime.CreateInstance(module);
        var instance = new ScriptInstance(entity, handle, assetPath, entityName, script.RunOn, script.ScriptAssetId);
        runtime.SetNumber(handle, "entity", entity.Id);
        if (entityName is not null)
        {
            runtime.SetString(handle, "name", entityName);
        }

        instances[entity] = instance;
        ApplyScriptFields(runtime, instance, script, source.Text);
        PreloadSyncedState(instance);
        CallLifecycle(instance, "start", null);
        RestoreSyncedState(instance);
    }

    // resolution problems are logged once per entity; the entity is then skipped for good
    private ScriptSource? TryResolveScript(string assetIdText, string? entityName, out string? assetPath)
    {
        assetPath = null;
        if (assets is null)
        {
            Log(
                ScriptLogLevel.Error,
                "Script '" + assetIdText + "' cannot load because no asset project was found.",
                assetPath: null,
                entityName);
            return null;
        }

        AssetId assetId;
        try
        {
            assetId = AssetId.Parse(assetIdText);
        }
        catch (FormatException exception)
        {
            Log(ScriptLogLevel.Error, exception.Message, assetPath: null, entityName);
            return null;
        }

        try
        {
            if (!assets.TryGetRecord(assetId, out AssetRecord record))
            {
                Log(
                    ScriptLogLevel.Error,
                    "Script asset '" + assetIdText + "' is not in the asset database.",
                    assetPath: null,
                    entityName);
                return null;
            }

            assetPath = record.RelativePath;
            return assets.Load<ScriptSource>(assetId);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or KeyNotFoundException)
        {
            Log(ScriptLogLevel.Error, exception.Message, assetPath: null, entityName);
            return null;
        }
    }

    private void ReleaseDisappearedInstances()
    {
        GameContext current = RequireContext();
        var gone = new List<Entity>();
        foreach (Entity entity in instances.Keys)
        {
            if (!current.World.Entities.Contains(entity))
            {
                gone.Add(entity);
            }
        }

        gone.Sort((first, second) => first.Id.CompareTo(second.Id));
        foreach (Entity entity in gone)
        {
            ScriptInstance instance = instances[entity];
            if (!instance.DestroyCalled)
            {
                CallLifecycle(instance, "destroy", null);
            }

            instance.Handle.Dispose();
            instances.Remove(entity);
        }
    }

    // scene.destroy is deferred to the end of Update so a script never pulls the world out
    // from under the loop that is currently running
    private void ProcessPendingDestroys()
    {
        if (pendingDestroys.Count == 0)
        {
            return;
        }

        GameContext current = RequireContext();
        List<Entity> roots = new(pendingDestroys);
        pendingDestroys.Clear();
        foreach (Entity root in roots)
        {
            if (!current.World.Entities.Contains(root))
            {
                continue;
            }

            List<Entity> victims = CollectWithDescendants(current.World, root);
            foreach (Entity victim in victims)
            {
                if (instances.TryGetValue(victim, out ScriptInstance? instance))
                {
                    if (!instance.DestroyCalled)
                    {
                        CallLifecycle(instance, "destroy", null);
                    }

                    instance.Handle.Dispose();
                    instances.Remove(victim);
                }

                current.World.DestroyEntity(victim);
            }
        }
    }

    private static List<Entity> CollectWithDescendants(EcsWorld world, Entity root)
    {
        var victims = new List<Entity>();
        var queue = new Queue<Entity>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            Entity current = queue.Dequeue();
            if (!world.Entities.Contains(current) || victims.Contains(current))
            {
                continue;
            }

            victims.Add(current);
            foreach ((Entity child, HierarchyComponent hierarchy) in world.Query<HierarchyComponent>())
            {
                if (hierarchy.Parent == current)
                {
                    queue.Enqueue(child);
                }
            }
        }

        victims.Sort((first, second) => first.Id.CompareTo(second.Id));
        return victims;
    }

    private List<ScriptInstance> LiveInstancesInOrder()
    {
        List<Entity> entities = new(instances.Keys);
        entities.Sort((first, second) => first.Id.CompareTo(second.Id));
        var live = new List<ScriptInstance>();
        foreach (Entity entity in entities)
        {
            ScriptInstance instance = instances[entity];
            if (!instance.Disabled && !instance.DestroyCalled &&
                InstanceSkip?.Invoke(instance.Entity, instance.RunOn) != true)
            {
                live.Add(instance);
            }
        }

        return live;
    }

    private void CallLifecycle(ScriptInstance instance, string method, double? argument)
    {
        if (instance.Disabled)
        {
            return;
        }

        if (method == "destroy")
        {
            if (instance.DestroyCalled)
            {
                return;
            }

            instance.DestroyCalled = true;
        }

        currentInstance = instance;
        currentLifecycleMethod = method;
        uiColor = LuauEngine.Rendering.Vector4Color.White;
        try
        {
            runtime.CallMethod(instance.Handle, method, argument);
        }
        catch (LuauScriptException exception)
        {
            instance.Disabled = true;
            Log(ScriptLogLevel.Error, exception.Message, instance);
        }
        finally
        {
            currentInstance = null;
            currentLifecycleMethod = null;
        }
    }

    private void DispatchAnimationEvents()
    {
        GameContext current = RequireContext();
        foreach (ScriptInstance instance in LiveInstancesInOrder())
        {
            if (!current.World.TryGetComponent(instance.Entity, out SpriteAnimatorComponent? animator) ||
                string.IsNullOrEmpty(animator.FinishedClip))
            {
                continue;
            }

            animator.FinishedClip = string.Empty;
            CallLifecycle(instance, "on_animation_finished", null);
        }
    }

    // physics events fire inside the physics step; they are queued and dispatched at the start
    // of the next FixedUpdate, before fixed_update, in the order they arrived
    private void DispatchPhysicsEvents()
    {
        if (physicsEvents.Count == 0)
        {
            return;
        }

        List<QueuedPhysicsEvent> pending = new(physicsEvents);
        physicsEvents.Clear();
        foreach (QueuedPhysicsEvent pendingEvent in pending)
        {
            DispatchPhysicsEvent(pendingEvent, pendingEvent.First, pendingEvent.Second);
            DispatchPhysicsEvent(pendingEvent, pendingEvent.Second, pendingEvent.First);
        }
    }

    private void DispatchPhysicsEvent(QueuedPhysicsEvent pendingEvent, Entity owner, Entity other)
    {
        if (!instances.TryGetValue(owner, out ScriptInstance? instance) || instance.Disabled || instance.DestroyCalled)
        {
            return;
        }

        currentInstance = instance;
        try
        {
            runtime.CallMethod(instance.Handle, pendingEvent.Method, other.Id);
        }
        catch (LuauScriptException exception)
        {
            instance.Disabled = true;
            Log(ScriptLogLevel.Error, exception.Message, instance);
        }
        finally
        {
            currentInstance = null;
        }
    }

    private void OnContactBegan(Entity first, Entity second)
    {
        physicsEvents.Add(new QueuedPhysicsEvent("on_contact_began", first, second));
    }

    private void OnContactEnded(Entity first, Entity second)
    {
        physicsEvents.Add(new QueuedPhysicsEvent("on_contact_ended", first, second));
    }

    private void OnTriggerEntered(Entity first, Entity second)
    {
        physicsEvents.Add(new QueuedPhysicsEvent("on_trigger_entered", first, second));
    }

    private void OnTriggerExited(Entity first, Entity second)
    {
        physicsEvents.Add(new QueuedPhysicsEvent("on_trigger_exited", first, second));
    }

    private sealed class ScriptInstance
    {
        public ScriptInstance(
            Entity entity,
            LuauInstance handle,
            string? assetPath,
            string? entityName,
            ScriptRunOn runOn = ScriptRunOn.Authority,
            string scriptAssetId = "")
        {
            Entity = entity;
            Handle = handle;
            AssetPath = assetPath;
            EntityName = entityName;
            RunOn = runOn;
            ScriptAssetId = scriptAssetId;
        }

        public string ScriptAssetId { get; }

        public Entity Entity { get; }

        public ScriptRunOn RunOn { get; }

        // declared through net.sync / net.sync_entity during start; extraction reads them each step
        public HashSet<string> SyncedValueFields { get; } = new(StringComparer.Ordinal);

        public HashSet<string> SyncedEntityFields { get; } = new(StringComparer.Ordinal);

        public LuauInstance Handle { get; set; }

        public string? AssetPath { get; }

        public string? EntityName { get; }

        public bool Disabled { get; set; }

        public bool DestroyCalled { get; set; }
    }
}
