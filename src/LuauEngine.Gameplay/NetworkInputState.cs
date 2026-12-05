using LuauEngine.Networking;

namespace LuauEngine.Gameplay;

// the host-side view of remote input: the latest applied command per peer, plus the previous one
// so pressed edges can be computed between consecutive applied commands
public sealed class NetworkInputState
{
    private readonly Dictionary<int, ClientInputCommand> latestCommands = new();
    private readonly Dictionary<int, ClientInputCommand> previousCommands = new();

    public IReadOnlyDictionary<int, ClientInputCommand> LatestCommands => latestCommands;

    public void RecordApplied(int peerId, ClientInputCommand command)
    {
        if (latestCommands.TryGetValue(peerId, out ClientInputCommand? previous))
        {
            previousCommands[peerId] = previous;
        }

        latestCommands[peerId] = command;
    }

    public bool TryGetLatest(int peerId, out ClientInputCommand command)
    {
        return latestCommands.TryGetValue(peerId, out command!);
    }

    public bool WasPressed(int peerId, uint button)
    {
        if (!latestCommands.TryGetValue(peerId, out ClientInputCommand? latest))
        {
            return false;
        }

        uint previousButtons = 0;
        if (previousCommands.TryGetValue(peerId, out ClientInputCommand? previous))
        {
            previousButtons = previous.Buttons;
        }

        return (latest.Buttons & button) != 0 && (previousButtons & button) == 0;
    }

    public void RemovePeer(int peerId)
    {
        latestCommands.Remove(peerId);
        previousCommands.Remove(peerId);
    }
}
