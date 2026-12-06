using System.Numerics;
using System.Runtime.CompilerServices;

namespace LuauEngine.Rendering;

[InlineArray(RenderLights.MaxSpotLights)]
internal struct SpotLightArray
{
    private Vector4 _element;
}
