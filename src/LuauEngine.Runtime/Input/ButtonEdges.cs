namespace LuauEngine.Runtime;

// held state plus press and release edges for one kind of button, kept twice:
// once per rendered frame and once per fixed step, so a tap between fixed steps still reaches FixedUpdate
internal sealed class ButtonEdges<TButton>
    where TButton : struct, Enum
{
    private readonly HashSet<TButton> _down = new();
    private readonly HashSet<TButton> _pressedThisFrame = new();
    private readonly HashSet<TButton> _releasedThisFrame = new();
    private readonly HashSet<TButton> _pressedSinceFixedStep = new();
    private readonly HashSet<TButton> _releasedSinceFixedStep = new();

    // repeated downs from key auto-repeat are ignored so a held key only presses once
    public void Press(TButton button)
    {
        bool wasUp = _down.Add(button);
        if (!wasUp)
        {
            return;
        }

        _pressedThisFrame.Add(button);
        _pressedSinceFixedStep.Add(button);
    }

    public void Release(TButton button)
    {
        bool wasDown = _down.Remove(button);
        if (!wasDown)
        {
            return;
        }

        _releasedThisFrame.Add(button);
        _releasedSinceFixedStep.Add(button);
    }

    public void ReleaseAll()
    {
        List<TButton> held = new(_down);
        foreach (TButton button in held)
        {
            Release(button);
        }
    }

    public bool IsDown(TButton button)
    {
        return _down.Contains(button);
    }

    public bool WasPressed(TButton button)
    {
        return _pressedThisFrame.Contains(button);
    }

    public bool WasReleased(TButton button)
    {
        return _releasedThisFrame.Contains(button);
    }

    public bool WasPressedSinceLastFixedStep(TButton button)
    {
        return _pressedSinceFixedStep.Contains(button);
    }

    public bool WasReleasedSinceLastFixedStep(TButton button)
    {
        return _releasedSinceFixedStep.Contains(button);
    }

    public void ClearFrameEdges()
    {
        _pressedThisFrame.Clear();
        _releasedThisFrame.Clear();
    }

    public void ClearFixedStepEdges()
    {
        _pressedSinceFixedStep.Clear();
        _releasedSinceFixedStep.Clear();
    }
}
