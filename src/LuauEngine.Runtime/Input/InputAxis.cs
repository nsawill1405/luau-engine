namespace LuauEngine.Runtime;

// a named 2D axis such as "move"; each direction lists the bindings that push it that way
public sealed class InputAxis
{
    public InputAxis(
        string name,
        IReadOnlyList<InputBinding> negativeX,
        IReadOnlyList<InputBinding> positiveX,
        IReadOnlyList<InputBinding> negativeY,
        IReadOnlyList<InputBinding> positiveY)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(negativeX);
        ArgumentNullException.ThrowIfNull(positiveX);
        ArgumentNullException.ThrowIfNull(negativeY);
        ArgumentNullException.ThrowIfNull(positiveY);

        Name = name;
        NegativeX = negativeX.ToArray();
        PositiveX = positiveX.ToArray();
        NegativeY = negativeY.ToArray();
        PositiveY = positiveY.ToArray();
    }

    public string Name { get; }

    public IReadOnlyList<InputBinding> NegativeX { get; }

    public IReadOnlyList<InputBinding> PositiveX { get; }

    public IReadOnlyList<InputBinding> NegativeY { get; }

    public IReadOnlyList<InputBinding> PositiveY { get; }
}
