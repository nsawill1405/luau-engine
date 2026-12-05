using System.Numerics;

namespace LuauEngine.Rendering;

// flattens overlay elements into non-indexed triangle vertices in framebuffer pixels, matching the
// mesh vertex layout (position, normal, texcoord) so the overlay pipeline can reuse it. rects emit
// uv 0,0 because they bind the white texture; every element starts a new draw at a vertex boundary.
internal static class OverlayPacker
{
    public const int FloatsPerVertex = 8;
    public const int VerticesPerQuad = 6;

    public static OverlayPackResult Pack(RenderOverlay overlay)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        List<float> vertices = new();
        List<OverlayDrawSpan> spans = new();
        uint vertexStart = 0;
        foreach (OverlayElement element in overlay.Elements)
        {
            uint vertexCount;
            object textureKey;
            if (element is OverlayRect rect)
            {
                EmitQuad(vertices, rect.X, rect.Y, rect.Width, rect.Height, 0f, 0f, 0f, 0f);
                vertexCount = VerticesPerQuad;
                textureKey = SceneRenderer.WhiteTextureKey;
            }
            else if (element is OverlayText text)
            {
                FontAtlas atlas = FontAtlas.Get(text.PixelSize);
                uint glyphVertices = 0;
                foreach (TextGlyph glyph in TextLayout.Layout(text.Text, text.PixelSize))
                {
                    EmitQuad(
                        vertices,
                        text.X + glyph.X,
                        text.Y + glyph.Y,
                        glyph.Width,
                        glyph.Height,
                        glyph.U0,
                        glyph.V0,
                        glyph.U1,
                        glyph.V1);
                    glyphVertices += VerticesPerQuad;
                }

                vertexCount = glyphVertices;
                textureKey = atlas;
            }
            else
            {
                throw new InvalidOperationException("Unknown overlay element type " + element.GetType().Name + ".");
            }

            if (vertexCount == 0)
            {
                continue;
            }

            spans.Add(new OverlayDrawSpan(textureKey, vertexStart, vertexCount, element.Color));
            vertexStart += vertexCount;
        }

        return new OverlayPackResult(vertices.ToArray(), spans);
    }

    // two triangles, wound clockwise like the other pipelines expect, uv already in texture space
    private static void EmitQuad(
        List<float> vertices,
        float x,
        float y,
        float width,
        float height,
        float u0,
        float v0,
        float u1,
        float v1)
    {
        Vector3 normal = new(0f, 0f, 1f);
        (float x, float y, float u, float v) topLeft = (x, y, u0, v0);
        (float x, float y, float u, float v) topRight = (x + width, y, u1, v0);
        (float x, float y, float u, float v) bottomLeft = (x, y + height, u0, v1);
        (float x, float y, float u, float v) bottomRight = (x + width, y + height, u1, v1);
        EmitVertex(vertices, topLeft, normal);
        EmitVertex(vertices, bottomLeft, normal);
        EmitVertex(vertices, topRight, normal);
        EmitVertex(vertices, topRight, normal);
        EmitVertex(vertices, bottomLeft, normal);
        EmitVertex(vertices, bottomRight, normal);
    }

    private static void EmitVertex(
        List<float> vertices,
        (float X, float Y, float U, float V) vertex,
        Vector3 normal)
    {
        vertices.Add(vertex.X);
        vertices.Add(vertex.Y);
        vertices.Add(0f);
        vertices.Add(normal.X);
        vertices.Add(normal.Y);
        vertices.Add(normal.Z);
        vertices.Add(vertex.U);
        vertices.Add(vertex.V);
    }
}

internal sealed record OverlayPackResult(float[] Vertices, IReadOnlyList<OverlayDrawSpan> Spans);

internal sealed record OverlayDrawSpan(object TextureKey, uint VertexStart, uint VertexCount, Vector4Color Color);
