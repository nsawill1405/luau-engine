using LuauEngine.Networking;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

// synced script instance state: scripts declare fields in start() with net.sync / net.sync_entity,
// the host reads them after each script step and replicates diffs, and a migration hands the
// stored values back to the instances that restart on the new host before on_migrated runs
public sealed partial class ScriptGameSystem
{
    private const int MaxSyncedFieldsPerInstance = 64;

    private void RegisterNetSyncApi()
    {
        runtime.Register("net", "sync", call => DeclareSyncedFields(call, entityFields: false));
        runtime.Register("net", "sync_entity", call => DeclareSyncedFields(call, entityFields: true));
    }

    private int DeclareSyncedFields(LuauCall call, bool entityFields)
    {
        string apiName = entityFields ? "net.sync_entity" : "net.sync";
        if (currentInstance is null || currentLifecycleMethod != "start")
        {
            return call.Error(apiName + ": fields can only be declared inside start().");
        }

        if (call.ArgCount < 1 || call.GetType(1) != LuauType.Table)
        {
            return call.Error(apiName + ": the first argument must be the instance (self).");
        }

        ScriptInstance instance = currentInstance;
        HashSet<string> target = entityFields ? instance.SyncedEntityFields : instance.SyncedValueFields;
        HashSet<string> other = entityFields ? instance.SyncedValueFields : instance.SyncedEntityFields;
        for (int index = 2; index <= call.ArgCount; index++)
        {
            string name = call.GetString(index);
            if (string.IsNullOrWhiteSpace(name))
            {
                return call.Error(apiName + ": field names must be non-empty strings.");
            }

            if (other.Contains(name))
            {
                return call.Error(apiName + ": field '" + name + "' is already declared with the other sync kind.");
            }

            if (!target.Contains(name) &&
                instance.SyncedValueFields.Count + instance.SyncedEntityFields.Count >= MaxSyncedFieldsPerInstance)
            {
                return call.Error(
                    apiName + ": at most " + MaxSyncedFieldsPerInstance + " fields can be synced per instance.");
            }

            target.Add(name);
        }

        return 0;
    }

    // the stable key an instance replicates under: the entity's network id when it is replicated,
    // else its scene object id; entities with neither never sync (documented limitation)
    private static ScriptEntityKey? EntityKeyOf(GameContext context, Entity entity)
    {
        if (context.World.TryGetComponent(entity, out NetworkIdentityComponent? identity))
        {
            return ScriptEntityKey.ForNetworkId(identity.NetworkId.Value);
        }

        if (context.World.TryGetComponent(entity, out SceneObjectReferenceComponent? reference))
        {
            return ScriptEntityKey.ForSceneObject(reference.SceneObjectId.Value);
        }

        return null;
    }

    // reads every declared field of every live instance; runs on the host after each script step
    public IReadOnlyList<ScriptInstanceStateUpdate> ExtractSyncedInstanceStates()
    {
        GameContext current = RequireContext();
        List<ScriptInstanceStateUpdate> updates = new();
        foreach (ScriptInstance instance in LiveInstancesInOrder())
        {
            if (instance.RunOn != ScriptRunOn.Authority)
            {
                continue;
            }

            if (instance.SyncedValueFields.Count == 0 && instance.SyncedEntityFields.Count == 0)
            {
                continue;
            }

            ScriptEntityKey? entityKey = EntityKeyOf(current, instance.Entity);
            if (entityKey is null)
            {
                continue;
            }

            Dictionary<string, ScriptStateValue> fields = new(StringComparer.Ordinal);
            foreach (string name in instance.SyncedValueFields.Order(StringComparer.Ordinal))
            {
                if (TryReadSyncedValue(instance, name, out ScriptStateValue value))
                {
                    fields[name] = value;
                }
            }

            foreach (string name in instance.SyncedEntityFields.Order(StringComparer.Ordinal))
            {
                if (TryReadSyncedEntity(current, instance, name, out ScriptStateValue value))
                {
                    fields[name] = value;
                }
            }

            var key = new ScriptInstanceStateKey(entityKey, instance.ScriptAssetId);
            updates.Add(new ScriptInstanceStateUpdate(key, fields));
        }

        return updates;
    }

    private bool TryReadSyncedValue(ScriptInstance instance, string name, out ScriptStateValue value)
    {
        value = ScriptStateValue.Nil;
        LuauInstanceField field = runtime.GetInstanceField(instance.Handle, name);
        switch (field.Type)
        {
            case LuauType.Nil:
                value = ScriptStateValue.Nil;
                return true;
            case LuauType.Number:
                if (!double.IsFinite(field.Number))
                {
                    LogSyncedFieldError(instance, name, "must be finite");
                    return false;
                }

                value = ScriptStateValue.ForNumber(field.Number);
                return true;
            case LuauType.String:
                int byteCount = System.Text.Encoding.UTF8.GetByteCount(field.Text ?? string.Empty);
                if (byteCount > ScriptStateMessages.MaxStringBytes)
                {
                    LogSyncedFieldError(instance, name, "strings are capped at 1 KB");
                    return false;
                }

                value = ScriptStateValue.ForString(field.Text ?? string.Empty);
                return true;
            case LuauType.Boolean:
                value = ScriptStateValue.ForBoolean(field.Boolean);
                return true;
            case LuauType.Vector:
                value = ScriptStateValue.ForVector(field.Vector);
                return true;
            default:
                LogSyncedFieldError(instance, name, "has type " + field.Type.ToString().ToLowerInvariant() +
                    " but only number, string, boolean, vector and nil can sync");
                return false;
        }
    }

