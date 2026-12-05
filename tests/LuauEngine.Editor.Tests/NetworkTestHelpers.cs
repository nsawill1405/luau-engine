using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

internal static class NetworkTestHelpers
{
    private static readonly TimeSpan PumpTimeout = TimeSpan.FromSeconds(3);

    public static void PumpUntil(NetworkHost host, NetworkClient client, Func<bool> completed)
    {
        PumpUntil(host, new[] { client }, completed);
    }

    public static void PumpUntil(
        NetworkHost host,
        IReadOnlyCollection<NetworkClient> clients,
        Func<bool> completed)
    {
        var deadline = DateTime.UtcNow.Add(PumpTimeout);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            PumpOnce(host, clients);
        }

        Assert.True(completed(), "Timed out waiting for network replication.");
    }

    public static void PumpFor(NetworkHost host, NetworkClient client, int iterations)
    {
        for (var index = 0; index < iterations; index++)
        {
            PumpOnce(host, new[] { client });
        }
    }

    private static void PumpOnce(NetworkHost host, IReadOnlyCollection<NetworkClient> clients)
    {
        host.Poll();
        foreach (var client in clients)
        {
            client.Poll();
        }

        Thread.Sleep(5);
    }
}
