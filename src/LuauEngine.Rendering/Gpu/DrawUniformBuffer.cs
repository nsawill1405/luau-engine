using System.Runtime.InteropServices;
using Veldrid;

namespace LuauEngine.Rendering;

// one uniform buffer holding every draw's DrawUniforms, bound per draw with a dynamic offset.
// writing it once before recording avoids updating a uniform buffer between draws in one command list.
internal sealed class DrawUniformBuffer : IDisposable
{
    private const int InitialCapacity = 64;

    private readonly GraphicsDevice _device;
    private readonly ResourceLayout _layout;
    private readonly uint _stride;
    private DeviceBuffer _buffer;
    private ResourceSet _resourceSet;
    private int _capacity;

    public DrawUniformBuffer(GraphicsDevice device, ResourceLayout layout)
    {
        _device = device;
        _layout = layout;
        _stride = AlignUp(DrawUniforms.SizeInBytes, device.UniformBufferMinOffsetAlignment);
        _capacity = InitialCapacity;
        _buffer = CreateBuffer(_capacity);
        _resourceSet = CreateResourceSet(_buffer);
    }

    public ResourceSet ResourceSet => _resourceSet;

    public uint OffsetOf(int drawIndex)
    {
        return (uint)drawIndex * _stride;
    }

    public void Write(IReadOnlyList<DrawUniforms> draws)
    {
        if (draws.Count == 0)
        {
            return;
        }

        EnsureCapacity(draws.Count);
        byte[] bytes = new byte[draws.Count * _stride];
        for (int index = 0; index < draws.Count; index++)
        {
            DrawUniforms draw = draws[index];
            Span<byte> slot = bytes.AsSpan((int)OffsetOf(index), (int)DrawUniforms.SizeInBytes);
            MemoryMarshal.Write(slot, in draw);
        }

        _device.UpdateBuffer(_buffer, 0, bytes);
    }

    public void Dispose()
    {
        _resourceSet.Dispose();
        _buffer.Dispose();
    }

    private void EnsureCapacity(int drawCount)
    {
        if (drawCount <= _capacity)
        {
            return;
        }

        while (_capacity < drawCount)
        {
            _capacity *= 2;
        }

        _resourceSet.Dispose();
        _buffer.Dispose();
        _buffer = CreateBuffer(_capacity);
        _resourceSet = CreateResourceSet(_buffer);
    }

    private DeviceBuffer CreateBuffer(int capacity)
    {
        uint sizeInBytes = (uint)capacity * _stride;
        BufferDescription description = new(sizeInBytes, BufferUsage.UniformBuffer);
        return _device.ResourceFactory.CreateBuffer(description);
    }

    private ResourceSet CreateResourceSet(DeviceBuffer buffer)
    {
        DeviceBufferRange range = new(buffer, 0, DrawUniforms.SizeInBytes);
        ResourceSetDescription description = new(_layout, range);
        return _device.ResourceFactory.CreateResourceSet(description);
    }

    private static uint AlignUp(uint value, uint alignment)
    {
        uint remainder = value % alignment;
        if (remainder == 0)
        {
            return value;
        }

        return value + alignment - remainder;
    }
}
