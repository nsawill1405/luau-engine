namespace LuauEngine.Physics.TwoD;

// one semi-implicit Euler substep: forces, contacts, velocity solve, position integration, overlap correction
internal sealed class Substep2D
{
    private readonly Body2DStore _store;
    private readonly Vec2 _gravity;
    private readonly int _velocityIterations;
    private readonly ContactImpulseCache _impulseCache = new();

    public Substep2D(Body2DStore store, Vec2 gravity, int velocityIterations)
    {
        _store = store;
        _gravity = gravity;
        _velocityIterations = velocityIterations;
    }

    public void Run(double seconds, HashSet<ContactPair> touching)
    {
        IntegrateForces(seconds);
        List<Contact2D> contacts = FindContacts(touching);
        ContactSolver2D.Prepare(contacts, _impulseCache);
        ContactSolver2D.SolveVelocities(contacts, _velocityIterations);
        _impulseCache.Store(contacts);
        IntegratePositions(seconds);
        ContactSolver2D.CorrectPositions(contacts);
    }

    private void IntegrateForces(double seconds)
    {
        foreach (Body2D body in _store.Bodies)
        {
            if (!body.IsDynamic)
            {
                continue;
            }

            Vec2 gravityChange = _gravity * (body.Definition.GravityScale * seconds);
            double keptFraction = Math.Pow(1.0 - body.Definition.LinearDamping, seconds);
            body.Velocity = (body.Velocity * keptFraction) + gravityChange;
        }
    }

    // every overlapping pair is reported as touching; only pairs without a trigger become solver contacts
    private List<Contact2D> FindContacts(HashSet<ContactPair> touching)
    {
        List<Contact2D> contacts = new();
        foreach ((Body2D first, Body2D second) in BroadPhase2D.FindPairs(_store.Bodies))
        {
            if (!PairFilter2D.CanInteract(first, second))
            {
                continue;
            }

            bool isTouching = Collision2D.TryCollide(
                first.Definition.Shape,
                first.Center,
                second.Definition.Shape,
                second.Center,
                out Manifold2D manifold);
            if (!isTouching)
            {
                continue;
            }

            bool isTrigger = first.Definition.IsTrigger || second.Definition.IsTrigger;
            touching.Add(ContactPair.Create(first.Entity, second.Entity, isTrigger));
            if (isTrigger)
            {
                continue;
            }

            double friction = ContactSolver2D.CombineFriction(first.Definition.Friction, second.Definition.Friction);
            double bounciness = ContactSolver2D.CombineBounciness(
                first.Definition.Bounciness,
                second.Definition.Bounciness);
            contacts.Add(new Contact2D(first, second, manifold.Normal, friction, bounciness));
        }

        return contacts;
    }

    private void IntegratePositions(double seconds)
    {
        foreach (Body2D body in _store.Bodies)
        {
            if (body.Kind == BodyKind.Static)
            {
                continue;
            }

            body.Position += body.Velocity * seconds;
        }
    }
}
