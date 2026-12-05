namespace LuauEngine.Scene;

public readonly record struct Vector3(double X, double Y, double Z)
{
    public static readonly Vector3 Zero = new(0.0, 0.0, 0.0);

    public static readonly Vector3 One = new(1.0, 1.0, 1.0);
}
