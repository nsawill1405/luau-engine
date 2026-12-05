using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SessionCipherTests
{
    [Fact]
    public void SealedPayloadOpensOnTheOtherSide()
    {
        using var pair = CipherPair.Create();
        var payload = new byte[] { 1, 2, 3, 4 };

        var sealedPayload = pair.Client.Seal(payload, SessionDeliveryKind.ReliableOrdered);
        var result = pair.Host.Open(sealedPayload, SessionDeliveryKind.ReliableOrdered, out var opened);

        Assert.Equal(SessionOpenResult.Accepted, result);
        Assert.Equal(payload, opened);
        Assert.Equal(payload.Length + SessionCipher.OverheadBytes, sealedPayload.Length);
    }

    [Fact]
    public void CounterIsSentInClearAsLittleEndianBeforeTheCiphertext()
    {
        using var pair = CipherPair.Create();

        pair.Client.Seal(new byte[] { 9 }, SessionDeliveryKind.Sequenced);
        var second = pair.Client.Seal(new byte[] { 9 }, SessionDeliveryKind.Sequenced);

        Assert.Equal(2UL, BitConverter.ToUInt64(second, 0));
    }

    [Fact]
    public void TamperedCiphertextFailsAuthentication()
    {
        using var pair = CipherPair.Create();
        var sealedPayload = pair.Client.Seal(new byte[] { 1, 2, 3 }, SessionDeliveryKind.ReliableOrdered);

        sealedPayload[SessionCipher.CounterBytes] ^= 0x01;
        var result = pair.Host.Open(sealedPayload, SessionDeliveryKind.ReliableOrdered, out var opened);

        Assert.Equal(SessionOpenResult.AuthenticationFailed, result);
        Assert.Empty(opened);
    }

    [Fact]
    public void TamperedCounterFailsAuthentication()
    {
        using var pair = CipherPair.Create();
        var sealedPayload = pair.Client.Seal(new byte[] { 1, 2, 3 }, SessionDeliveryKind.ReliableOrdered);

        sealedPayload[0] = 5;
        var result = pair.Host.Open(sealedPayload, SessionDeliveryKind.ReliableOrdered, out _);

        Assert.Equal(SessionOpenResult.AuthenticationFailed, result);
    }

    [Fact]
    public void TruncatedFrameFailsAuthentication()
    {
        using var pair = CipherPair.Create();

        var result = pair.Host.Open(new byte[SessionCipher.OverheadBytes - 1], SessionDeliveryKind.Sequenced, out _);

        Assert.Equal(SessionOpenResult.AuthenticationFailed, result);
    }

    [Fact]
    public void ReplayedCounterIsDroppedAndDoesNotBreakTheSession()
    {
        using var pair = CipherPair.Create();
        var first = pair.Client.Seal(new byte[] { 1 }, SessionDeliveryKind.Sequenced);
        var second = pair.Client.Seal(new byte[] { 2 }, SessionDeliveryKind.Sequenced);

        var secondResult = pair.Host.Open(second, SessionDeliveryKind.Sequenced, out _);
        var replayResult = pair.Host.Open(second, SessionDeliveryKind.Sequenced, out _);
        var olderResult = pair.Host.Open(first, SessionDeliveryKind.Sequenced, out _);
        var third = pair.Client.Seal(new byte[] { 3 }, SessionDeliveryKind.Sequenced);
        var thirdResult = pair.Host.Open(third, SessionDeliveryKind.Sequenced, out var opened);

        Assert.Equal(SessionOpenResult.Accepted, secondResult);
        Assert.Equal(SessionOpenResult.Replayed, replayResult);
        Assert.Equal(SessionOpenResult.Replayed, olderResult);
        Assert.Equal(SessionOpenResult.Accepted, thirdResult);
        Assert.Equal(new byte[] { 3 }, opened);
    }

    [Fact]
    public void DeliveryKindsKeepSeparateCounters()
    {
        using var pair = CipherPair.Create();
        var reliable = pair.Client.Seal(new byte[] { 1 }, SessionDeliveryKind.ReliableOrdered);
        pair.Client.Seal(new byte[] { 2 }, SessionDeliveryKind.Sequenced);
        var sequenced = pair.Client.Seal(new byte[] { 3 }, SessionDeliveryKind.Sequenced);

        var sequencedResult = pair.Host.Open(sequenced, SessionDeliveryKind.Sequenced, out _);
        var reliableResult = pair.Host.Open(reliable, SessionDeliveryKind.ReliableOrdered, out _);

        Assert.Equal(SessionOpenResult.Accepted, sequencedResult);
        Assert.Equal(SessionOpenResult.Accepted, reliableResult);
    }

    [Fact]
    public void FrameOpenedUnderTheWrongDeliveryKindFailsAuthentication()
    {
        using var pair = CipherPair.Create();
        var sealedPayload = pair.Client.Seal(new byte[] { 1 }, SessionDeliveryKind.ReliableOrdered);

        var result = pair.Host.Open(sealedPayload, SessionDeliveryKind.Sequenced, out _);

        Assert.Equal(SessionOpenResult.AuthenticationFailed, result);
    }

    [Fact]
    public void FrameReflectedBackToItsSenderFailsAuthentication()
    {
        using var pair = CipherPair.Create();
        var sealedPayload = pair.Client.Seal(new byte[] { 1 }, SessionDeliveryKind.ReliableOrdered);

        var result = pair.Client.Open(sealedPayload, SessionDeliveryKind.ReliableOrdered, out _);

        Assert.Equal(SessionOpenResult.AuthenticationFailed, result);
    }

    [Fact]
    public void BothSidesDeriveTheSameKeysOnlyWithTheSameJoinCode()
    {
        var joinCode = JoinCode.Generate();
        using var clientKeyPair = SessionHandshake.CreateKeyPair();
        using var hostKeyPair = SessionHandshake.CreateKeyPair();
        var clientPublicKey = SessionHandshake.ExportPublicKey(clientKeyPair);
        var hostPublicKey = SessionHandshake.ExportPublicKey(hostKeyPair);

        Assert.True(SessionHandshake.TryDeriveKeys(
            clientKeyPair, hostPublicKey, joinCode, clientPublicKey, hostPublicKey, out var clientKeys));
        Assert.True(SessionHandshake.TryDeriveKeys(
            hostKeyPair, clientPublicKey, joinCode, clientPublicKey, hostPublicKey, out var hostKeys));
        Assert.True(SessionHandshake.TryDeriveKeys(
            hostKeyPair, clientPublicKey, JoinCode.Generate(), clientPublicKey, hostPublicKey, out var wrongKeys));

        Assert.Equal(clientKeys.ClientToHost, hostKeys.ClientToHost);
        Assert.Equal(clientKeys.HostToClient, hostKeys.HostToClient);
        Assert.Equal(clientKeys.Confirm, hostKeys.Confirm);
        Assert.NotEqual(clientKeys.ClientToHost, clientKeys.HostToClient);
        Assert.NotEqual(clientKeys.Confirm, wrongKeys.Confirm);
        var serverTag = SessionHandshake.ComputeServerConfirmTag(hostKeys, clientPublicKey, hostPublicKey);
        var clientTag = SessionHandshake.ComputeClientConfirmTag(hostKeys, clientPublicKey, hostPublicKey);
        Assert.NotEqual(serverTag, clientTag);
    }

    [Fact]
    public void InvalidPublicKeyIsRejected()
    {
        using var keyPair = SessionHandshake.CreateKeyPair();
        var publicKey = SessionHandshake.ExportPublicKey(keyPair);
        var notOnCurve = new byte[SessionHandshake.PublicKeyBytes];
        notOnCurve[0] = 1;

        var shortKeyDerived = SessionHandshake.TryDeriveKeys(
            keyPair, new byte[10], JoinCode.Generate(), publicKey, publicKey, out _);
        var offCurveDerived = SessionHandshake.TryDeriveKeys(
            keyPair, notOnCurve, JoinCode.Generate(), publicKey, publicKey, out _);

        Assert.False(shortKeyDerived);
        Assert.False(offCurveDerived);
    }

    private sealed class CipherPair : IDisposable
    {
        private CipherPair(SessionCipher client, SessionCipher host)
        {
            Client = client;
            Host = host;
        }

        public SessionCipher Client { get; }

        public SessionCipher Host { get; }

        public static CipherPair Create()
        {
            var keys = new SessionKeys(
                Enumerable.Repeat((byte)1, 32).ToArray(),
                Enumerable.Repeat((byte)2, 32).ToArray(),
                Enumerable.Repeat((byte)3, 32).ToArray());
            return new CipherPair(SessionCipher.ForClient(keys), SessionCipher.ForHost(keys));
        }

        public void Dispose()
        {
            Client.Dispose();
            Host.Dispose();
        }
    }
}
