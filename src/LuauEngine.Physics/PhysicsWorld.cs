using BepuPhysics;
using BepuUtilities.Memory;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

// single-threaded Bepu simulation over the entities of an EcsWorld; no thread dispatcher keeps steps deterministic
public sealed class PhysicsWorld : IDisposable
{
    private readonly BufferPool _bufferPool;
    private readonly Simulation _simulation;
    private readonly BodyRegistry _registry = new();
    private readonly ContactCollector _collector = new();
    private readonly ContactEventTracker _eventTracker = new();
    private readonly BodySynchronizer _synchronizer;
    private readonly TransformBridge _transformBridge;
    private bool _isDisposed;

    public PhysicsWorld()
        : this(PhysicsSettings.Default)
    {
    }

    public PhysicsWorld(PhysicsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();

        _bufferPool = new BufferPool();
        NarrowPhaseCallbacks narrowPhase = new(_registry, _collector);
        PoseIntegratorCallbacks poseIntegrator = new(_registry, PoseMath.ToNumerics(settings.Gravity));
        SolveDescription solveDescription = new(settings.VelocityIterations, settings.SubstepCount);
        _simulation = Simulation.Create(_bufferPool, narrowPhase, poseIntegrator, solveDescription);
        _synchronizer = new BodySynchronizer(_simulation, _registry);
        _transformBridge = new TransformBridge(_simulation, _registry);
    }

    public event Action<Entity, Entity>? ContactBegan;

    public event Action<Entity, Entity>? ContactEnded;

    public event Action<Entity, Entity>? TriggerEntered;

    public event Action<Entity, Entity>? TriggerExited;

    // entities matching this predicate are always kinematic, whatever their rigidbody says;
    // assign it once before the first Sync, it is read every step
    public Func<Entity, bool>? KinematicOverride
    {
        get => _synchronizer.KinematicOverride;
        set => _synchronizer.KinematicOverride = value;
    }

    public void Sync(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        ThrowIfDisposed();
        _synchronizer.Sync(world);
    }

    public void Step(EcsWorld world, double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        ThrowIfDisposed();
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), "Physics step must be positive and finite.");
        }

        float stepSeconds = (float)deltaSeconds;
        _synchronizer.Sync(world);
        _transformBridge.PushTransforms(world, stepSeconds);
        _collector.Clear();
        _simulation.Timestep(stepSeconds);
        _transformBridge.PullTransforms(world);

        HashSet<ContactPair> touching = _collector.Snapshot();
        ContactChanges changes = _eventTracker.Advance(touching, IsResting);
        RaiseEvents(changes);
    }

    // true once Sync has created a body for the entity
    public bool HasBody(Entity entity)
    {
        ThrowIfDisposed();
        return _registry.TryGet(entity, out _);
    }

    public Vector3 GetLinearVelocity(Entity entity)
    {
        ThrowIfDisposed();
        PhysicsBody body = RequireBody(entity);
        if (body.Kind == BodyKind.Static)
        {
            throw new InvalidOperationException($"Entity {entity.Id} is static and has no velocity.");
        }

        BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
        return PoseMath.ToEngine(reference.Velocity.Linear);
    }

    public void SetLinearVelocity(Entity entity, Vector3 velocity)
    {
        ThrowIfDisposed();
        NumericsVector3 linear = RequireFiniteVector(nameof(velocity), velocity);
        BodyReference reference = RequireDynamicBody(entity);
        reference.Awake = true;
        reference.Velocity.Linear = linear;
    }

    public void ApplyImpulse(Entity entity, Vector3 impulse)
    {
        ThrowIfDisposed();
        NumericsVector3 linearImpulse = RequireFiniteVector(nameof(impulse), impulse);
        BodyReference reference = RequireDynamicBody(entity);
        reference.Awake = true;
        reference.ApplyLinearImpulse(linearImpulse);
    }

    public bool Raycast(Vector3 origin, Vector3 direction, double maxDistance, uint layerMask, out RaycastHit hit)
    {
        ThrowIfDisposed();
        NumericsVector3 rayOrigin = RequireFiniteVector(nameof(origin), origin);
        NumericsVector3 rayDirection = RequireFiniteVector(nameof(direction), direction);
        if (rayDirection.LengthSquared() <= 0.0f)
        {
            throw new ArgumentException("Raycast direction cannot be zero.", nameof(direction));
        }

        if (!double.IsFinite(maxDistance) || maxDistance <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDistance), "Raycast distance must be positive and finite.");
        }

        NumericsVector3 unitDirection = NumericsVector3.Normalize(rayDirection);
        ClosestRayHitHandler handler = new(_registry, layerMask);
        _simulation.RayCast(rayOrigin, unitDirection, (float)maxDistance, ref handler);
        if (!handler.HasHit)
        {
            hit = default;
            return false;
        }

        CollidableInfo info = _registry.GetCollidable(handler.Collidable);
        NumericsVector3 point = rayOrigin + (unitDirection * handler.Distance);
        Vector3 hitPoint = PoseMath.ToEngine(point);
        Vector3 hitNormal = PoseMath.ToEngine(handler.Normal);
        hit = new RaycastHit(info.Entity, hitPoint, hitNormal, handler.Distance);
        return true;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _simulation.Dispose();
        _bufferPool.Clear();
    }

    private bool IsResting(Entity entity)
    {
        if (!_registry.TryGet(entity, out PhysicsBody body))
        {
            return false;
        }

        if (body.Kind == BodyKind.Static)
        {
            return true;
        }

        BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
        return !reference.Awake;
    }

    private void RaiseEvents(ContactChanges changes)
    {
        foreach (ContactPair pair in changes.Ended)
        {
            if (pair.IsTrigger)
            {
                TriggerExited?.Invoke(pair.First, pair.Second);
            }
            else
            {
                ContactEnded?.Invoke(pair.First, pair.Second);
            }
        }

        foreach (ContactPair pair in changes.Began)
        {
            if (pair.IsTrigger)
            {
                TriggerEntered?.Invoke(pair.First, pair.Second);
            }
            else
            {
                ContactBegan?.Invoke(pair.First, pair.Second);
            }
        }
    }

    private PhysicsBody RequireBody(Entity entity)
    {
        if (!_registry.TryGet(entity, out PhysicsBody body))
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has no physics body; give it a transform and a collider, then call Sync or Step.");
        }

        return body;
    }

    private BodyReference RequireDynamicBody(Entity entity)
    {
        PhysicsBody body = RequireBody(entity);
        if (body.Kind != BodyKind.Dynamic)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} is {body.Kind}; only dynamic bodies take velocity.");
        }

        return _simulation.Bodies.GetBodyReference(body.BodyHandle);
    }

    private static NumericsVector3 RequireFiniteVector(string name, Vector3 value)
    {
        bool isFinite = double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);
        if (!isFinite)
        {
            throw new ArgumentException($"{name} must be finite.", name);
        }

        return PoseMath.ToNumerics(value);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }
}
