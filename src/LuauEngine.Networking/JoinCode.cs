using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace LuauEngine.Networking;

public sealed class JoinCode : IEquatable<JoinCode>
{
    public const int ByteLength = 16;

    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int BitsPerCharacter = 5;
    private const int CharacterCount = 26;
    private const int GroupLength = 4;
    private const int RoomIdBytes = 8;
    private const char GroupSeparator = '-';

    private readonly byte[] _bytes;

    private JoinCode(byte[] bytes)
    {
        _bytes = bytes;
    }

    internal ReadOnlySpan<byte> Bytes => _bytes;

    internal string RoomId
    {
        get
        {
            var hash = SHA256.HashData(_bytes);
            return Convert.ToHexString(hash, 0, RoomIdBytes).ToLowerInvariant();
        }
    }

    public static JoinCode Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(ByteLength);
        return new JoinCode(bytes);
    }

    public static JoinCode Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!TryParse(text, out var joinCode))
        {
            throw new FormatException(
                $"A join code must be {CharacterCount} characters from the Crockford base32 alphabet.");
        }

        return joinCode;
    }

    public static bool TryParse(string? text, [NotNullWhen(true)] out JoinCode? joinCode)
    {
        joinCode = null;
        if (text == null)
        {
            return false;
        }

        var characters = text.Trim().Replace(GroupSeparator.ToString(), string.Empty, StringComparison.Ordinal);
        if (characters.Length != CharacterCount)
        {
            return false;
        }

        var bytes = new byte[ByteLength];
        var bitBuffer = 0;
        var bitCount = 0;
        var byteIndex = 0;
        foreach (var character in characters)
        {
            var value = DecodeCharacter(character);
            if (value < 0)
            {
                return false;
            }

            bitBuffer = (bitBuffer << BitsPerCharacter) | value;
            bitCount += BitsPerCharacter;
            if (bitCount >= 8)
            {
                bitCount -= 8;
                bytes[byteIndex] = (byte)(bitBuffer >> bitCount);
                byteIndex++;
                bitBuffer &= (1 << bitCount) - 1;
            }
        }

        // the last character carries two padding bits and they have to be zero
        var hasCleanPadding = bitBuffer == 0;
        if (byteIndex != ByteLength || !hasCleanPadding)
        {
            return false;
        }

        joinCode = new JoinCode(bytes);
        return true;
    }

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        var bitBuffer = 0;
        var bitCount = 0;
        var characterIndex = 0;
        foreach (var value in _bytes)
        {
            bitBuffer = (bitBuffer << 8) | value;
            bitCount += 8;
            while (bitCount >= BitsPerCharacter)
            {
                bitCount -= BitsPerCharacter;
                AppendCharacter(builder, (bitBuffer >> bitCount) & 0x1F, characterIndex);
                characterIndex++;
            }

            bitBuffer &= (1 << bitCount) - 1;
        }

        var paddedValue = bitBuffer << (BitsPerCharacter - bitCount);
        AppendCharacter(builder, paddedValue, characterIndex);
        return builder.ToString();
    }

    public override string ToString()
    {
        return "JoinCode(hidden)";
    }

    public bool Equals(JoinCode? other)
    {
        return other != null && CryptographicOperations.FixedTimeEquals(_bytes, other._bytes);
    }

    public override bool Equals(object? obj)
    {
        return obj is JoinCode other && Equals(other);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(_bytes);
        return hash.ToHashCode();
    }

    private static void AppendCharacter(StringBuilder builder, int value, int characterIndex)
    {
        if (characterIndex > 0 && characterIndex % GroupLength == 0)
        {
            builder.Append(GroupSeparator);
        }

        builder.Append(Alphabet[value]);
    }

    private static int DecodeCharacter(char character)
    {
        var upper = char.ToUpperInvariant(character);
        var normalized = upper switch
        {
            'O' => '0',
            'I' => '1',
            'L' => '1',
            _ => upper
        };
        return Alphabet.IndexOf(normalized, StringComparison.Ordinal);
    }
}
