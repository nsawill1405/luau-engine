using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.StackValidation;

internal static class LiteNetLibValidation
{
    private const int Port = 38117;
    private const string Key = "luau-engine-stack-validation";

    public static ValidationResult Run()
    {
        try
        {
            var serverListener = new EventBasedNetListener();
            var clientListener = new EventBasedNetListener();
            var server = new NetManager(serverListener);
            var client = new NetManager(clientListener);
            string? echoed = null;
            var connected = false;

            serverListener.ConnectionRequestEvent += request => request.AcceptIfKey(Key);
            clientListener.PeerConnectedEvent += peer => connected = true;
            serverListener.NetworkReceiveEvent += (peer, reader, channel, deliveryMethod) =>
            {
                var writer = new NetDataWriter();
                writer.Put($"echo:{reader.GetString()}");
                peer.Send(writer, DeliveryMethod.ReliableOrdered);
                reader.Recycle();
            };
            clientListener.NetworkReceiveEvent += (peer, reader, channel, deliveryMethod) =>
            {
                echoed = reader.GetString();
                reader.Recycle();
            };

            server.Start(Port);
            client.Start();
            var serverPeer = client.Connect("127.0.0.1", Port, Key);
            var deadline = DateTime.UtcNow.AddSeconds(3);
            var sent = false;
            while (echoed == null && DateTime.UtcNow < deadline)
            {
                server.PollEvents();
                client.PollEvents();
                if (connected && !sent)
                {
                    var writer = new NetDataWriter();
                    writer.Put("ping");
                    serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
                    sent = true;
                }

                Thread.Sleep(5);
            }

            client.Stop();
            server.Stop();

            return echoed == "echo:ping"
                ? ValidationResult.Pass("LiteNetLib loopback", "reliable ordered ping round trip completed")
                : ValidationResult.Fail("LiteNetLib loopback", $"Expected echo:ping, got '{echoed ?? "nothing"}'.");
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("LiteNetLib loopback", exception.Message);
        }
    }
}
