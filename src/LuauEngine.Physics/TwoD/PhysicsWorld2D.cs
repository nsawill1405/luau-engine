using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// deterministic 2D physics on the world XY plane over the entities of an EcsWorld; mirrors PhysicsWorld.
// v1 limits: colliders are axis-aligned (transform rotation is ignored), bodies never rotate, and there is no
// continuous collision, so keep maxSpeed * stepSeconds below half the thinnest collider or bodies can tunnel
public sealed class PhysicsWorld2D
{
    private readonly PhysicsSettings2D _settings;
    private readonly Body2DStore _store = new();
    private readonly Body2DSynchronizer _synchronizer;
    private readonly Transform2DBridge _transformBridge;
    private readonly Substep2D _substep;
    private readonly Queries2D _queries;
    private readonly ContactEventTracker _eventTracker = new();

    public PhysicsWorld2D()
        : this(PhysicsSettings2D.Default)
    {
    }

    public PhysicsWorld2D(PhysicsSettings2D settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();

        _settings = settings;
        _synchronizer = new Body2DSynchronizer(_store);
        _transformBridge = new Transform2DBridge(_store);
        _substep = new Substep2D(_store, Vec2.From(settings.Gravity), settings.VelocityIterations);
        _queries = new Queries2D(_store);
    }

    public event Action<Entity, Entity>? ContactBegan;

    public event Action<Entity, Entity>? ContactEnded;

    public event Action<Entity, Entity>? TriggerEntered;

    public event Action<Entity, Entity>? TriggerExited;

    // entities matching this predicate are always kinematic, whatever their rigidbody says
    public Func<Entity, bool>? KinematicOverride
    {
        get => _synchronizer.KinematicOverride;
        set => _synchronizer.KinematicOverride = value;
    }

    public void Sync(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _synchronizer.Sync(world);
    }

    public void Step(EcsWorld world, double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), "Physics step must be positive and finite.");
        }

        _synchronizer.Sync(world);
        _transformBridge.PushTransforms(world, deltaSeconds);

        HashSet<ContactPair> touching = new();
        double substepSeconds = deltaSeconds / _settings.SubstepCount;
        for (int substep = 0; substep < _settings.SubstepCount; substep++)
        {
            _substep.Run(substepSeconds, touching);
        }

        _transformBridge.PullTransforms(world);

        // nothing sleeps in 2D, so no pair is carried over without being seen this step
        ContactChanges changes = _eventTracker.Advance(touching, _ => false);
        RaiseEvents(changes);
    }

    // true once Sync has created a body for the entity
    public bool HasBody(Entity entity)
    {
        return _store.TryGet(entity, out _);
    }

    public Vector2 GetLinearVelocity(Entity entity)
    {
        Body2D body = RequireBody(entity);
        if (body.Kind == BodyKind.Static)
        {
            throw new InvalidOperationException($"Entity {entity.Id} is static and has no velocity.");
        }

        return body.Velocity.ToEngine();
    }

    public void SetLinearVelocity(Entity entity, Vector2 velocity)
    {
        Vec2 linear = RequireFinite(nameof(velocity), velocity);
        Body2D body = RequireDynamicBody(entity);
        body.Velocity = linear;
    }

    public void ApplyImpulse(Entity entity, Vector2 impulse)
    {
        Vec2 linearImpulse = RequireFinite(nameof(impulse), impulse);
        Body2D body = RequireDynamicBody(entity);
        body.Velocity += linearImpulse * body.Definition.InverseMass;
    }

    public bool Raycast(Vector2 origin, Vector2 direction, double maxDistance, uint layerMask, out RaycastHit2D hit)
    {
        Vec2 rayOrigin = RequireFinite(nameof(origin), origin);
        Vec2 rayDirection = RequireFinite(nameof(direction), direction);
        if (rayDirection.LengthSquared <= 0.0)
        {
            throw new ArgumentException("Raycast direction cannot be zero.", nameof(direction));
        }

        if (!double.IsFinite(maxDistance) || maxDistance <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDistance), "Raycast distance must be positive and finite.");
        }

        Vec2 unitDirection = rayDirection / rayDirection.Length;
        return _queries.Raycast(rayOrigin, unitDirection, maxDistance, layerMask, out hit);
    }

    // entities in id order whose collider overlaps the box; triggers are skipped unless includeTriggers is set
    public IReadOnlyList<Entity> OverlapBox(Vector2 center, Vector2 size, uint layerMask, bool includeTriggers = false)
    {
        Vec2 boxCenter = RequireFinite(nameof(center), center);
        Vec2 boxSize = RequireFinite(nameof(size), size);
        if (boxSize.X <= 0.0 || boxSize.Y <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "Overlap box size must be positive.");
        }

        Shape2D shape = Shape2D.Box(boxSize * 0.5);
        return _queries.Overlap(shape, boxCenter, layerMask, includeTriggers);
    }

    public IReadOnlyList<Entity> OverlapCircle(
        Vector2 center,
        double radius,
        uint layerMask,
        bool includeTriggers = false)
    {
        Vec2 circleCenter = RequireFinite(nameof(center), center);
        if (!double.IsFinite(radius) || radius <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "Overlap circle radius must be positive and finite.");
        }

        Shape2D shape = Shape2D.Circle(radius);
        return _queries.Overlap(shape, circleCenter, layerMask, includeTriggers);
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

    private Body2D RequireBody(Entity entity)
    {
        if (!_store.TryGet(entity, out Body2D body))
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has no 2D physics body; " +
                "give it a transform and a 2D collider, then call Sync or Step.");
        }

        return body;
    }

    private Body2D RequireDynamicBody(Entity entity)
    {
        Body2D body = RequireBody(entity);
        if (!body.IsDynamic)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} is {body.Kind}; only dynamic bodies take velocity.");
        }

        return body;
    }

    private static Vec2 RequireFinite(string name, Vector2 value)
    {
        bool isFinite = double.IsFinite(value.X) && double.IsFinite(value.Y);
        if (!isFinite)
        {
            throw new ArgumentException($"{name} must be finite.", name);
        }

        return Vec2.From(value);
    }
}
