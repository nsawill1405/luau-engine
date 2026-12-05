namespace LuauEngine.Runtime;

// a named button-like action such as "jump"; any of its bindings triggers it
public sealed class InputAction
{
    public InputAction(string name, IReadOnlyList<InputBinding> bindings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(bindings);
        if (bindings.Count == 0)
        {
            throw new ArgumentException("Input action '" + name + "' needs at least one binding.", nameof(bindings));
        }

        Name = name;
        Bindings = bindings.ToArray();
    }

    public string Name { get; }

    public IReadOnlyList<InputBinding> Bindings { get; }
}
