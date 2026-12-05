using LuauEngine.Scene;

namespace LuauEngine.Physics;

internal sealed class ContactEventTracker
{
    private HashSet<ContactPair> _previous = new();

    // Bepu skips narrow phase for sleeping pairs, so a touching pair whose bodies are
    // all asleep or static is carried over instead of being reported as ended
    public ContactChanges Advance(HashSet<ContactPair> current, Func<Entity, bool> isResting)
    {
        foreach (ContactPair pair in _previous)
        {
            bool isStillResting = isResting(pair.First) && isResting(pair.Second);
            if (isStillResting)
            {
                current.Add(pair);
            }
        }

        List<ContactPair> began = new();
        foreach (ContactPair pair in current)
        {
            if (!_previous.Contains(pair))
            {
                began.Add(pair);
            }
        }

        List<ContactPair> ended = new();
        foreach (ContactPair pair in _previous)
        {
            if (!current.Contains(pair))
            {
                ended.Add(pair);
            }
        }

        began.Sort(CompareByEntityIds);
        ended.Sort(CompareByEntityIds);
        _previous = current;
        return new ContactChanges(began, ended);
    }

    private static int CompareByEntityIds(ContactPair left, ContactPair right)
    {
        int firstComparison = left.First.Id.CompareTo(right.First.Id);
        if (firstComparison != 0)
        {
            return firstComparison;
        }

        int secondComparison = left.Second.Id.CompareTo(right.Second.Id);
        if (secondComparison != 0)
        {
            return secondComparison;
        }

        return left.IsTrigger.CompareTo(right.IsTrigger);
    }
}
