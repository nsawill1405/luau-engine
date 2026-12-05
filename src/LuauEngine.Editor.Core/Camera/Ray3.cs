using System.Numerics;

namespace LuauEngine.Editor.Core.Camera;

// a world-space picking ray: an origin on the near plane and a unit direction
public readonly record struct Ray3(Vector3 Origin, Vector3 Direction)
{
    // distance along the ray to a sphere, or null when it misses or starts inside it going away
    public double? HitSphere(Vector3 center, double radius)
    {
        Vector3 toCenter = center - Origin;
        double along = Vector3.Dot(toCenter, Direction);
        double closestSquared = toCenter.LengthSquared() - along * along;
        double radiusSquared = radius * radius;
        if (closestSquared > radiusSquared)
        {
            return null;
        }

        double backout = Math.Sqrt(radiusSquared - closestSquared);
        double hit = along - backout;
        return hit >= 0.0 ? hit : null;
    }

    // distance along the ray to the horizontal plane at planeY, or null when parallel or behind
    public double? HitHorizontalPlane(double planeY)
    {
        if (Math.Abs(Direction.Y) < 1e-6)
        {
            return null;
        }

        double distance = (planeY - Origin.Y) / Direction.Y;
        return distance > 0.0 ? distance : null;
    }

    // transforms the ray into a local frame and tests it against the unit cube centred there
    public double? HitUnitBox(System.Numerics.Matrix4x4 inverseWorld)
    {
        Vector3 localOrigin = Vector3.Transform(Origin, inverseWorld);
        Vector3 localDirection = Vector3.TransformNormal(Direction, inverseWorld);
        double nearest = double.NegativeInfinity;
        double farthest = double.PositiveInfinity;
        for (int axis = 0; axis < 3; axis += 1)
        {
            double origin = localOrigin[axis];
            double direction = localDirection[axis];
            if (Math.Abs(direction) < 1e-9)
            {
                if (origin < -0.5 || origin > 0.5)
                {
                    return null;
                }

                continue;
            }

            double entry = (-0.5 - origin) / direction;
            double exit = (0.5 - origin) / direction;
            if (entry > exit)
            {
                (entry, exit) = (exit, entry);
            }

            nearest = Math.Max(nearest, entry);
            farthest = Math.Min(farthest, exit);
            if (nearest > farthest)
            {
                return null;
            }
        }

        // rescale the local distance back into world units; direction length carries the world scale
        double scale = localDirection.Length();
        double worldHit = farthest >= 0.0 ? Math.Max(nearest, 0.0) : double.NaN;
        return double.IsNaN(worldHit) ? null : worldHit / Math.Max(scale, 1e-9);
    }

    public Vector3 At(double distance)
    {
        return Origin + Direction * (float)distance;
    }
}
