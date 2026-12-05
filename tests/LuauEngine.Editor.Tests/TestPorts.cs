using System.Net;
using System.Net.Sockets;

namespace LuauEngine.Editor.Tests;

// hands out loopback udp ports the os just picked, for tests that must know a port before anything binds it.
// the socket closes before the port is used, so prefer starting hosts on port 0 and reading Port back.
internal static class TestPorts
{
    public static int ReserveUdpPort()
    {
        return ReserveUdpPorts(1)[0];
    }

    // every socket stays open until all ports are read so the ports in one call are distinct
    public static int[] ReserveUdpPorts(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        List<UdpClient> sockets = new();
        try
        {
            int[] ports = new int[count];
            for (int index = 0; index < count; index++)
            {
                UdpClient socket = new(new IPEndPoint(IPAddress.Loopback, 0));
                sockets.Add(socket);
                IPEndPoint localEndPoint = (IPEndPoint)socket.Client.LocalEndPoint!;
                ports[index] = localEndPoint.Port;
            }

            return ports;
        }
        finally
        {
            foreach (UdpClient socket in sockets)
            {
                socket.Dispose();
            }
        }
    }
}
