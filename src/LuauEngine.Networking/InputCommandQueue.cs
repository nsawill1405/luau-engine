using System.Diagnostics.CodeAnalysis;

namespace LuauEngine.Networking;

public sealed class InputCommandQueue
{
    private const int MaxQueuedCommandsPerPeer = 8;

    private readonly Dictionary<int, Queue<ClientInputCommand>> _commandsByPeer = new();
    private readonly Dictionary<int, uint> _lastAcceptedSequences = new();

    public IEnumerable<int> PeerIds => _commandsByPeer.Keys.OrderBy(peerId => peerId);

    public int DroppedInputCount { get; private set; }

    public bool TryEnqueue(int peerId, ClientInputCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_lastAcceptedSequences.TryGetValue(peerId, out var lastSequence) &&
            command.Sequence <= lastSequence)
        {
            return false;
        }

        // uint sequence wraparound is ignored because 60 Hz input takes about two years to wrap.
        _lastAcceptedSequences[peerId] = command.Sequence;
        if (!_commandsByPeer.TryGetValue(peerId, out var commands))
        {
            commands = new Queue<ClientInputCommand>();
            _commandsByPeer.Add(peerId, commands);
        }

        while (commands.Count >= MaxQueuedCommandsPerPeer)
        {
            commands.Dequeue();
            DroppedInputCount++;
        }

        commands.Enqueue(command);
        return true;
    }

    public bool TryDequeue(int peerId, [NotNullWhen(true)] out ClientInputCommand? command)
    {
        command = null;
        if (!_commandsByPeer.TryGetValue(peerId, out var commands) || commands.Count == 0)
        {
            return false;
        }

        command = commands.Dequeue();
        if (commands.Count == 0)
        {
            _commandsByPeer.Remove(peerId);
        }

        return true;
    }

    public void RemovePeer(int peerId)
    {
        _commandsByPeer.Remove(peerId);
        _lastAcceptedSequences.Remove(peerId);
    }
}
