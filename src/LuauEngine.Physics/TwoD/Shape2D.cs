namespace LuauEngine.Physics.TwoD;

// sizes are already multiplied by the transform scale; HalfExtents is unused for circles and Radius for boxes
internal readonly record struct Shape2D(Shape2DKind Kind, Vec2 HalfExtents, double Radius)
{
    public static Shape2D Box(Vec2 halfExtents)
    {
        return new Shape2D(Shape2DKind.Box, halfExtents, 0.0);
    }

    public static Shape2D Circle(double radius)
    {
        return new Shape2D(Shape2DKind.Circle, Vec2.Zero, radius);
    }

    public Aabb2D BoundsAt(Vec2 center)
    {
        if (Kind == Shape2DKind.Circle)
        {
            Vec2 radiusExtents = new(Radius, Radius);
            return new Aabb2D(center - radiusExtents, center + radiusExtents);
        }

        return new Aabb2D(center - HalfExtents, center + HalfExtents);
    }
}
