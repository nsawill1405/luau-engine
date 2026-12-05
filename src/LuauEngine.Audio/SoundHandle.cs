namespace LuauEngine.Audio;

public readonly record struct SoundHandle(int Id, int Generation)
{
    public static readonly SoundHandle None = new(0, 0);

    public bool IsNone => Id == 0;
}
