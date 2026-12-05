namespace LuauEngine.Physics.TwoD;

// overlap tests between axis-aligned boxes and circles; a touch with zero depth is not a contact
internal static class Collision2D
{
    public static bool TryCollide(
        Shape2D first,
        Vec2 firstCenter,
        Shape2D second,
        Vec2 secondCenter,
        out Manifold2D manifold)
    {
        bool isFirstBox = first.Kind == Shape2DKind.Box;
        bool isSecondBox = second.Kind == Shape2DKind.Box;
        if (isFirstBox && isSecondBox)
        {
            return BoxBox(firstCenter, first.HalfExtents, secondCenter, second.HalfExtents, out manifold);
        }

        if (!isFirstBox && !isSecondBox)
        {
            return CircleCircle(firstCenter, first.Radius, secondCenter, second.Radius, out manifold);
        }

        if (!isFirstBox)
        {
            return CircleBox(firstCenter, first.Radius, secondCenter, second.HalfExtents, out manifold);
        }

        bool isTouching = CircleBox(
            secondCenter,
            second.Radius,
            firstCenter,
            first.HalfExtents,
            out Manifold2D flipped);
        manifold = flipped with { Normal = -flipped.Normal };
        return isTouching;
    }

    public static bool BoxBox(
        Vec2 firstCenter,
        Vec2 firstHalf,
        Vec2 secondCenter,
        Vec2 secondHalf,
        out Manifold2D manifold)
    {
        Vec2 delta = secondCenter - firstCenter;
        double overlapX = firstHalf.X + secondHalf.X - Math.Abs(delta.X);
        double overlapY = firstHalf.Y + secondHalf.Y - Math.Abs(delta.Y);
        if (overlapX <= 0.0 || overlapY <= 0.0)
        {
            manifold = default;
            return false;
        }

        Vec2 overlapMin = new(
            Math.Max(firstCenter.X - firstHalf.X, secondCenter.X - secondHalf.X),
            Math.Max(firstCenter.Y - firstHalf.Y, secondCenter.Y - secondHalf.Y));
        Vec2 overlapMax = new(
            Math.Min(firstCenter.X + firstHalf.X, secondCenter.X + secondHalf.X),
            Math.Min(firstCenter.Y + firstHalf.Y, secondCenter.Y + secondHalf.Y));
        Vec2 point = (overlapMin + overlapMax) * 0.5;

        // ties resolve vertically so a box landing exactly on a corner rests instead of sliding off
        if (overlapX < overlapY)
        {
            Vec2 normalX = new(SignOrPositive(delta.X), 0.0);
            manifold = new Manifold2D(normalX, overlapX, point);
            return true;
        }

        Vec2 normalY = new(0.0, SignOrPositive(delta.Y));
        manifold = new Manifold2D(normalY, overlapY, point);
        return true;
    }

    public static bool CircleCircle(
        Vec2 firstCenter,
        double firstRadius,
        Vec2 secondCenter,
        double secondRadius,
        out Manifold2D manifold)
    {
        Vec2 delta = secondCenter - firstCenter;
        double radiusSum = firstRadius + secondRadius;
        double distanceSquared = delta.LengthSquared;
        if (distanceSquared >= radiusSum * radiusSum)
        {
            manifold = default;
            return false;
        }

        double distance = Math.Sqrt(distanceSquared);
        Vec2 normal = new(0.0, 1.0);
        if (distance > 0.0)
        {
            normal = delta / distance;
        }

        Vec2 point = firstCenter + (normal * firstRadius);
        manifold = new Manifold2D(normal, radiusSum - distance, point);
        return true;
    }

    public static bool CircleBox(
        Vec2 circleCenter,
        double radius,
        Vec2 boxCenter,
        Vec2 boxHalf,
        out Manifold2D manifold)
    {
        Vec2 local = circleCenter - boxCenter;
        Vec2 clamped = new(
            Math.Clamp(local.X, -boxHalf.X, boxHalf.X),
            Math.Clamp(local.Y, -boxHalf.Y, boxHalf.Y));
        bool isCenterInside = clamped == local;
        if (isCenterInside)
        {
            return CircleCenterInsideBox(local, radius, boxCenter, boxHalf, out manifold);
        }

        Vec2 boxToCircle = local - clamped;
        double distanceSquared = boxToCircle.LengthSquared;
        if (distanceSquared >= radius * radius)
        {
            manifold = default;
            return false;
        }

        double distance = Math.Sqrt(distanceSquared);
        Vec2 circleToBox = -(boxToCircle / distance);
        Vec2 point = boxCenter + clamped;
        manifold = new Manifold2D(circleToBox, radius - distance, point);
        return true;
    }

    // the circle is pushed out through the nearest box face
    private static bool CircleCenterInsideBox(
        Vec2 local,
        double radius,
        Vec2 boxCenter,
        Vec2 boxHalf,
        out Manifold2D manifold)
    {
        double distanceToSideX = boxHalf.X - Math.Abs(local.X);
        double distanceToSideY = boxHalf.Y - Math.Abs(local.Y);
        Vec2 point = boxCenter + local;
        if (distanceToSideX < distanceToSideY)
        {
            Vec2 circleToBoxX = new(-SignOrPositive(local.X), 0.0);
            manifold = new Manifold2D(circleToBoxX, radius + distanceToSideX, point);
            return true;
        }

        Vec2 circleToBoxY = new(0.0, -SignOrPositive(local.Y));
        manifold = new Manifold2D(circleToBoxY, radius + distanceToSideY, point);
        return true;
    }

    private static double SignOrPositive(double value)
    {
        if (value < 0.0)
        {
            return -1.0;
        }

        return 1.0;
    }
}
