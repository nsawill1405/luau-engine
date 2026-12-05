using System.Text;
using LuauEngine.Networking;

namespace LuauEngine.StackValidation;

internal static class LiteNetLibValidation
{
    private const int Port = 38117;
    private const string Key = "luau-engine-stack-validation";

    public static ValidationResult Run()
    {
        try
        {
            using var host = new NetworkHost();
            using var client = new NetworkClient();
            byte[]? echoed = null;

            host.MessageReceived += (peerId, payload) => host.Send(peerId, payload);
            client.MessageReceived += payload => echoed = payload;

            host.Start(
                Port,
                Key,
                TransformReplicationMessages.ProtocolVersion);
            client.Connect(
                "127.0.0.1",
                Port,
                Key,
                TransformReplicationMessages.ProtocolVersion);

            var deadline = DateTime.UtcNow.AddSeconds(3);
            var sent = false;
            while (echoed == null && DateTime.UtcNow < deadline)
            {
                host.Poll();
                client.Poll();
                if (client.IsConnected && !sent)
                {
                    client.Send(Encoding.UTF8.GetBytes("ping"));
                    sent = true;
                }

                Thread.Sleep(5);
            }

            var echoText = echoed == null ? null : Encoding.UTF8.GetString(echoed);
            return echoText == "ping"
                ? ValidationResult.Pass("LiteNetLib loopback", "reliable ordered ping round trip completed")
                : ValidationResult.Fail("LiteNetLib loopback", $"Expected ping, got '{echoText ?? "nothing"}'.");
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail("LiteNetLib loopback", exception.Message);
        }
    }
}
