namespace LuauEngine.Scene;

public readonly record struct Vector2(double X, double Y)
{
    public static readonly Vector2 Zero = new(0.0, 0.0);

    public static readonly Vector2 One = new(1.0, 1.0);
}
