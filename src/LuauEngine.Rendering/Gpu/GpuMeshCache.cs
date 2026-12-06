using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

internal sealed class GpuMeshCache : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<object, GpuMesh> _meshes = new();

    public GpuMeshCache(GraphicsDevice device)
    {
        _device = device;
    }

    public int Count => _meshes.Count;

    public GpuMesh Get(object key, MeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(mesh);
        if (_meshes.TryGetValue(key, out GpuMesh? cached))
        {
            if (ReferenceEquals(cached.Source, mesh))
            {
                return cached;
            }

            cached.Dispose();
            _meshes.Remove(key);
        }

        GpuMesh uploaded = Upload(mesh);
        _meshes.Add(key, uploaded);
        return uploaded;
    }

    public void Clear()
    {
        DisposeEntries();
    }

    public void Dispose()
    {
        DisposeEntries();
    }

    private void DisposeEntries()
    {
        foreach (GpuMesh mesh in _meshes.Values)
        {
            mesh.Dispose();
        }

        _meshes.Clear();
    }

    private GpuMesh Upload(MeshData mesh)
    {
        float[] vertices = MeshVertexPacker.Pack(mesh);
        uint vertexBytes = (uint)(vertices.Length * sizeof(float));
        uint indexBytes = (uint)(mesh.Indices.Length * sizeof(uint));
        ResourceFactory factory = _device.ResourceFactory;
        DeviceBuffer vertexBuffer = factory.CreateBuffer(new BufferDescription(vertexBytes, BufferUsage.VertexBuffer));
        DeviceBuffer indexBuffer = factory.CreateBuffer(new BufferDescription(indexBytes, BufferUsage.IndexBuffer));
        _device.UpdateBuffer(vertexBuffer, 0, vertices);
        _device.UpdateBuffer(indexBuffer, 0, mesh.Indices);
        return new GpuMesh(mesh, vertexBuffer, indexBuffer, (uint)mesh.Indices.Length);
    }
}
