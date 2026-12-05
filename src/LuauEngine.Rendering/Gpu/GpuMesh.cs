using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

internal sealed class GpuMesh : IDisposable
{
    public GpuMesh(MeshData source, DeviceBuffer vertexBuffer, DeviceBuffer indexBuffer, uint indexCount)
    {
        Source = source;
        VertexBuffer = vertexBuffer;
        IndexBuffer = indexBuffer;
        IndexCount = indexCount;
    }

    public MeshData Source { get; }

    public DeviceBuffer VertexBuffer { get; }

    public DeviceBuffer IndexBuffer { get; }

    public uint IndexCount { get; }

    public void Dispose()
    {
        IndexBuffer.Dispose();
        VertexBuffer.Dispose();
    }
}
