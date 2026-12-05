using System.Buffers.Binary;
using System.Text;

namespace LuauEngine.Assets.Importers;

internal static class WavAudioImporter
{
    private const int PcmFormat = 1;
    private const int IeeeFloatFormat = 3;

    internal static AudioClipData Import(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length < 12 ||
            Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
            Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
        {
            throw new AssetImportException("Audio '" + path + "' is not a RIFF WAVE file.");
        }

        int riffSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4, 4));
        if (riffSize + 8 > bytes.Length)
        {
            throw new AssetImportException("Audio '" + path + "' is truncated.");
        }

        ushort? format = null;
        int channels = 0;
        int sampleRate = 0;
        int bitsPerSample = 0;
        byte[]? sampleBytes = null;
        int offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            string chunkId = Encoding.ASCII.GetString(bytes, offset, 4);
            int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
            int dataOffset = offset + 8;
            if (chunkSize < 0 || dataOffset + chunkSize > bytes.Length)
            {
                throw new AssetImportException("Audio '" + path + "' has a truncated chunk.");
            }

            if (chunkId == "fmt ")
            {
                ReadFormatChunk(
                    bytes,
                    dataOffset,
                    chunkSize,
                    path,
                    out ushort readFormat,
                    out channels,
                    out sampleRate,
                    out bitsPerSample);
                format = readFormat;
            }
            else if (chunkId == "data")
            {
                sampleBytes = new byte[chunkSize];
                Array.Copy(bytes, dataOffset, sampleBytes, 0, chunkSize);
            }

            offset = dataOffset + chunkSize + (chunkSize % 2);
        }

        if (format is null)
        {
            throw new AssetImportException("Audio '" + path + "' is missing its fmt chunk.");
        }

        if (sampleBytes is null)
        {
            throw new AssetImportException("Audio '" + path + "' is missing its data chunk.");
        }

        if (channels <= 0 || sampleRate <= 0)
        {
            throw new AssetImportException("Audio '" + path + "' has invalid channel or sample-rate metadata.");
        }

        float[] samples = DecodeSamples(path, sampleBytes, format.Value, bitsPerSample);
        return new AudioClipData(channels, sampleRate, samples);
    }

    private static void ReadFormatChunk(
        byte[] bytes,
        int offset,
        int size,
        string path,
        out ushort format,
        out int channels,
        out int sampleRate,
        out int bitsPerSample)
    {
        if (size < 16)
        {
            throw new AssetImportException("Audio '" + path + "' has a truncated fmt chunk.");
        }

        format = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2));
        channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 2, 2));
        sampleRate = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
        bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 14, 2));
        if (format != PcmFormat && format != IeeeFloatFormat)
        {
            throw new AssetImportException(
                "Audio '" + path + "' uses unsupported WAVE format " + format + ".");
        }
    }

    private static float[] DecodeSamples(string path, byte[] bytes, ushort format, int bitsPerSample)
    {
        int bytesPerSample = bitsPerSample / 8;
        bool supported = format == IeeeFloatFormat
            ? bitsPerSample == 32
            : bitsPerSample is 8 or 16 or 24 or 32;
        if (!supported || bytesPerSample <= 0)
        {
            throw new AssetImportException(
                "Audio '" + path + "' uses unsupported " + bitsPerSample + "-bit samples.");
        }

        if (bytes.Length % bytesPerSample != 0)
        {
            throw new AssetImportException("Audio '" + path + "' has truncated sample data.");
        }

        int sampleCount = bytes.Length / bytesPerSample;
        float[] samples = new float[sampleCount];
        for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            int offset = sampleIndex * bytesPerSample;
            samples[sampleIndex] = format == IeeeFloatFormat
                ? BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(offset, 4))
                : DecodePcmSample(bytes, offset, bitsPerSample);
        }

        return samples;
    }

    private static float DecodePcmSample(byte[] bytes, int offset, int bitsPerSample)
    {
        return bitsPerSample switch
        {
            8 => (bytes[offset] - 128) / 128.0f,
            16 => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset, 2)) / 32768.0f,
            24 => ReadInt24(bytes, offset) / 8388608.0f,
            32 => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)) / 2147483648.0f,
            _ => throw new InvalidOperationException("Unsupported PCM sample width reached decoding.")
        };
    }

    private static int ReadInt24(byte[] bytes, int offset)
    {
        int value = bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
        if ((value & 0x800000) != 0)
        {
            value |= unchecked((int)0xff000000);
        }

        return value;
    }
}
