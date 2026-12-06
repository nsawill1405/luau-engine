using LuauEngine.Scene;

namespace LuauEngine.Assets;

public sealed record TextureData(int Width, int Height, byte[] Rgba8);

public sealed record MeshData(float[] Positions, float[] Normals, float[] TexCoords, uint[] Indices);

public sealed record AudioClipData(int Channels, int SampleRate, float[] Samples);

public sealed record ScriptSource(string Text);

public sealed record MaterialData(
    string BaseColor,
    AssetId? BaseTexture,
    double Roughness,
    double Metallic,
    AssetId? Shader);

// author code for one mesh shader: a #vertex and a #fragment section, each holding
// a shader_main() plus any helpers; the renderer wraps them with the engine decls
public sealed record ShaderData(string VertexSource, string FragmentSource);

// fragment body of one fullscreen post effect, entry point shader_main()
public sealed record PostEffectData(string FragmentSource);

// a scene subtree saved as a reusable asset; instantiated into documents by the editor
// and into live worlds by scene.spawn at runtime
public sealed record PrefabData(SceneDocument Document);
