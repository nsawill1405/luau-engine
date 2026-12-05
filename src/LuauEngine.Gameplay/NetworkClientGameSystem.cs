using LuauEngine.Networking;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;
using SceneVector3 = LuauEngine.Scene.Vector3;

namespace LuauEngine.Gameplay;

// the client's network step: pumps the transport, ships the local move axis and buttons every
// fixed step, and advances interpolation on the render clock. scripts filtered to everyone-mode
// read replicated state; physics does not run here.
public sealed class NetworkClientGameSystem : IGameSystem
{
    private readonly INetworkClientTransport client;
    private readonly TransformReplicationClient replication;
    private readonly HostMigrator? migrator;
    private ScriptGameSystem? scripts;
    private double interpolationCarry;

    public NetworkClientGameSystem(
        INetworkClientTransport client, TransformReplicationClient replication, HostMigrator? migrator = null)
    {
        this.client = client;
        this.replication = replication;
        this.migrator = migrator;
        client.Disconnected += reason =>
        {
            // a migration tries candidate hosts one at a time, and each failed attempt surfaces as
            // a disconnect here; only a failure outside migration ends the session
            if (migrator?.IsMigrating != true)
            {
                Disconnected?.Invoke(reason);
            }
        };
        replication.SharedStateReceived += entries => scripts?.ApplyReplicatedState(entries);
    }

    // the script system is built after the network transport in PlaySession, so it attaches late
    public void AttachScripts(ScriptGameSystem? scriptSystem)
    {
        scripts = scriptSystem;
    }

    public event Action<NetworkDisconnectReason>? Disconnected;

    public void Start(GameContext context)
    {
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        PollTransport();
        if (!client.IsConnected)
        {
            return;
        }

        System.Numerics.Vector2 move = context.InputMap.Axis(context.Input, "move");
        uint buttons = 0;
        if (context.InputMap.ActionDown(context.Input, "jump"))
        {
            buttons |= NetworkButtons.Jump;
        }

        if (context.InputMap.ActionDown(context.Input, "fire"))
        {
            buttons |= NetworkButtons.Fire;
        }

        if (context.InputMap.ActionDown(context.Input, "interact"))
        {
            buttons |= NetworkButtons.Interact;
        }

        // x goes into X and y into Z, matching how host-side net.axis unpacks it
        SceneVector3 movement = new(move.X, 0.0, move.Y);
        try
        {
            replication.SendInput(movement, buttons);
        }
        catch (InvalidOperationException)
        {
            // the connection can drop between Poll and SendInput; the disconnect event handles it
        }
    }

    public void Update(GameContext context, double deltaSeconds)
    {
        PollTransport();
        // interpolation runs on tick time: snapshots arrive per fixed step, so convert frame
        // seconds into ticks and carry the fraction forward
        double ticksPerSecond = 1.0 / context.Time.FixedDeltaSeconds;
        double elapsedTicks = (deltaSeconds * ticksPerSecond) + interpolationCarry;
        interpolationCarry = elapsedTicks - Math.Floor(elapsedTicks);
        replication.AdvanceInterpolation(elapsedTicks);
    }

    public void Stop()
    {
    }

    private void PollTransport()
    {
        if (migrator is not null)
        {
            migrator.Poll();
            return;
        }

        client.Poll();
    }
}
