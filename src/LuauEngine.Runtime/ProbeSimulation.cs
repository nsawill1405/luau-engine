namespace LuauEngine.Runtime;

public sealed class ProbeSimulation
{
    private const double CyclesPerSecond = 0.18;

    public double Phase { get; private set; }

    public double Intensity
    {
        get
        {
            var radians = Phase * Math.PI * 2.0;
            return 0.5 - (Math.Cos(radians) * 0.5);
        }
    }

    public void FixedUpdate(double fixedDeltaSeconds)
    {
        Phase = (Phase + (fixedDeltaSeconds * CyclesPerSecond)) % 1.0;
    }
}
