namespace LuauEngine.Scene;

public sealed class NetworkSpawnComponent : EngineComponent
{
    public NetworkSpawnComponent(string spawnKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spawnKey);
        SpawnKey = spawnKey;
    }

    public string SpawnKey { get; }

    public override EngineComponent Clone()
    {
        return new NetworkSpawnComponent(SpawnKey);
    }
}
