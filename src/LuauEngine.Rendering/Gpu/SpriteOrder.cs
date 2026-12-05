using System.Numerics;

namespace LuauEngine.Rendering;

internal static class SpriteOrder
{
    // lower sorting orders draw first; inside one order, farther sprites draw first so blending stacks correctly
    public static List<RenderSprite> BackToFront(IReadOnlyList<RenderSprite> sprites, Vector3 cameraPosition)
    {
        List<RenderSprite> sorted = new(sprites);
        sorted.Sort((left, right) => Compare(left, right, cameraPosition));
        return sorted;
    }

    private static int Compare(RenderSprite left, RenderSprite right, Vector3 cameraPosition)
    {
        int orderComparison = left.SortingOrder.CompareTo(right.SortingOrder);
        if (orderComparison != 0)
        {
            return orderComparison;
        }

        float leftDistance = Vector3.DistanceSquared(left.World.Translation, cameraPosition);
        float rightDistance = Vector3.DistanceSquared(right.World.Translation, cameraPosition);
        return rightDistance.CompareTo(leftDistance);
    }
}
