using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace LuauEngine.Networking;

internal static class SessionHandshake
{
    public const int CoordinateBytes = 32;
    public const int PublicKeyBytes = CoordinateBytes * 2;
    public const int ConfirmTagBytes = 32;
    public const int KeyBytes = 32;

    private static readonly byte[] SessionInfoLabel = "luau-engine session v1"u8.ToArray();
    private static readonly byte[] ServerConfirmLabel = "luau-engine server confirm"u8.ToArray();
    private static readonly byte[] ClientConfirmLabel = "luau-engine client confirm"u8.ToArray();

    public static ECDiffieHellman CreateKeyPair()
    {
        return ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    }

    public static byte[] ExportPublicKey(ECDiffieHellman keyPair)
    {
        var parameters = keyPair.ExportParameters(false);
        var publicKey = new byte[PublicKeyBytes];
        parameters.Q.X!.CopyTo(publicKey, 0);
        parameters.Q.Y!.CopyTo(publicKey, CoordinateBytes);
        return publicKey;
    }

    public static bool TryDeriveKeys(
        ECDiffieHellman localKeyPair,
        byte[] remotePublicKey,
        JoinCode joinCode,
        byte[] clientPublicKey,
        byte[] hostPublicKey,
        [NotNullWhen(true)] out SessionKeys? keys)
    {
        keys = null;
        if (remotePublicKey.Length != PublicKeyBytes)
        {
            return false;
        }

        byte[] sharedSecret;
        try
        {
            using var remoteKey = ImportPublicKey(remotePublicKey);
            sharedSecret = localKeyPair.DeriveRawSecretAgreement(remoteKey.PublicKey);
        }
        catch (CryptographicException)
        {
            return false;
        }

        var info = Concat(SessionInfoLabel, clientPublicKey, hostPublicKey);
        var keyMaterial = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            sharedSecret,
            KeyBytes * 3,
            joinCode.Bytes.ToArray(),
            info);
        CryptographicOperations.ZeroMemory(sharedSecret);
        keys = new SessionKeys(
            keyMaterial[..KeyBytes],
            keyMaterial[KeyBytes..(KeyBytes * 2)],
            keyMaterial[(KeyBytes * 2)..]);
        CryptographicOperations.ZeroMemory(keyMaterial);
        return true;
    }

    public static byte[] ComputeServerConfirmTag(SessionKeys keys, byte[] clientPublicKey, byte[] hostPublicKey)
    {
        return ComputeConfirmTag(keys, ServerConfirmLabel, clientPublicKey, hostPublicKey);
    }

    public static byte[] ComputeClientConfirmTag(SessionKeys keys, byte[] clientPublicKey, byte[] hostPublicKey)
    {
        return ComputeConfirmTag(keys, ClientConfirmLabel, clientPublicKey, hostPublicKey);
    }

    public static bool TagsMatch(byte[] expected, byte[] received)
    {
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }

    private static ECDiffieHellman ImportPublicKey(byte[] publicKey)
    {
        var parameters = new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint
            {
                X = publicKey[..CoordinateBytes],
                Y = publicKey[CoordinateBytes..]
            }
        };
        return ECDiffieHellman.Create(parameters);
    }

    private static byte[] ComputeConfirmTag(
        SessionKeys keys,
        byte[] label,
        byte[] clientPublicKey,
        byte[] hostPublicKey)
    {
        var transcript = Concat(label, clientPublicKey, hostPublicKey);
        return HMACSHA256.HashData(keys.Confirm, transcript);
    }

    private static byte[] Concat(byte[] first, byte[] second, byte[] third)
    {
        var result = new byte[first.Length + second.Length + third.Length];
        first.CopyTo(result, 0);
        second.CopyTo(result, first.Length);
        third.CopyTo(result, first.Length + second.Length);
        return result;
    }
}
