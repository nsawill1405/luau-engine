using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// double precision math vector for the 2D solver; the scene Vector2 stays a plain data record
internal readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0.0, 0.0);

    public double LengthSquared => (X * X) + (Y * Y);

    public double Length => Math.Sqrt(LengthSquared);

    // the tangent used for friction, a quarter turn counter-clockwise from this vector
    public Vec2 Perpendicular => new(-Y, X);

    public static Vec2 operator +(Vec2 left, Vec2 right)
    {
        return new Vec2(left.X + right.X, left.Y + right.Y);
    }

    public static Vec2 operator -(Vec2 left, Vec2 right)
    {
        return new Vec2(left.X - right.X, left.Y - right.Y);
    }

    public static Vec2 operator -(Vec2 value)
    {
        return new Vec2(-value.X, -value.Y);
    }

    public static Vec2 operator *(Vec2 value, double scale)
    {
        return new Vec2(value.X * scale, value.Y * scale);
    }

    public static Vec2 operator /(Vec2 value, double divisor)
    {
        return new Vec2(value.X / divisor, value.Y / divisor);
    }

    public static double Dot(Vec2 left, Vec2 right)
    {
        return (left.X * right.X) + (left.Y * right.Y);
    }

    public static Vec2 From(Vector2 value)
    {
        return new Vec2(value.X, value.Y);
    }

    public static Vec2 FromXY(Vector3 value)
    {
        return new Vec2(value.X, value.Y);
    }

    public Vector2 ToEngine()
    {
        return new Vector2(X, Y);
    }
}
