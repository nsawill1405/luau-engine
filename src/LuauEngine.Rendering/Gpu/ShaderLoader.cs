using System.Reflection;
using Veldrid;
using Veldrid.SPIRV;

namespace LuauEngine.Rendering;

internal static class ShaderLoader
{
    private const string ResourcePrefix = "LuauEngine.Rendering.Shaders.";
    private const string EntryPoint = "main";

    // compiles <name>.vert and <name>.frag from embedded GLSL, cross-compiled for the device backend
    public static Shader[] Load(ResourceFactory factory, string name)
    {
        byte[] vertexSource = ReadSource(name + ".vert");
        byte[] fragmentSource = ReadSource(name + ".frag");
        ShaderDescription vertex = new(ShaderStages.Vertex, vertexSource, EntryPoint);
        ShaderDescription fragment = new(ShaderStages.Fragment, fragmentSource, EntryPoint);
        return factory.CreateFromSpirv(vertex, fragment);
    }

    // compiles vertex and fragment glsl from memory, cross-compiled for the device backend;
    // used for author shaders and the assembled built-ins rather than embedded resources
    public static Shader[] Compile(ResourceFactory factory, string vertexSource, string fragmentSource)
    {
        byte[] vertex = System.Text.Encoding.UTF8.GetBytes(vertexSource);
        byte[] fragment = System.Text.Encoding.UTF8.GetBytes(fragmentSource);
        ShaderDescription vertexDescription = new(ShaderStages.Vertex, vertex, EntryPoint);
        ShaderDescription fragmentDescription = new(ShaderStages.Fragment, fragment, EntryPoint);
        return factory.CreateFromSpirv(vertexDescription, fragmentDescription);
    }

    private static byte[] ReadSource(string fileName)
    {
        Assembly assembly = typeof(ShaderLoader).Assembly;
        string resourceName = ResourcePrefix + fileName;
        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException("Shader resource '" + resourceName + "' is missing.");
        }

        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
