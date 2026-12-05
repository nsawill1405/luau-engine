namespace LuauEngine.Physics.TwoD;

// ray tests against boxes and circles; direction must be unit length so distances are in world units.
// a ray that starts inside a shape hits it at distance zero with the normal facing back along the ray
internal static class Ray2D
{
    public static bool TryHit(
        Shape2D shape,
        Vec2 center,
        Vec2 origin,
        Vec2 direction,
        out double distance,
        out Vec2 normal)
    {
        if (shape.Kind == Shape2DKind.Circle)
        {
            return TryHitCircle(center, shape.Radius, origin, direction, out distance, out normal);
        }

        return TryHitBox(center, shape.HalfExtents, origin, direction, out distance, out normal);
    }

    private static bool TryHitCircle(
        Vec2 center,
        double radius,
        Vec2 origin,
        Vec2 direction,
        out double distance,
        out Vec2 normal)
    {
        Vec2 centerToOrigin = origin - center;
        double startOffset = centerToOrigin.LengthSquared - (radius * radius);
        if (startOffset <= 0.0)
        {
            distance = 0.0;
            normal = -direction;
            return true;
        }

        double alongRay = Vec2.Dot(centerToOrigin, direction);
        double discriminant = (alongRay * alongRay) - startOffset;
        bool isMovingAway = alongRay > 0.0;
        if (isMovingAway || discriminant < 0.0)
        {
            distance = 0.0;
            normal = Vec2.Zero;
            return false;
        }

        distance = -alongRay - Math.Sqrt(discriminant);
        Vec2 point = origin + (direction * distance);
        normal = (point - center) / radius;
        return true;
    }

    // slab test: the ray is inside the box between the latest entry and the earliest exit over both axes
    private static bool TryHitBox(
        Vec2 center,
        Vec2 half,
        Vec2 origin,
        Vec2 direction,
        out double distance,
        out Vec2 normal)
    {
        Vec2 min = center - half;
        Vec2 max = center + half;
        bool isInsideX = origin.X >= min.X && origin.X <= max.X;
        bool isInsideY = origin.Y >= min.Y && origin.Y <= max.Y;
        if (isInsideX && isInsideY)
        {
            distance = 0.0;
            normal = -direction;
            return true;
        }

        distance = 0.0;
        normal = Vec2.Zero;
        if (!TryGetSlab(origin.X, direction.X, min.X, max.X, out double entryX, out double exitX))
        {
            return false;
        }

        if (!TryGetSlab(origin.Y, direction.Y, min.Y, max.Y, out double entryY, out double exitY))
        {
            return false;
        }

        double entry = Math.Max(entryX, entryY);
        double exit = Math.Min(exitX, exitY);
        if (entry > exit || entry < 0.0)
        {
            return false;
        }

        distance = entry;
        if (entryX > entryY)
        {
            normal = new Vec2(-Math.Sign(direction.X), 0.0);
        }
        else
        {
            normal = new Vec2(0.0, -Math.Sign(direction.Y));
        }

        return true;
    }

    private static bool TryGetSlab(
        double origin,
        double direction,
        double min,
        double max,
        out double entry,
        out double exit)
    {
        if (direction == 0.0)
        {
            entry = double.NegativeInfinity;
            exit = double.PositiveInfinity;
            bool isWithinSlab = origin >= min && origin <= max;
            return isWithinSlab;
        }

        double toMin = (min - origin) / direction;
        double toMax = (max - origin) / direction;
        entry = Math.Min(toMin, toMax);
        exit = Math.Max(toMin, toMax);
        return true;
    }
}
