using System.Runtime.CompilerServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

internal struct NarrowPhaseCallbacks : INarrowPhaseCallbacks
{
    private const float FrictionCoefficient = 1.0f;
    private const float MaximumRecoveryVelocity = 2.0f;
    private const float ContactSpringFrequency = 30.0f;
    private const float ContactSpringDampingRatio = 1.0f;

    // contacts this far apart still count as touching so resting contacts do not flicker
    private const float TouchingDepth = -0.001f;

    private readonly BodyRegistry _registry;
    private readonly ContactCollector _collector;

    public NarrowPhaseCallbacks(BodyRegistry registry, ContactCollector collector)
    {
        _registry = registry;
        _collector = collector;
    }

    public void Initialize(Simulation simulation)
    {
    }

    public bool AllowContactGeneration(
        int workerIndex,
        CollidableReference a,
        CollidableReference b,
        ref float speculativeMargin)
    {
        CollidableInfo infoA = _registry.GetCollidable(a);
        CollidableInfo infoB = _registry.GetCollidable(b);
        if (!infoA.CanInteractWith(infoB))
        {
            return false;
        }

        bool involvesTrigger = infoA.IsTrigger || infoB.IsTrigger;
        bool involvesDynamic = a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;
        return involvesTrigger || involvesDynamic;
    }

    public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB)
    {
        return true;
    }

    public bool ConfigureContactManifold<TManifold>(
        int workerIndex,
        CollidablePair pair,
        ref TManifold manifold,
        out PairMaterialProperties pairMaterial)
        where TManifold : unmanaged, IContactManifold<TManifold>
    {
        SpringSettings contactSpring = new(ContactSpringFrequency, ContactSpringDampingRatio);
        pairMaterial = new PairMaterialProperties(FrictionCoefficient, MaximumRecoveryVelocity, contactSpring);

        CollidableInfo infoA = _registry.GetCollidable(pair.A);
        CollidableInfo infoB = _registry.GetCollidable(pair.B);
        bool isTrigger = infoA.IsTrigger || infoB.IsTrigger;
        if (IsTouching(ref manifold))
        {
            ContactPair contactPair = ContactPair.Create(infoA.Entity, infoB.Entity, isTrigger);
            _collector.Record(contactPair);
        }

        bool createsConstraint = !isTrigger;
        return createsConstraint;
    }

    public bool ConfigureContactManifold(
        int workerIndex,
        CollidablePair pair,
        int childIndexA,
        int childIndexB,
        ref ConvexContactManifold manifold)
    {
        return true;
    }

    public void Dispose()
    {
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsTouching<TManifold>(ref TManifold manifold)
        where TManifold : unmanaged, IContactManifold<TManifold>
    {
        for (int contactIndex = 0; contactIndex < manifold.Count; contactIndex++)
        {
            manifold.GetContact(
                contactIndex,
                out NumericsVector3 _,
                out NumericsVector3 _,
                out float depth,
                out int _);
            if (depth >= TouchingDepth)
            {
                return true;
            }
        }

        return false;
    }
}
