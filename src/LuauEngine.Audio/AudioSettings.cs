namespace LuauEngine.Audio;

public sealed record AudioSettings(
    int MaxVoices = 32,
    double MasterVolume = 1.0,
    AudioOutput Output = AudioOutput.Default)
{
    public int MaxVoices { get; init; } = RequireMaxVoices(MaxVoices);

    public double MasterVolume { get; init; } = RequireMasterVolume(MasterVolume);

    private static int RequireMaxVoices(int value)
    {
        if (value < 1 || value > 256)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxVoices), value, "Max voices must be between 1 and 256.");
        }

        return value;
    }

    private static double RequireMasterVolume(double value)
    {
        if (!double.IsFinite(value) || value < 0.0 || value > 4.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MasterVolume),
                value,
                "Master volume must be finite and between 0 and 4.");
        }

        return value;
    }
}
