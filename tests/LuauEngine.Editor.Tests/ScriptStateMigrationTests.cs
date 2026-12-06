using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// end to end over encrypted loopback: a script with a synced counter and a synced entity
// reference keeps both across a host migration, and on_migrated runs exactly once
public sealed class ScriptStateMigrationTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private static readonly NetworkSettings FastSettings = new(
        DisconnectTimeoutMs: 1200,
        PingIntervalMs: 500,
        ReconnectDelayMs: 100,
        MigrationCandidateTimeoutMs: 1000);

    private const string CounterScript = """
        local Script = {}

        function Script:start()
            net.sync(self, "count")
            net.sync_entity(self, "partner")
        end

        function Script:fixed_update(dt)
            if not self.partner then
                local target = scene.find("target")
                if target then
                    self.partner = target
                end
            end

            self.count = (self.count or 0) + 1
        end

        function Script:on_migrated()
            log.info("migrated count " .. tostring(self.count) ..
                " partner " .. tostring(self.partner ~= nil))
        end

        return Script
        """;

    [Fact]
    public void SyncedStateSurvivesHostMigration()
    {
        using TempAssetProject project = new();
        project.WriteAsset("scripts/counter.luau", CounterScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/scripts/counter.luau", out AssetId scriptId));

        SceneDocument document = BuildScene(scriptId.ToString());
        JoinCode joinCode = JoinCode.Generate();
        List<ScriptLogEntry> hostLogs = new();
        List<ScriptLogEntry> clientLogs = new();

        PlaySession host = StartSession(document, assets, hostLogs,
            NetworkPlayOptions.Host(0, joinCode, null).WithSettings(FastSettings));
        int hostPort = host.HostPort!.Value;
        int migrationPort = TestPorts.ReserveUdpPort();
        PlaySession client = StartSession(document, assets, clientLogs,
            NetworkPlayOptions.Client("127.0.0.1", hostPort, joinCode, null, migrationPort)
                .WithSettings(FastSettings));

        // let the counter run up on the host and replicate into the client's store
        PumpBoth(host, client, () => CountOn(host) >= 8.0, frames: 600);
        // a few extra frames so the latest diff crosses the wire before the host leaves
        for (int frame = 0; frame < 30; frame++)
        {
            host.Tick(FrameSeconds);
            client.Tick(FrameSeconds);
            Thread.Sleep(2);
        }

        double countBeforeLeave = CountOn(host);
        Assert.True(countBeforeLeave >= 8.0, "counter ran up on the host, got " + countBeforeLeave);

        // the host hands over and leaves; the client becomes host
        Assert.True(host.TryLeaveWithMigration());
        host.Dispose();
        PumpClient(client, () => client.NetworkMode == NetworkPlayMode.Host, frames: 6000);

        // on_migrated ran exactly once with the pre-migration count and a live partner reference
        PumpClient(client, 30);
        List<string> migrationLogs = clientLogs
            .Where(entry => entry.Message.StartsWith("migrated count", StringComparison.Ordinal))
            .Select(entry => entry.Message)
            .ToList();
        string line = Assert.Single(migrationLogs);
        Assert.EndsWith(" partner true", line);

        // the count continued from where the old host stopped instead of restarting at zero
        double countAfter = CountOn(client);
        Assert.True(countAfter >= countBeforeLeave,
            "count " + countAfter + " continued from " + countBeforeLeave);

        client.Dispose();
    }

    [Fact]
    public void SyncedFieldsAreVisibleInsideStartAfterMigration()
    {
        const string guardScript = """
            local Script = {}

            function Script:start()
                net.sync(self, "initialized")
                if self.initialized == nil then
                    self.initialized = true
                    log.info("first init")
                else
                    log.info("guarded restart")
                end
            end

            return Script
            """;

        using TempAssetProject project = new();
        project.WriteAsset("scripts/guard.luau", guardScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/scripts/guard.luau", out AssetId scriptId));

        SceneDocument document = BuildScene(scriptId.ToString());
        JoinCode joinCode = JoinCode.Generate();
        List<ScriptLogEntry> hostLogs = new();
        List<ScriptLogEntry> clientLogs = new();

        PlaySession host = StartSession(document, assets, hostLogs,
            NetworkPlayOptions.Host(0, joinCode, null).WithSettings(FastSettings));
        int hostPort = host.HostPort!.Value;
        int migrationPort = TestPorts.ReserveUdpPort();
        PlaySession client = StartSession(document, assets, clientLogs,
            NetworkPlayOptions.Client("127.0.0.1", hostPort, joinCode, null, migrationPort)
                .WithSettings(FastSettings));

        // the original host initializes once and replicates the synced flag to the client
        PumpBoth(host, client,
            () => hostLogs.Count(entry => entry.Message == "first init") == 1,
            frames: 600);
        for (int frame = 0; frame < 30; frame++)
        {
            host.Tick(FrameSeconds);
            client.Tick(FrameSeconds);
            Thread.Sleep(2);
        }

        Assert.True(host.TryLeaveWithMigration());
        host.Dispose();
        PumpClient(client, () => client.NetworkMode == NetworkPlayMode.Host, frames: 6000);
        PumpClient(client, 30);

        // the restarted instance saw self.initialized before start() ran, so the guard held
        Assert.Contains(clientLogs, entry => entry.Message == "guarded restart");
        Assert.DoesNotContain(clientLogs, entry => entry.Message == "first init");

        client.Dispose();
    }

    private static double CountOn(PlaySession session)
    {
        if (session.Scripts is null)
        {
            return -1.0;
        }

        // the counter lives on the script instance, so read it through extraction on host sessions
        foreach (ScriptInstanceStateUpdate update in session.Scripts.ExtractSyncedInstanceStates())
        {
            if (update.Fields.TryGetValue("count", out ScriptStateValue? value))
            {
                return value.Number;
            }
        }

        return -1.0;
    }

    private static SceneDocument BuildScene(string scriptAssetId)
    {
        SceneDocument document = new();
        SceneObject counter = document.CreateObject("counter");
        counter.AddComponent(new TransformComponent());
        counter.AddComponent(new ScriptComponent { ScriptAssetId = scriptAssetId });
        counter.AddComponent(new NetworkReplicationComponent());

        SceneObject target = document.CreateObject("target");
        target.AddComponent(new TransformComponent { Position = new Vector3(1.0, 0.0, 0.0) });
        target.AddComponent(new NetworkReplicationComponent());
        return document;
    }

    private static PlaySession StartSession(
        SceneDocument document, AssetDatabase assets, List<ScriptLogEntry> logs, NetworkPlayOptions options)
    {
        EcsWorld world = SceneWorldFactory.CreateWorld(document);
        PlaySession session = new(world, assets, AudioOutput.Silent, logs.Add, options);
        session.Start();
        return session;
    }

    private static void PumpBoth(PlaySession host, PlaySession client, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            host.Tick(FrameSeconds);
            client.Tick(FrameSeconds);
            Thread.Sleep(2);
        }

        Assert.True(done(), "timed out waiting for the session");
    }

    private static void PumpClient(PlaySession client, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            client.Tick(FrameSeconds);
            Thread.Sleep(2);
        }

        Assert.True(done(), "timed out waiting for the migration; phase: " + client.Migrator?.Phase);
    }

    private static void PumpClient(PlaySession client, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            client.Tick(FrameSeconds);
            Thread.Sleep(2);
        }
    }
}