    private bool TryReadSyncedEntity(
        GameContext current, ScriptInstance instance, string name, out ScriptStateValue value)
    {
        value = ScriptStateValue.Nil;
        LuauInstanceField field = runtime.GetInstanceField(instance.Handle, name);
        if (field.Type == LuauType.Nil)
        {
            return true;
        }

        if (field.Type != LuauType.Number)
        {
            LogSyncedFieldError(instance, name, "must hold an entity handle or nil");
            return false;
        }

        var target = new Entity((int)field.Number);
        if (!current.World.Entities.Contains(target))
        {
            return true;
        }

        ScriptEntityKey? targetKey = EntityKeyOf(current, target);
        if (targetKey is null)
        {
            return true;
        }

        value = ScriptStateValue.ForEntityReference(targetKey);
        return true;
    }

    private void LogSyncedFieldError(ScriptInstance instance, string name, string reason)
    {
        Log(ScriptLogLevel.Error, "net.sync field '" + name + "' " + reason + ".", instance);
    }

    // migration: stored values land on the instance BEFORE start() runs, so a script can guard
    // its reset logic with "if self.initialized == nil then ... end" and skip re-initialization.
    // every stored entry is written, since no fields are declared until start() runs
    private void PreloadSyncedState(ScriptInstance instance)
    {
        if (networkHooks is null || networkHooks.Mode != NetworkPlayMode.Host ||
            instance.DestroyCalled || instance.Disabled)
        {
            return;
        }

        GameContext? current = context;
        if (current is null)
        {
            return;
        }

        ScriptEntityKey? entityKey = EntityKeyOf(current, instance.Entity);
        if (entityKey is null)
        {
            return;
        }

        IReadOnlyDictionary<string, ScriptStateValue>? stored =
            networkHooks.ScriptStates.Lookup(new ScriptInstanceStateKey(entityKey, instance.ScriptAssetId));
        if (stored is null)
        {
            return;
        }

        foreach (KeyValuePair<string, ScriptStateValue> entry in stored)
        {
            if (entry.Value.Kind == ScriptStateValueKind.EntityReference)
            {
                if (entry.Value.Target is not null)
                {
                    Entity? target = ResolveEntityKey(current, entry.Value.Target);
                    if (target is not null)
                    {
                        runtime.SetNumber(instance.Handle, entry.Key, target.Value.Id);
                    }
                }

                continue;
            }

            WriteSyncedValue(instance, entry.Key, entry.Value);
        }
    }

    // migration: a fresh instance on the new host gets its declared fields back from the stored
    // copy and then hears on_migrated once; entities resolve to their local handles here
    private void RestoreSyncedState(ScriptInstance instance)
    {
        // restoration is a migration mechanism: only a host applies stored values, clients never
        // touch their running instances with them
        if (networkHooks is null || networkHooks.Mode != NetworkPlayMode.Host ||
            instance.DestroyCalled || instance.Disabled)
        {
            return;
        }

        GameContext? current = context;
        if (current is null)
        {
            return;
        }

        ScriptEntityKey? entityKey = EntityKeyOf(current, instance.Entity);
        if (entityKey is null)
        {
            return;
        }

        IReadOnlyDictionary<string, ScriptStateValue>? stored =
            networkHooks.ScriptStates.Lookup(new ScriptInstanceStateKey(entityKey, instance.ScriptAssetId));
        if (stored is null)
        {
            return;
        }

        foreach (string name in instance.SyncedValueFields)
        {
            if (!stored.TryGetValue(name, out ScriptStateValue? value))
            {
                continue;
            }

            WriteSyncedValue(instance, name, value);
        }

        foreach (string name in instance.SyncedEntityFields)
        {
            if (!stored.TryGetValue(name, out ScriptStateValue? value))
            {
                continue;
            }

            if (value.Kind == ScriptStateValueKind.EntityReference && value.Target is not null)
            {
                Entity? target = ResolveEntityKey(current, value.Target);
                if (target is not null)
                {
                    runtime.SetNumber(instance.Handle, name, target.Value.Id);
                }
            }
        }

        CallLifecycle(instance, "on_migrated", null);
    }

    private void WriteSyncedValue(ScriptInstance instance, string name, ScriptStateValue value)
    {
        switch (value.Kind)
        {
            case ScriptStateValueKind.Number:
                runtime.SetNumber(instance.Handle, name, value.Number);
                break;
            case ScriptStateValueKind.String:
                runtime.SetString(instance.Handle, name, value.Text ?? string.Empty);
                break;
            case ScriptStateValueKind.Boolean:
                runtime.SetBoolean(instance.Handle, name, value.Flag);
                break;
            case ScriptStateValueKind.Vector:
                runtime.SetVector(instance.Handle, name, value.Vector);
                break;
        }
    }

    private static Entity? ResolveEntityKey(GameContext context, ScriptEntityKey key)
    {
        if (key.Kind == ScriptEntityKeyKind.NetworkId)
        {
            foreach ((Entity candidate, NetworkIdentityComponent identity) in
                context.World.Query<NetworkIdentityComponent>())
            {
                if (identity.NetworkId.Value == key.NetworkId)
                {
                    return candidate;
                }
            }

            return null;
        }

        foreach ((Entity candidate, SceneObjectReferenceComponent reference) in
            context.World.Query<SceneObjectReferenceComponent>())
        {
            if (reference.SceneObjectId.Value == key.SceneObjectId)
            {
                return candidate;
            }
        }

        return null;
    }
}
