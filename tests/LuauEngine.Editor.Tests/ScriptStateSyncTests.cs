using LuauEngine.Gameplay;
using LuauEngine.Networking;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using Xunit;

namespace LuauEngine.Editor.Tests;

// synced script instance state: declaration rules, extraction, wire round trips, restore with
// entity translation, and the on_migrated callback
public sealed class ScriptStateSyncTests
{
    [Fact]
    public void BridgeReadsInstanceFieldsOfEveryType()
    {
        using LuauRuntime runtime = new();
        runtime.Seal();
        LuauModule module = runtime.LoadModule("test.luau", "return {}");
        LuauInstance instance = runtime.CreateInstance(module);
        runtime.SetNumber(instance, "n", 42.5);
        runtime.SetString(instance, "s", "hello");
        runtime.SetBoolean(instance, "b", true);
        runtime.SetVector(instance, "v", new System.Numerics.Vector3(1.0f, 2.0f, 3.0f));

        Assert.Equal(42.5, runtime.GetInstanceField(instance, "n").Number);
        LuauInstanceField text = runtime.GetInstanceField(instance, "s");
        Assert.Equal(LuauType.String, text.Type);
        Assert.Equal("hello", text.Text);
        Assert.True(runtime.GetInstanceField(instance, "b").Boolean);
        LuauInstanceField vector = runtime.GetInstanceField(instance, "v");
        Assert.Equal(LuauType.Vector, vector.Type);
        Assert.Equal(2.0f, vector.Vector.Y);
        Assert.Equal(LuauType.Nil, runtime.GetInstanceField(instance, "missing").Type);

        runtime.SetString(instance, "t", "make table");
        LuauInstanceField before = runtime.GetInstanceField(instance, "t");
        Assert.Equal(LuauType.String, before.Type);
    }

