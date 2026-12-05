using LuauEngine.Gameplay;
using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptNetApiTests
{
    [Fact]
    public void OfflineModeReportsOfflineAndFallsBackToLocalInput()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                if self.done then
                    return
                end

                self.done = true
                log.info("mode " .. net.mode())
                local move = net.axis(self.entity, "move")
                log.info("move x " .. move.x)
                log.info("owner nil " .. tostring(net.owner(self.entity) == nil))
                log.info("local nil " .. tostring(net.local_entity() == nil))
            end

            return Script
            """);
        Entity entity = harness.AddEntity("player", script);
        harness.Loop.Start();
        harness.Input.KeyDown(Runtime.Key.D);

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "mode offline");
        Assert.Contains(harness.Logs, entry => entry.Message == "move x 1");
        Assert.Contains(harness.Logs, entry => entry.Message == "owner nil true");
        Assert.Contains(harness.Logs, entry => entry.Message == "local nil true");
    }

    [Fact]
    public void MigratedHostDrivesOnlyItsOwnEntitiesWithLocalInput()
    {
        NetworkInputState remoteInput = new();
        NetworkScriptHooks hooks = new()
        {
            Mode = NetworkPlayMode.Host,
            RemoteInput = remoteInput,
            DrivenNetworkIds = new List<uint> { 7 },
        };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                if self.done then
                    return
                end

                self.done = true
                local move = net.axis(self.entity, "move")
                log.info(self.name .. " move " .. move.x)
                log.info(self.name .. " jump " .. tostring(net.action_down(self.entity, "jump")))
                log.info(self.name .. " pressed " .. tostring(net.action_pressed(self.entity, "jump")))
                log.info(self.name .. " local is self " .. tostring(net.local_entity() == self.entity))
            end

            return Script
            """);
        Entity own = harness.AddEntity("own", script);
        harness.World.AddComponent(own, new NetworkIdentityComponent(new NetworkEntityId(7)));
        Entity departed = harness.AddEntity("departed", script);
        harness.World.AddComponent(departed, new NetworkIdentityComponent(new NetworkEntityId(8)));
        harness.Loop.Start();
        harness.Input.KeyDown(Runtime.Key.D);
        harness.Input.KeyDown(Runtime.Key.Space);

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "own move 1");
        Assert.Contains(harness.Logs, entry => entry.Message == "own jump true");
        Assert.Contains(harness.Logs, entry => entry.Message == "own local is self true");
        Assert.Contains(harness.Logs, entry => entry.Message == "departed move 0");
        Assert.Contains(harness.Logs, entry => entry.Message == "departed jump false");
        Assert.Contains(harness.Logs, entry => entry.Message == "departed pressed false");
        Assert.Contains(harness.Logs, entry => entry.Message == "departed local is self false");
    }

    [Fact]
    public void OriginalHostDrivesEveryUnownedEntityWithLocalInput()
    {
        NetworkInputState remoteInput = new();
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host, RemoteInput = remoteInput };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                if self.done then
                    return
                end

                self.done = true
                local move = net.axis(self.entity, "move")
                log.info("move " .. move.x .. " local nil " .. tostring(net.local_entity() == nil))
            end

            return Script
            """);
        Entity entity = harness.AddEntity("player", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(8)));
        harness.Loop.Start();
        harness.Input.KeyDown(Runtime.Key.D);

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "move 1 local nil true");
    }

    [Fact]
    public void HostReadsRemotePeerAxisAndButtons()
    {
        NetworkInputState remoteInput = new();
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host, RemoteInput = remoteInput };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                if self.done then
                    return
                end

                self.done = true
                local move = net.axis(self.entity, "move")
                log.info("remote move " .. move.x .. "," .. move.y)
                log.info("jump down " .. tostring(net.action_down(self.entity, "jump")))
                log.info("jump pressed " .. tostring(net.action_pressed(self.entity, "jump")))
                log.info("owner " .. tostring(net.owner(self.entity)))
                log.info("host mode " .. net.mode())
            end

            return Script
            """);
        Entity entity = harness.AddEntity("puppet", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(9)) { OwnerPeerId = 3 });
        var command = new ClientInputCommand(1, new Vector3(1.0, 0.0, -1.0)) { Buttons = NetworkButtons.Jump };
        remoteInput.RecordApplied(3, command);
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "remote move 1,-1");
        Assert.Contains(harness.Logs, entry => entry.Message == "jump down true");
        Assert.Contains(harness.Logs, entry => entry.Message == "jump pressed true");
        Assert.Contains(harness.Logs, entry => entry.Message == "owner 3");
        Assert.Contains(harness.Logs, entry => entry.Message == "host mode host");
    }

    [Fact]
    public void PressedEdgeFallsOffOnTheNextAppliedCommand()
    {
        NetworkInputState remoteInput = new();
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host, RemoteInput = remoteInput };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                log.info("pressed " .. tostring(net.action_pressed(self.entity, "jump")))
            end

            return Script
            """);
        Entity entity = harness.AddEntity("puppet", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(9)) { OwnerPeerId = 3 });
        remoteInput.RecordApplied(3, new ClientInputCommand(1, Vector3.Zero) { Buttons = NetworkButtons.Jump });
        harness.Loop.Start();
        harness.TickFrames(1);

        // same command still applied: pressed stays true because no newer command arrived;
        // once a newer command without the button lands the edge is gone
        remoteInput.RecordApplied(3, new ClientInputCommand(2, Vector3.Zero));
        harness.TickFrames(1);

        int pressedTrue = 0;
        int pressedFalse = 0;
        foreach (ScriptLogEntry entry in harness.Logs)
        {
            if (entry.Message == "pressed true")
            {
                pressedTrue++;
            }

            if (entry.Message == "pressed false")
            {
                pressedFalse++;
            }
        }

        Assert.Equal(1, pressedTrue);
        Assert.Equal(1, pressedFalse);
    }

    [Fact]
    public void UnknownAxisRaisesLikeTheInputApi()
    {
        NetworkInputState remoteInput = new();
        NetworkScriptHooks hooks = new() { Mode = NetworkPlayMode.Host, RemoteInput = remoteInput };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                net.axis(self.entity, "steer")
            end

            return Script
            """);
        harness.AddEntity("puppet", script);
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry =>
            entry.Level == ScriptLogLevel.Error
            && entry.Message.Contains("unknown axis 'steer'", StringComparison.Ordinal));
    }

    [Fact]
    public void ClientLocalEntityResolvesThroughOwnership()
    {
        NetworkInputState remoteInput = new();
        NetworkScriptHooks hooks = new()
        {
            Mode = NetworkPlayMode.Client,
            RemoteInput = remoteInput,
            LocalPeerId = () => 5,
        };
        using ScriptTestHarness harness = new(networkHooks: hooks);
        string script = harness.AddScript("net.luau", """
            local Script = {}

            function Script:update(dt)
                if self.done then
                    return
                end

                self.done = true
                log.info("mine " .. tostring(net.local_entity() == self.entity))
                log.info("mode " .. net.mode())
            end

            return Script
            """);
        Entity entity = harness.AddEntity("puppet", script);
        harness.World.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(2)) { OwnerPeerId = 5 });
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry => entry.Message == "mine true");
        Assert.Contains(harness.Logs, entry => entry.Message == "mode client");
    }

    [Fact]
    public void RunOnFilterSkipsAuthorityScripts()
    {
        using ScriptTestHarness everyoneOnly = new(runOnFilter: ScriptRunOn.Everyone);
        string authorityScript = everyoneOnly.AddScript("authority.luau", """
            local Script = {}

            function Script:update(dt)
                log.info("authority ran")
            end

            return Script
            """);
        Entity entity = everyoneOnly.AddEntity("scripted", authorityScript);
        everyoneOnly.World.GetComponent<ScriptComponent>(entity).RunOn = ScriptRunOn.Authority;
        everyoneOnly.Loop.Start();

        everyoneOnly.TickFrames(2);

        Assert.DoesNotContain(everyoneOnly.Logs, entry => entry.Message == "authority ran");
    }

    [Fact]
    public void ReplicatedStateLandsInSharedState()
    {
        using ScriptTestHarness harness = new();
        Dictionary<string, SharedStateValue> entries = new()
        {
            ["coins"] = SharedStateValue.FromNumber(4.0),
            ["won"] = SharedStateValue.FromBoolean(true),
        };

        harness.System.ApplyReplicatedState(entries);

        Assert.Equal(4.0, harness.System.SharedState["coins"]);
        Assert.Equal(true, harness.System.SharedState["won"]);
    }
}
