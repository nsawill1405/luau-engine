using System.Numerics;

namespace LuauEngine.Runtime;

// named actions and axes over raw input; immutable once built so one map can be shared.
// the constructor takes plain lists so a future input map file can feed it directly.
public sealed class InputMap
{
    private readonly Dictionary<string, InputAction> _actions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, InputAxis> _axes = new(StringComparer.Ordinal);
    private readonly List<InputAction> _actionList = new();
    private readonly List<InputAxis> _axisList = new();

    public InputMap(IEnumerable<InputAction> actions, IEnumerable<InputAxis> axes)
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(axes);
        foreach (InputAction action in actions)
        {
            if (!_actions.TryAdd(action.Name, action))
            {
                throw new ArgumentException("Input action '" + action.Name + "' is defined twice.", nameof(actions));
            }

            _actionList.Add(action);
        }

        foreach (InputAxis axis in axes)
        {
            if (!_axes.TryAdd(axis.Name, axis))
            {
                throw new ArgumentException("Input axis '" + axis.Name + "' is defined twice.", nameof(axes));
            }

            _axisList.Add(axis);
        }
    }

    public static InputMap Default { get; } = DefaultInputMap.Create();

    public IReadOnlyCollection<string> ActionNames => _actions.Keys;

    public IReadOnlyCollection<string> AxisNames => _axes.Keys;

    public IReadOnlyList<InputAction> Actions => _actionList;

    public IReadOnlyList<InputAxis> Axes => _axisList;

    public bool ActionDown(InputState input, string actionName)
    {
        ArgumentNullException.ThrowIfNull(input);
        InputAction action = RequireAction(actionName);
        foreach (InputBinding binding in action.Bindings)
        {
            if (binding.IsDown(input))
            {
                return true;
            }
        }

        return false;
    }

    public bool ActionPressed(InputState input, string actionName)
    {
        ArgumentNullException.ThrowIfNull(input);
        InputAction action = RequireAction(actionName);
        foreach (InputBinding binding in action.Bindings)
        {
            if (binding.WasPressed(input))
            {
                return true;
            }
        }

        return false;
    }

    public bool ActionReleased(InputState input, string actionName)
    {
        ArgumentNullException.ThrowIfNull(input);
        InputAction action = RequireAction(actionName);
        foreach (InputBinding binding in action.Bindings)
        {
            if (binding.WasReleased(input))
            {
                return true;
            }
        }

        return false;
    }

    // use this from FixedUpdate; ActionPressed only lasts one rendered frame, which may have no fixed step
    public bool ActionPressedSinceLastFixedStep(InputState input, string actionName)
    {
        ArgumentNullException.ThrowIfNull(input);
        InputAction action = RequireAction(actionName);
        foreach (InputBinding binding in action.Bindings)
        {
            if (binding.WasPressedSinceLastFixedStep(input))
            {
                return true;
            }
        }

        return false;
    }

    public bool ActionReleasedSinceLastFixedStep(InputState input, string actionName)
    {
        ArgumentNullException.ThrowIfNull(input);
        InputAction action = RequireAction(actionName);
        foreach (InputBinding binding in action.Bindings)
        {
            if (binding.WasReleasedSinceLastFixedStep(input))
            {
                return true;
            }
        }

        return false;
    }

    // opposite directions cancel out, and diagonals are scaled back so the result never exceeds length 1
    public Vector2 Axis(InputState input, string axisName)
    {
        ArgumentNullException.ThrowIfNull(input);
        InputAxis axis = RequireAxis(axisName);
        float x = DirectionValue(input, axis.PositiveX) - DirectionValue(input, axis.NegativeX);
        float y = DirectionValue(input, axis.PositiveY) - DirectionValue(input, axis.NegativeY);
        Vector2 value = new(x, y);
        if (value.LengthSquared() > 1f)
        {
            value = Vector2.Normalize(value);
        }

        return value;
    }

    private static float DirectionValue(InputState input, IReadOnlyList<InputBinding> bindings)
    {
        foreach (InputBinding binding in bindings)
        {
            if (binding.IsDown(input))
            {
                return 1f;
            }
        }

        return 0f;
    }

    private InputAction RequireAction(string actionName)
    {
        ArgumentNullException.ThrowIfNull(actionName);
        if (!_actions.TryGetValue(actionName, out InputAction? action))
        {
            throw new KeyNotFoundException("Unknown input action '" + actionName + "'.");
        }

        return action;
    }

    private InputAxis RequireAxis(string axisName)
    {
        ArgumentNullException.ThrowIfNull(axisName);
        if (!_axes.TryGetValue(axisName, out InputAxis? axis))
        {
            throw new KeyNotFoundException("Unknown input axis '" + axisName + "'.");
        }

        return axis;
    }
}
