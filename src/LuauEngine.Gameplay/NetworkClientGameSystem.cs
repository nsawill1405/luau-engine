using LuauEngine.Networking;
using LuauEngine.Physics;
using LuauEngine.Physics.TwoD;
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
    private Func<PhysicsWorld?>? physics3D;
    private Func<PhysicsWorld2D?>? physics2D;
    private EcsWorld? world;
    private uint ownerStateTick;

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

    // clients never apply synced script state to running instances; they store it so a migration
    // can hand it back to the instances that restart here
    public void AttachScriptStateStore(ScriptStateStore store)
    {
        replication.ScriptStateReceived += store.Apply;
    }

    public event Action<NetworkDisconnectReason>? Disconnected;

    // owner-authoritative simulation needs the local physics worlds to read and write velocities;
    // the accessors are live because migration replaces the worlds
    public void ConfigureOwnerSimulation(Func<PhysicsWorld?> physicsWorld3D, Func<PhysicsWorld2D?> physicsWorld2D)
    {
        physics3D = physicsWorld3D;
        physics2D = physicsWorld2D;
        replication.OwnerCorrectionReceived += ApplyOwnerCorrection;
    }

    public void Start(GameContext context)
    {
        world = context.World;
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

        SendOwnerStates();
    }

    // every fixed step the client streams the state of each entity it simulates itself, so the
    // host can validate it and redistribute it to the other peers
    private void SendOwnerStates()
    {
        if (world is null || replication.LocalPeerId is null || !client.IsConnected)
        {
            return;
        }

        ownerStateTick++;
        foreach ((Entity entity, TransformComponent transform) in world.Query<TransformComponent>())
        {
            if (!NetworkAuthorityRules.IsLocallyOwnerDriven(world, entity, replication.LocalPeerId))
            {
                continue;
            }

            if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
            {
                continue;
            }

            // an entity the manifest spawned this step has no body until physics syncs it, so its
            // state goes out from the next step on
            if (!TryReadLocalVelocity(entity, out SceneVector3 velocity))
            {
                continue;
            }

            try
            {
                client.SendSequenced(OwnerStateMessages.WriteOwnerState(
                    identity.NetworkId.Value,
                    ownerStateTick,
                    transform.Position,
                    transform.RotationDegrees,
                    velocity));
            }
            catch (InvalidOperationException)
            {
                // the connection can drop mid-step; the disconnect event handles it
                return;
            }
        }
    }

    // velocity of a locally simulated dynamic body; false while physics hasn't created the body yet
    private bool TryReadLocalVelocity(Entity entity, out SceneVector3 velocity)
    {
        velocity = SceneVector3.Zero;
        PhysicsWorld? world3D = physics3D?.Invoke();
        if (world!.TryGetComponent(entity, out RigidbodyComponent? rigidbody) &&
            rigidbody.BodyType == RigidbodyType.Dynamic &&
            world3D is not null)
        {
            if (!world3D.HasBody(entity))
            {
                return false;
            }

            velocity = world3D.GetLinearVelocity(entity);
            return true;
        }

        PhysicsWorld2D? world2D = physics2D?.Invoke();
        if (world.TryGetComponent(entity, out Rigidbody2DComponent? rigidbody2D) &&
            rigidbody2D.BodyType == RigidbodyType.Dynamic &&
            world2D is not null)
        {
            if (!world2D.HasBody(entity))
            {
                return false;
            }

            LuauEngine.Scene.Vector2 planar = world2D.GetLinearVelocity(entity);
            velocity = new SceneVector3(planar.X, planar.Y, 0.0);
            return true;
        }

        return true;
    }

    // the host clamped an update it judged too fast: teleport back to the clamped pose and rewrite
    // the velocity so the client does not immediately overshoot again
    private void ApplyOwnerCorrection(OwnerCorrection correction)
    {
        if (world is null)
        {
            return;
        }

        Entity? entity = replication.GetEntityForNetworkId(correction.NetworkId);
        if (entity is null || !world.TryGetComponent(entity.Value, out TransformComponent? transform))
        {
            return;
        }

        transform.Position = correction.Position;
        transform.RotationDegrees = correction.RotationDegrees;
        PhysicsWorld? world3D = physics3D?.Invoke();
        if (world3D is not null &&
            world.TryGetComponent(entity.Value, out RigidbodyComponent? rigidbody) &&
            rigidbody.BodyType == RigidbodyType.Dynamic)
        {
            world3D.SetLinearVelocity(entity.Value, correction.LinearVelocity);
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
