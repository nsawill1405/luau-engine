using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// encrypted in-process host plus two clients on the real coin-run sample: the host collects two
// coins and leaves gracefully, the first client becomes host, the second reconnects, and the run
// finishes exactly once without counting any coin twice
public sealed class CoinRunMigrationTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private static readonly NetworkSettings FastSettings = new(
        DisconnectTimeoutMs: 1200,
        PingIntervalMs: 500,
        ReconnectDelayMs: 100,
        MigrationCandidateTimeoutMs: 1000);


    [Fact]
    public void CoinRunSurvivesHostMigration()
    {
        string sampleRoot = FindSampleRoot();
        SceneDocument document = SceneSerializer.Deserialize(
            File.ReadAllText(Path.Combine(sampleRoot, "assets", "scenes", "main.scene")));
        AssetDatabase assets = new(sampleRoot);
        assets.Refresh();
        NetworkPlayerTemplate template = NetworkPlayerTemplate.Extract(document)!;
        Assert.NotNull(template);

        JoinCode joinCode = JoinCode.Generate();
        List<ScriptLogEntry> hostLogs = new();
        List<ScriptLogEntry> clientALogs = new();
        List<ScriptLogEntry> clientBLogs = new();
        List<NetworkDisconnectReason> clientAEndings = new();
        List<NetworkDisconnectReason> clientBEndings = new();

        // the host binds whatever port the os picks; the clients advertise migration ports before binding them
        PlaySession host = StartSession(document, assets, hostLogs,
            NetworkPlayOptions.Host(0, joinCode, template).WithSettings(FastSettings));
        int hostPort = host.HostPort!.Value;
        int[] migrationPorts = TestPorts.ReserveUdpPorts(2);
        int clientAMigrationPort = migrationPorts[0];
        int clientBMigrationPort = migrationPorts[1];
        PlaySession clientA = StartSession(document, assets, clientALogs,
            NetworkPlayOptions.Client("127.0.0.1", hostPort, joinCode, template, clientAMigrationPort)
                .WithSettings(FastSettings));
        clientA.NetworkDisconnected += reason => clientAEndings.Add(reason);
        PlaySession clientB = StartSession(document, assets, clientBLogs,
            NetworkPlayOptions.Client("127.0.0.1", hostPort, joinCode, template, clientBMigrationPort)
                .WithSettings(FastSettings));
        clientB.NetworkDisconnected += reason => clientBEndings.Add(reason);

        // everyone settles: both clients connected with owned players
        PumpAll(host, clientA, clientB, () => host.HostPeerCount == 2, frames: 600);

        // coin positions before anything moves, keyed by name for the teleports
        Dictionary<string, Vector3> coinPositions = CoinPositions(host.World);
        Assert.Equal(8, coinPositions.Count);

        // the host collects two coins by teleporting onto them, then steps far away so nothing
        // else is collected by accident while the migration settles
        CollectCoin(host, clientA, clientB, coinPositions["Coin 1"], 1);
        CollectCoin(host, clientA, clientB, coinPositions["Coin 2"], 2);
        TeleportPlayer(host.World, new Vector3(100.0, 30.0, 100.0));
        PumpAll(host, clientA, clientB, 30);
        Assert.Equal(2.0, StateNumber(host, "coins"));

        // the host hands over and leaves; whichever client joined first becomes the new host
        Assert.True(host.TryLeaveWithMigration());
        host.Dispose();
        PumpClients(clientA, clientB, () =>
            clientA.NetworkMode == NetworkPlayMode.Host || clientB.NetworkMode == NetworkPlayMode.Host, frames: 6000);
        PlaySession newHost = clientA.NetworkMode == NetworkPlayMode.Host ? clientA : clientB;
        PlaySession remaining = ReferenceEquals(newHost, clientA) ? clientB : clientA;
        List<ScriptLogEntry> newHostLogs = ReferenceEquals(newHost, clientA) ? clientALogs : clientBLogs;
        List<ScriptLogEntry> remainingLogs = ReferenceEquals(newHost, clientA) ? clientBLogs : clientALogs;

        // the other client reconnects to the new host and keeps its player
        PumpClients(newHost, remaining, () => newHost.HostPeerCount == 1, frames: 4000);
        Assert.Equal(NetworkPlayMode.Client, remaining.NetworkMode);

        // shared state survived intact: still two coins of eight, no double counting
        PumpClients(newHost, remaining, () => StateNumber(remaining, "coins") == 2.0, frames: 600);
        Assert.Equal(2.0, StateNumber(newHost, "coins"));
        Assert.Equal(8.0, StateNumber(newHost, "coins_total"));
        Assert.Equal(8.0, StateNumber(remaining, "coins_total"));

        // the remaining client's input still drives its own player on the new host
        Entity remainingPlayer = FindSpawnedPlayer(newHost.World);
        double startX = newHost.World.GetComponent<TransformComponent>(remainingPlayer).Position.X;
        remaining.Input.KeyDown(Runtime.Key.D);
        PumpClients(newHost, remaining, () =>
            newHost.World.GetComponent<TransformComponent>(remainingPlayer).Position.X > startX + 0.2, frames: 600);
        remaining.Input.KeyUp(Runtime.Key.D);

        // the migrated host drives only its own pre-migration copy with local input: the departed
        // host's scene player reads zero and stays put
        Entity hostCopy = FindUnownedSpawnedPlayer(newHost.World);
        Entity scenePlayer = FindScenePlayer(newHost.World);
        double copyStartX = newHost.World.GetComponent<TransformComponent>(hostCopy).Position.X;
        double sceneStartX = newHost.World.GetComponent<TransformComponent>(scenePlayer).Position.X;
        newHost.Input.KeyDown(Runtime.Key.D);
        PumpClients(newHost, remaining, () =>
            newHost.World.GetComponent<TransformComponent>(hostCopy).Position.X > copyStartX + 0.2, frames: 600);
        newHost.Input.KeyUp(Runtime.Key.D);
        double sceneEndX = newHost.World.GetComponent<TransformComponent>(scenePlayer).Position.X;
        Assert.Equal(sceneStartX, sceneEndX, 3);

        // the new host collects the rest; the win fires exactly once across the whole run
        string[] remainingCoins = { "Coin 3", "Coin 4", "Coin 5", "Coin 6", "Coin 7", "Coin 8" };
        foreach (string coinName in remainingCoins)
        {
            CollectRemainingCoin(newHost, remaining, coinPositions[coinName], coinName);
        }

        PumpClients(newHost, remaining, () => StateNumber(newHost, "coins") >= 8.0, frames: 300);

        int winCount = hostLogs.Count(entry => entry.Message == "you win")
            + newHostLogs.Count(entry => entry.Message == "you win")
            + remainingLogs.Count(entry => entry.Message == "you win");
        Assert.Equal(1, winCount);
        Assert.Equal(8.0, StateNumber(newHost, "coins_total"));

        // neither client session ever dropped out during the migration
        Assert.Empty(clientAEndings);
        Assert.Empty(clientBEndings);

        clientB.Dispose();
        clientA.Dispose();
    }

    private static void CollectCoin(
        PlaySession host, PlaySession clientA, PlaySession clientB, Vector3 position, double expectedCount)
    {
        TeleportPlayer(host.World, position);
        PumpAll(host, clientA, clientB, () => StateNumber(host, "coins") >= expectedCount, frames: 300);
    }

    // teleports onto the coin unless an earlier accident already collected it, and waits for the
    // coin entity to leave the world either way
    private static void CollectRemainingCoin(
        PlaySession newHost, PlaySession clientB, Vector3 position, string coinName)
    {
        if (!CoinExists(newHost.World, coinName))
        {
            return;
        }

        TeleportPlayer(newHost.World, position);
        PumpClients(newHost, clientB, () => !CoinExists(newHost.World, coinName), frames: 300);
        TeleportPlayer(newHost.World, new Vector3(100.0, 30.0, 100.0));
    }

    private static bool CoinExists(EcsWorld world, string coinName)
    {
        foreach ((Entity _, NameComponent name) in world.Query<NameComponent>())
        {
            if (name.Value == coinName)
            {
                return true;
            }
        }

        return false;
    }

    private static void TeleportPlayer(EcsWorld world, Vector3 position)
    {
        Entity player = FindScenePlayer(world);
        TransformComponent transform = world.GetComponent<TransformComponent>(player);
        transform.Position = new Vector3(position.X, position.Y, position.Z);
    }

    // the migrated host's own copy is the spawned player without an owner: the remaining client
    // owns the other one
    private static Entity FindUnownedSpawnedPlayer(EcsWorld world)
    {
        foreach ((Entity entity, NetworkSpawnComponent _) in world.Query<NetworkSpawnComponent>())
        {
            if (world.TryGetComponent(entity, out NetworkIdentityComponent? identity) &&
                identity.OwnerPeerId is null)
            {
                return entity;
            }
        }

        throw new InvalidOperationException("No unowned spawned player entity in this world.");
    }

    private static Entity FindScenePlayer(EcsWorld world)
    {
        foreach ((Entity entity, NameComponent name) in world.Query<NameComponent>())
        {
            if (name.Value == "Player")
            {
                return entity;
            }
        }

        throw new InvalidOperationException("No Player entity in this world.");
    }

    // the client-owned copy: after migration the new host's own copy is unowned, so the owned one
    // belongs to the remaining client
    private static Entity FindSpawnedPlayer(EcsWorld world)
    {
        foreach ((Entity entity, NetworkSpawnComponent _) in world.Query<NetworkSpawnComponent>())
        {
            if (world.TryGetComponent(entity, out NetworkIdentityComponent? identity) &&
                identity.OwnerPeerId is not null)
            {
                return entity;
            }
        }

        throw new InvalidOperationException("No client-owned spawned player entity in this world.");
    }

    private static Dictionary<string, Vector3> CoinPositions(EcsWorld world)
    {
        Dictionary<string, Vector3> positions = new(StringComparer.Ordinal);
        foreach ((Entity entity, NameComponent name) in world.Query<NameComponent>())
        {
            if (name.Value.StartsWith("Coin ", StringComparison.Ordinal))
            {
                positions[name.Value] = world.GetComponent<TransformComponent>(entity).Position;
            }
        }

        return positions;
    }

    private static double StateNumber(PlaySession session, string key)
    {
        if (session.Scripts is null)
        {
            return -1.0;
        }

        return session.Scripts.SharedState.TryGetValue(key, out object? value) && value is double number
            ? number
            : -1.0;
    }

    private static PlaySession StartSession(
        SceneDocument document, AssetDatabase assets, List<ScriptLogEntry> logs, NetworkPlayOptions options)
    {
        EcsWorld world = SceneWorldFactory.CreateWorld(document);
        PlaySession session = new(world, assets, AudioOutput.Silent, logs.Add, options);
        session.Start();
        return session;
    }

    private static void PumpAll(PlaySession host, PlaySession clientA, PlaySession clientB, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            host.Tick(FrameSeconds);
            clientA.Tick(FrameSeconds);
            clientB.Tick(FrameSeconds);
            Thread.Sleep(2);
        }

        Assert.True(done(), "timed out waiting for the three-way session");
    }

    private static void PumpAll(PlaySession host, PlaySession clientA, PlaySession clientB, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            host.Tick(FrameSeconds);
            clientA.Tick(FrameSeconds);
            clientB.Tick(FrameSeconds);
            Thread.Sleep(2);
        }
    }

    private static void PumpClients(PlaySession clientA, PlaySession clientB, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            clientA.Tick(FrameSeconds);
            clientB.Tick(FrameSeconds);
            Thread.Sleep(2);
        }

        string state = "clientA phase: " + clientA.Migrator?.Phase
            + " mode: " + clientA.NetworkMode
            + " clientB phase: " + clientB.Migrator?.Phase
            + " mode: " + clientB.NetworkMode
            + " migrating: " + clientA.Migrator?.IsMigrating;
        Assert.True(done(), "timed out waiting for the migrated session; " + state);
    }

    private static string FindSampleRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "samples", "coin-run", "assets")))
            {
                return Path.Combine(directory.FullName, "samples", "coin-run");
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find samples/coin-run.");
    }
}
