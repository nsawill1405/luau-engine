namespace LuauEngine.Assets;

public sealed record TextureData(int Width, int Height, byte[] Rgba8);

public sealed record MeshData(float[] Positions, float[] Normals, float[] TexCoords, uint[] Indices);

public sealed record AudioClipData(int Channels, int SampleRate, float[] Samples);

public sealed record ScriptSource(string Text);

public sealed record MaterialData(string BaseColor, AssetId? BaseTexture, double Roughness, double Metallic);
