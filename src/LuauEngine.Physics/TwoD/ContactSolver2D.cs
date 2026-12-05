namespace LuauEngine.Physics.TwoD;

// sequential impulses with Coulomb friction, then Baumgarte-style position correction; bodies do not rotate
internal static class ContactSolver2D
{
    // approach speeds below this do not bounce, so resting contacts stay still instead of jittering
    public const double RestitutionSpeedThreshold = 1.0;

    // overlap allowed to stay, so resting contacts keep touching from step to step
    public const double PenetrationSlop = 0.01;

    // fraction of the remaining overlap removed per substep; less than 1 avoids overshooting
    public const double CorrectionPercent = 0.8;

    // friction = sqrt(a * b) keeps an ice collider slippery against anything; bounciness = max(a, b) lets a
    // bouncy ball bounce on a dull floor
    public static double CombineFriction(double first, double second)
    {
        return Math.Sqrt(first * second);
    }

    public static double CombineBounciness(double first, double second)
    {
        return Math.Max(first, second);
    }

    // the bounce target uses the approach speed before warm starting changes the velocities
    public static void Prepare(List<Contact2D> contacts, ContactImpulseCache cache)
    {
        foreach (Contact2D contact in contacts)
        {
            contact.InverseMassSum = contact.First.Definition.InverseMass + contact.Second.Definition.InverseMass;
            double approachSpeed = NormalSpeed(contact);
            contact.TargetNormalSpeed = 0.0;
            if (approachSpeed < -RestitutionSpeedThreshold)
            {
                contact.TargetNormalSpeed = -contact.Bounciness * approachSpeed;
            }
        }

        foreach (Contact2D contact in contacts)
        {
            cache.WarmStart(contact);
            Vec2 tangent = contact.Normal.Perpendicular;
            Vec2 warmImpulse = (contact.Normal * contact.NormalImpulse) + (tangent * contact.TangentImpulse);
            ApplyImpulse(contact, warmImpulse);
        }
    }

    public static void SolveVelocities(List<Contact2D> contacts, int iterations)
    {
        for (int iteration = 0; iteration < iterations; iteration++)
        {
            foreach (Contact2D contact in contacts)
            {
                SolveNormal(contact);
                SolveFriction(contact);
            }
        }
    }

    public static void CorrectPositions(List<Contact2D> contacts)
    {
        foreach (Contact2D contact in contacts)
        {
            Body2D first = contact.First;
            Body2D second = contact.Second;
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

            double excessPenetration = manifold.Penetration - PenetrationSlop;
            if (excessPenetration <= 0.0)
            {
                continue;
            }

            double correctionPerMass = excessPenetration * CorrectionPercent / contact.InverseMassSum;
            Vec2 correction = manifold.Normal * correctionPerMass;
            first.Position -= correction * first.Definition.InverseMass;
            second.Position += correction * second.Definition.InverseMass;
        }
    }

    private static void SolveNormal(Contact2D contact)
    {
        double normalSpeed = NormalSpeed(contact);
        double impulseChange = (contact.TargetNormalSpeed - normalSpeed) / contact.InverseMassSum;
        double previousImpulse = contact.NormalImpulse;
        contact.NormalImpulse = Math.Max(previousImpulse + impulseChange, 0.0);
        double appliedImpulse = contact.NormalImpulse - previousImpulse;
        ApplyImpulse(contact, contact.Normal * appliedImpulse);
    }

    private static void SolveFriction(Contact2D contact)
    {
        Vec2 tangent = contact.Normal.Perpendicular;
        Vec2 relativeVelocity = contact.Second.Velocity - contact.First.Velocity;
        double tangentSpeed = Vec2.Dot(relativeVelocity, tangent);
        double impulseChange = -tangentSpeed / contact.InverseMassSum;
        double maximumImpulse = contact.Friction * contact.NormalImpulse;
        double previousImpulse = contact.TangentImpulse;
        contact.TangentImpulse = Math.Clamp(previousImpulse + impulseChange, -maximumImpulse, maximumImpulse);
        double appliedImpulse = contact.TangentImpulse - previousImpulse;
        ApplyImpulse(contact, tangent * appliedImpulse);
    }

    private static double NormalSpeed(Contact2D contact)
    {
        Vec2 relativeVelocity = contact.Second.Velocity - contact.First.Velocity;
        return Vec2.Dot(relativeVelocity, contact.Normal);
    }

    private static void ApplyImpulse(Contact2D contact, Vec2 impulse)
    {
        Body2D first = contact.First;
        Body2D second = contact.Second;
        first.Velocity -= impulse * first.Definition.InverseMass;
        second.Velocity += impulse * second.Definition.InverseMass;
    }
}
