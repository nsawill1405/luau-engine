namespace LuauEngine.Physics.TwoD;

internal readonly record struct Aabb2D(Vec2 Min, Vec2 Max)
{
    public bool Overlaps(Aabb2D other)
    {
        bool overlapsX = Min.X <= other.Max.X && other.Min.X <= Max.X;
        bool overlapsY = Min.Y <= other.Max.Y && other.Min.Y <= Max.Y;
        return overlapsX && overlapsY;
    }
}
