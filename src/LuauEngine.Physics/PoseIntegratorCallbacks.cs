using System.Numerics;
using BepuPhysics;
using BepuUtilities;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

// applies gravity and damping per body, since UseGravity and damping come from each rigidbody
internal struct PoseIntegratorCallbacks : IPoseIntegratorCallbacks
{
    private readonly BodyRegistry _registry;
    private readonly NumericsVector3 _gravity;
    private Simulation? _simulation;

    public PoseIntegratorCallbacks(BodyRegistry registry, NumericsVector3 gravity)
    {
        _registry = registry;
        _gravity = gravity;
        _simulation = null;
    }

    public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;

    public readonly bool AllowSubstepsForUnconstrainedBodies => false;

    public readonly bool IntegrateVelocityForKinematics => false;

    public void Initialize(Simulation simulation)
    {
        _simulation = simulation;
    }

    public readonly void PrepareForIntegration(float dt)
    {
    }

    public readonly void IntegrateVelocity(
        Vector<int> bodyIndices,
        Vector3Wide position,
        QuaternionWide orientation,
        BodyInertiaWide localInertia,
        Vector<int> integrationMask,
        int workerIndex,
        Vector<float> dt,
        ref BodyVelocityWide velocity)
    {
        Simulation simulation = _simulation
            ?? throw new InvalidOperationException("Pose integrator was used before Bepu initialized it.");

        int laneCount = Vector<float>.Count;
        Span<float> gravityTime = stackalloc float[laneCount];
        Span<float> linearKeep = stackalloc float[laneCount];
        Span<float> angularKeep = stackalloc float[laneCount];
        for (int lane = 0; lane < laneCount; lane++)
        {
            gravityTime[lane] = 0.0f;
            linearKeep[lane] = 1.0f;
            angularKeep[lane] = 1.0f;
            if (integrationMask[lane] == 0)
            {
                continue;
            }

            BodyHandle handle = simulation.Bodies.ActiveSet.IndexToHandle[bodyIndices[lane]];
            BodyMotion motion = _registry.GetMotion(handle.Value);
            float laneDt = dt[lane];
            if (motion.UseGravity)
            {
                gravityTime[lane] = laneDt;
            }

            linearKeep[lane] = MathF.Pow(1.0f - motion.LinearDamping, laneDt);
            angularKeep[lane] = MathF.Pow(1.0f - motion.AngularDamping, laneDt);
        }

        Vector3Wide gravityWide = Vector3Wide.Broadcast(_gravity);
        Vector3Wide gravityStep = gravityWide * new Vector<float>(gravityTime);
        Vector3Wide dampedLinear = velocity.Linear * new Vector<float>(linearKeep);
        velocity.Linear = dampedLinear + gravityStep;
        velocity.Angular = velocity.Angular * new Vector<float>(angularKeep);
    }
}
