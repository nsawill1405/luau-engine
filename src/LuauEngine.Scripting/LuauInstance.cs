namespace LuauEngine.Scripting;

public sealed class LuauInstance : IDisposable, ILuauRuntimeHandle
{
    private readonly LuauRuntime owner;
    private readonly int reference;
    private bool valid = true;

    internal LuauInstance(LuauRuntime owner, int reference)
    {
        this.owner = owner;
        this.reference = reference;
    }

    internal bool IsOwnedBy(LuauRuntime runtime)
    {
        return ReferenceEquals(owner, runtime);
    }

    internal int Reference
    {
        get
        {
            if (!valid)
            {
                throw new ObjectDisposedException(nameof(LuauInstance));
            }

            return reference;
        }
    }

    public void Dispose()
    {
        if (!valid)
        {
            return;
        }

        owner.ReleaseReference(reference);
        valid = false;
    }

    void ILuauRuntimeHandle.Invalidate()
    {
        valid = false;
    }
}
