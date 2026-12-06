using System.Numerics;
using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

public sealed partial class SceneRenderer
{
    // items take the first draw slots, sprites follow in their sorted order, the grid takes the last slot
    private static List<DrawUniforms> BuildDrawUniforms(
        DrawUniforms frame,
        IReadOnlyList<RenderItem> items,
        IReadOnlyList<RenderSprite> sortedSprites)
    {
        List<DrawUniforms> draws = new(items.Count + sortedSprites.Count + 1);
        foreach (RenderItem item in items)
        {
            draws.Add(DrawUniformsBuilder.ForObject(frame, item.World, item.BaseColor));
        }

        foreach (RenderSprite sprite in sortedSprites)
        {
            Matrix4x4 size = Matrix4x4.CreateScale(sprite.SizeWorldUnits.X, sprite.SizeWorldUnits.Y, 1f);
            Matrix4x4 world = size * sprite.World;
            DrawUniforms spriteDraw = DrawUniformsBuilder.ForObject(frame, world, sprite.Tint);
            spriteDraw.TextureRect = sprite.SourceRect;
            draws.Add(spriteDraw);
        }

        draws.Add(DrawUniformsBuilder.ForObject(frame, Matrix4x4.Identity, Vector4.One));
        return draws;
    }

    // uploads everything before recording so no buffer a recorded draw uses is replaced mid-frame
    private List<PreparedDraw> PrepareDraws(IReadOnlyList<RenderItem> items, IReadOnlyList<RenderSprite> sortedSprites)
    {
        FrameKeyGuard keyGuard = new();
        List<PreparedDraw> prepared = new(items.Count + sortedSprites.Count);
        foreach (RenderItem item in items)
        {
            keyGuard.Check(item.MeshKey, item.Mesh);
            GpuMesh mesh = _meshes.Get(item.MeshKey, item.Mesh);
            GpuTexture texture = ResolveTexture(item.TextureKey, item.Texture, keyGuard);
            prepared.Add(new PreparedDraw(mesh, texture));
        }

        foreach (RenderSprite sprite in sortedSprites)
        {
            GpuMesh quad = _meshes.Get(BuiltInMeshes.QuadKey, BuiltInMeshes.Quad);
            keyGuard.Check(sprite.TextureKey, sprite.Texture);
            GpuTexture texture = _textures.Get(sprite.TextureKey, sprite.Texture);
            prepared.Add(new PreparedDraw(quad, texture));
        }

        return prepared;
    }

    private GpuTexture ResolveTexture(object? key, TextureData? texture, FrameKeyGuard keyGuard)
    {
        if (key is null || texture is null)
        {
            return _textures.Get(WhiteTextureKey, WhiteTexture);
        }

        keyGuard.Check(key, texture);
        return _textures.Get(key, texture);
    }

    // overlay elements draw in order after sprites; uniform slots and textures were prepared with the frame
    private void RecordOverlay(OverlayPackResult pack, int firstOverlaySlot)
    {
        if (pack.Spans.Count == 0)
        {
            return;
        }

        EnsureOverlayVertexBuffer(pack.Vertices.Length);
        _device.UpdateBuffer(_overlayVertexBuffer, 0, pack.Vertices);

        _commands.SetPipeline(_pipelines.Overlay);
        _commands.SetVertexBuffer(0, _overlayVertexBuffer);
        for (int spanIndex = 0; spanIndex < pack.Spans.Count; spanIndex++)
        {
            OverlayDrawSpan span = pack.Spans[spanIndex];
            uint[] dynamicOffsets = { _drawUniforms.OffsetOf(firstOverlaySlot + spanIndex) };
            _commands.SetGraphicsResourceSet(0, _drawUniforms.ResourceSet, dynamicOffsets);
            GpuTexture texture = span.TextureKey is FontAtlas atlas
                ? _textures.Get(atlas, atlas.Texture)
                : _textures.Get(WhiteTextureKey, WhiteTexture);
            _commands.SetGraphicsResourceSet(1, texture.TextureSet);
            _commands.Draw(span.VertexCount, instanceCount: 1, vertexStart: span.VertexStart, instanceStart: 0);
        }
    }

