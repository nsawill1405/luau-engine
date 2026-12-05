using LuauEngine.Scene;

namespace LuauEngine.Physics;

internal readonly record struct ContactPair(Entity First, Entity Second, bool IsTrigger)
{
    public static ContactPair Create(Entity a, Entity b, bool isTrigger)
    {
        if (a.Id <= b.Id)
        {
            return new ContactPair(a, b, isTrigger);
        }

        return new ContactPair(b, a, isTrigger);
    }
}
