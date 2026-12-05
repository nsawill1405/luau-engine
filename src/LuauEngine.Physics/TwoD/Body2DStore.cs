using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// keeps bodies sorted by entity id so every pass over them runs in the same order
internal sealed class Body2DStore
{
    private readonly SortedList<int, Body2D> _bodiesById = new();

    public IList<Body2D> Bodies => _bodiesById.Values;

    public void Add(Body2D body)
    {
        _bodiesById.Add(body.Entity.Id, body);
    }

    public void Remove(Body2D body)
    {
        _bodiesById.Remove(body.Entity.Id);
    }

    public bool TryGet(Entity entity, out Body2D body)
    {
        return _bodiesById.TryGetValue(entity.Id, out body!);
    }
}
