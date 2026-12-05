namespace LuauEngine.Editor.Core.Models;

public static class OutlinerDropZones
{
    private const double EdgeFraction = 0.25;

    // fraction is the pointer's height inside the row, 0 at the top edge and 1 at the bottom;
    // the top quarter inserts before the row, the bottom quarter after it, and the middle drops into it
    public static OutlinerDropZone FromRowFraction(double fraction)
    {
        if (fraction < EdgeFraction)
        {
            return OutlinerDropZone.Before;
        }

        if (fraction > 1.0 - EdgeFraction)
        {
            return OutlinerDropZone.After;
        }

        return OutlinerDropZone.Into;
    }
}
