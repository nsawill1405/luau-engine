namespace LuauEngine.Physics.TwoD;

// carries each pair's impulses into the next substep so stacks start from last substep's answer (warm starting)
internal sealed class ContactImpulseCache
{
    private Dictionary<(int First, int Second), CachedImpulse> _impulses = new();

    public void WarmStart(Contact2D contact)
    {
        (int First, int Second) key = KeyOf(contact);
        if (!_impulses.TryGetValue(key, out CachedImpulse cached))
        {
            return;
        }

        // the tangent turns with the normal, so old impulses only carry over while the normal is unchanged
        if (cached.Normal != contact.Normal)
        {
            return;
        }

        contact.NormalImpulse = cached.NormalImpulse;
        contact.TangentImpulse = cached.TangentImpulse;
    }

    public void Store(List<Contact2D> contacts)
    {
        Dictionary<(int First, int Second), CachedImpulse> next = new();
        foreach (Contact2D contact in contacts)
        {
            CachedImpulse impulse = new(contact.Normal, contact.NormalImpulse, contact.TangentImpulse);
            next.Add(KeyOf(contact), impulse);
        }

        _impulses = next;
    }

    private static (int First, int Second) KeyOf(Contact2D contact)
    {
        return (contact.First.Entity.Id, contact.Second.Entity.Id);
    }

    private readonly record struct CachedImpulse(Vec2 Normal, double NormalImpulse, double TangentImpulse);
}