    [Fact]
    public void SyncDeclarationsOutsideStartRaise()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("late.luau", """
            local Script = {}

            function Script:update(dt)
                if self.done then
                    return
                end

                self.done = true
                net.sync(self, "count")
            end

            return Script
            """);
        harness.AddEntity("e", script);
        harness.Loop.Start();
        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry =>
            entry.Level == ScriptLogLevel.Error && entry.Message.Contains("only be declared inside start"));
    }

    [Fact]
    public void DeclarationRulesAreEnforced()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("rules.luau", """
            local Script = {}

            function Script:start()
                net.sync(self, "a", "a")
                local ok = pcall(function()
                    local names = {}
                    for i = 1, 70 do
                        names[i] = "f" .. i
                    end

                    net.sync(self, table.unpack(names))
                end)
                log.info("too many raised " .. tostring(not ok))
                local ok2 = pcall(function()
                    net.sync(self, "x")
                    net.sync_entity(self, "x")
                end)
                log.info("duplicate kind raised " .. tostring(not ok2))
            end

            return Script
            """);
        harness.AddEntity("e", script);
        harness.Loop.Start();
        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "too many raised true");
        Assert.Contains(harness.Logs, entry => entry.Message == "duplicate kind raised true");
    }

    [Fact]
    public void WireRoundTripsAllValueKinds()
    {
        ScriptInstanceStateKey key = new(ScriptEntityKey.ForNetworkId(7), "asset-1");
        ScriptInstanceStateKey sceneKey = new(ScriptEntityKey.ForSceneObject(Guid.NewGuid()), "asset-2");
        List<ScriptInstanceStateUpdate> updates = new()
        {
            new ScriptInstanceStateUpdate(key, new Dictionary<string, ScriptStateValue>
            {
                ["n"] = ScriptStateValue.ForNumber(3.5),
                ["s"] = ScriptStateValue.ForString("text"),
                ["b"] = ScriptStateValue.ForBoolean(true),
                ["v"] = ScriptStateValue.ForVector(new System.Numerics.Vector3(1f, 2f, 3f)),
                ["e"] = ScriptStateValue.ForEntityReference(ScriptEntityKey.ForSceneObject(Guid.NewGuid())),
                ["gone"] = ScriptStateValue.Nil,
            }),
            new ScriptInstanceStateUpdate(sceneKey, new Dictionary<string, ScriptStateValue>
            {
                ["x"] = ScriptStateValue.ForNumber(1.0),
            }),
        };

        byte[] payload = ScriptStateMessages.Write(updates);
        IReadOnlyList<ScriptInstanceStateUpdate> roundTripped = ScriptStateMessages.Read(payload);

        Assert.Equal(2, roundTripped.Count);
        ScriptInstanceStateUpdate first = roundTripped[0];
        Assert.Equal(7u, first.Key.EntityKey.NetworkId);
        Assert.Equal("asset-1", first.Key.ScriptAssetId);
        Assert.Equal(3.5, first.Fields["n"].Number);
        Assert.Equal("text", first.Fields["s"].Text);
        Assert.True(first.Fields["b"].Flag);
        Assert.Equal(2f, first.Fields["v"].Vector.Y);
        Assert.Equal(ScriptStateValueKind.EntityReference, first.Fields["e"].Kind);
        Assert.Equal(ScriptStateValueKind.Nil, first.Fields["gone"].Kind);
        Assert.Equal(ScriptEntityKeyKind.SceneObject, roundTripped[1].Key.EntityKey.Kind);
    }

    [Fact]
    public void ExtractionReadsDeclaredFieldsAndSkipsUndeclared()
    {
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("counter.luau", """
            local Script = {}

            function Script:start()
                net.sync(self, "count", "label")
                self.count = 5
                self.label = "coins"
                self.secret = "not synced"
            end

            return Script
            """);
        Entity entity = harness.AddEntity("counter", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(3)));
        harness.Loop.Start();
        harness.TickFrames(1);

        IReadOnlyList<ScriptInstanceStateUpdate> states = harness.System.ExtractSyncedInstanceStates();

        ScriptInstanceStateUpdate update = Assert.Single(states);
        Assert.Equal(3u, update.Key.EntityKey.NetworkId);
        Assert.Equal(5.0, update.Fields["count"].Number);
        Assert.Equal("coins", update.Fields["label"].Text);
        Assert.False(update.Fields.ContainsKey("secret"));
    }

    [Fact]
    public void ExtractionRejectsTablesAndMissingKeysSkipInstances()
    {
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("bad.luau", """
            local Script = {}

            function Script:start()
                net.sync(self, "data")
                self.data = { nested = true }
            end

            return Script
            """);
        // no network identity and no scene object reference: the instance cannot sync at all
        Entity bare = harness.AddEntity("bare", script);
        harness.Loop.Start();
        harness.TickFrames(1);

        Assert.Empty(harness.System.ExtractSyncedInstanceStates());

        // with a key the instance syncs but the table field is dropped with an error naming it
        harness.World.AddComponent(bare, new NetworkIdentityComponent(new NetworkEntityId(9)));
        IReadOnlyList<ScriptInstanceStateUpdate> states = harness.System.ExtractSyncedInstanceStates();
        ScriptInstanceStateUpdate update = Assert.Single(states);
        Assert.Empty(update.Fields);
        Assert.Contains(harness.Logs, entry =>
            entry.Level == ScriptLogLevel.Error && entry.Message.Contains("'data'"));
    }

    [Fact]
    public void MigrationRestoreBringsValuesBackAndRunsOnMigratedOnce()
    {
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("restore.luau", """
            local Script = {}

            function Script:start()
                net.sync(self, "count", "label")
                net.sync_entity(self, "partner")
            end

            function Script:on_migrated()
                log.info("migrated count " .. tostring(self.count) ..
                    " label " .. tostring(self.label) ..
                    " partner " .. tostring(self.partner))
            end

            return Script
            """);
        Entity entity = harness.AddEntity("counter", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(4)));
        Entity partner = harness.AddEntity("partner");
        harness.World.AddComponent(partner, new NetworkIdentityComponent(new NetworkEntityId(8)));

        // the stored copy the client held before the migration, keyed by network id
        string assetId = script;
        ScriptStateStore store = hooks.ScriptStates;
        store.Apply(new List<ScriptInstanceStateUpdate>
        {
            new ScriptInstanceStateUpdate(
                new ScriptInstanceStateKey(ScriptEntityKey.ForNetworkId(4), assetId),
                new Dictionary<string, ScriptStateValue>
                {
                    ["count"] = ScriptStateValue.ForNumber(17.0),
                    ["label"] = ScriptStateValue.ForString("coins"),
                    ["partner"] = ScriptStateValue.ForEntityReference(ScriptEntityKey.ForNetworkId(8)),
                }),
        });

        harness.Loop.Start();
        harness.TickFrames(1);

        int partnerId = partner.Id;
        Assert.Contains(harness.Logs, entry =>
            entry.Message == "migrated count 17 label coins partner " + partnerId);
        // exactly once even after more steps
        harness.TickFrames(3);
        Assert.Equal(1, harness.Logs.Count(entry => entry.Message.StartsWith("migrated count")));
    }

    [Fact]
    public void UnresolvableEntityReferencesRestoreAsNil()
    {
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("nilref.luau", """
            local Script = {}

            function Script:start()
                net.sync_entity(self, "partner")
            end

            function Script:on_migrated()
                log.info("partner nil " .. tostring(self.partner == nil))
            end

            return Script
            """);
        Entity entity = harness.AddEntity("e", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(4)));
        hooks.ScriptStates.Apply(new List<ScriptInstanceStateUpdate>
        {
            new ScriptInstanceStateUpdate(
                new ScriptInstanceStateKey(ScriptEntityKey.ForNetworkId(4), script),
                new Dictionary<string, ScriptStateValue>
                {
                    ["partner"] = ScriptStateValue.ForEntityReference(ScriptEntityKey.ForNetworkId(99)),
                }),
        });

        harness.Loop.Start();
        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "partner nil true");
    }
}
