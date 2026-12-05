namespace LuauEngine.Physics.TwoD;

// sweep and prune along X: sort bounds by their left edge, then only compare boxes whose X ranges overlap
internal static class BroadPhase2D
{
    public static List<(Body2D First, Body2D Second)> FindPairs(IList<Body2D> bodies)
    {
        List<(Body2D Body, Aabb2D Bounds)> entries = new(bodies.Count);
        foreach (Body2D body in bodies)
        {
            entries.Add((body, body.Bounds));
        }

        entries.Sort(CompareByLeftEdge);

        List<(Body2D First, Body2D Second)> pairs = new();
        for (int index = 0; index < entries.Count; index++)
        {
            (Body2D body, Aabb2D bounds) = entries[index];
            for (int otherIndex = index + 1; otherIndex < entries.Count; otherIndex++)
            {
                (Body2D other, Aabb2D otherBounds) = entries[otherIndex];
                if (otherBounds.Min.X > bounds.Max.X)
                {
                    break;
                }

                if (!bounds.Overlaps(otherBounds))
                {
                    continue;
                }

                pairs.Add(OrderById(body, other));
            }
        }

        pairs.Sort(ComparePairs);
        return pairs;
    }

    private static (Body2D First, Body2D Second) OrderById(Body2D first, Body2D second)
    {
        if (first.Entity.Id <= second.Entity.Id)
        {
            return (first, second);
        }

        return (second, first);
    }

    private static int CompareByLeftEdge((Body2D Body, Aabb2D Bounds) left, (Body2D Body, Aabb2D Bounds) right)
    {
        int edgeComparison = left.Bounds.Min.X.CompareTo(right.Bounds.Min.X);
        if (edgeComparison != 0)
        {
            return edgeComparison;
        }

        return left.Body.Entity.Id.CompareTo(right.Body.Entity.Id);
    }

    private static int ComparePairs((Body2D First, Body2D Second) left, (Body2D First, Body2D Second) right)
    {
        int firstComparison = left.First.Entity.Id.CompareTo(right.First.Entity.Id);
        if (firstComparison != 0)
        {
            return firstComparison;
        }

        return left.Second.Entity.Id.CompareTo(right.Second.Entity.Id);
    }
}