    // textures upload before recording, like meshes, so no recorded draw references a replaced texture
    private void PrepareOverlayTextures(OverlayPackResult pack)
    {
        foreach (OverlayDrawSpan span in pack.Spans)
        {
            if (span.TextureKey is FontAtlas atlas)
            {
                _textures.Get(atlas, atlas.Texture);
            }
        }
    }

    private void EnsureOverlayVertexBuffer(int floatCount)
    {
        if (_overlayVertexBuffer is not null && floatCount <= _overlayVertexCapacity)
        {
            return;
        }

        _overlayVertexBuffer?.Dispose();
        int capacity = Math.Max(floatCount, 4096);
        _overlayVertexBuffer = _device.ResourceFactory.CreateBuffer(
            new BufferDescription((uint)(capacity * sizeof(float)), BufferUsage.VertexBuffer));
        _overlayVertexCapacity = capacity;
    }

    private void RecordDraws(
        IReadOnlyList<PreparedDraw> draws,
        int firstDrawIndex,
        int drawCount,
        Pipeline pipeline,
        ResourceSet? shadowSet,
        int uniformSlotBase = -1,
        bool bindTexture = true)
    {
        if (drawCount == 0)
        {
            return;
        }

        _commands.SetPipeline(pipeline);
        if (shadowSet is not null)
        {
            _commands.SetGraphicsResourceSet(2, shadowSet);
        }

        for (int drawIndex = firstDrawIndex; drawIndex < firstDrawIndex + drawCount; drawIndex++)
        {
            int slot = uniformSlotBase >= 0
                ? uniformSlotBase + (drawIndex - firstDrawIndex)
                : drawIndex;
            RecordOneDraw(draws, drawIndex, slot, bindTexture);
        }
    }

    // same as the ranged overload but following explicit indices, for draws grouped by pipeline
    private void RecordDrawsByIndex(
        IReadOnlyList<PreparedDraw> draws,
        IReadOnlyList<int> drawIndices,
        Pipeline pipeline,
        ResourceSet? shadowSet)
    {
        if (drawIndices.Count == 0)
        {
            return;
        }

        _commands.SetPipeline(pipeline);
        if (shadowSet is not null)
        {
            _commands.SetGraphicsResourceSet(2, shadowSet);
        }

        foreach (int drawIndex in drawIndices)
        {
            RecordOneDraw(draws, drawIndex, drawIndex, bindTexture: true);
        }
    }

    private void RecordOneDraw(IReadOnlyList<PreparedDraw> draws, int drawIndex, int uniformSlot, bool bindTexture)
    {
        PreparedDraw draw = draws[drawIndex];
        uint[] dynamicOffsets = { _drawUniforms.OffsetOf(uniformSlot) };
        _commands.SetGraphicsResourceSet(0, _drawUniforms.ResourceSet, dynamicOffsets);
        if (bindTexture)
        {
            _commands.SetGraphicsResourceSet(1, draw.Texture.TextureSet);
        }
        _commands.SetVertexBuffer(0, draw.Mesh.VertexBuffer);
        _commands.SetIndexBuffer(draw.Mesh.IndexBuffer, IndexFormat.UInt32);
        _commands.DrawIndexed(draw.Mesh.IndexCount);
    }

    // the gradient sky fills whatever geometry does not cover, so it draws first with no depth interaction
    private void RecordSky(int gridDrawIndex)
    {
        uint[] dynamicOffsets = { _drawUniforms.OffsetOf(gridDrawIndex) };
        _commands.SetPipeline(_pipelines.Sky);
        _commands.SetGraphicsResourceSet(0, _drawUniforms.ResourceSet, dynamicOffsets);
        _commands.SetVertexBuffer(0, _skyVertexBuffer);
        _commands.Draw(3);
    }

    private void RecordGrid(int gridDrawIndex)
    {
        uint[] dynamicOffsets = { _drawUniforms.OffsetOf(gridDrawIndex) };
        _commands.SetPipeline(_pipelines.Grid);
        _commands.SetGraphicsResourceSet(0, _drawUniforms.ResourceSet, dynamicOffsets);
        _commands.SetVertexBuffer(0, _gridVertexBuffer);
        _commands.Draw(_gridVertexCount);
    }
}
