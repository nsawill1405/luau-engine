using System.Numerics;
using System.Runtime.CompilerServices;

namespace LuauEngine.Rendering;

[InlineArray(RenderLights.MaxPointLights)]
internal struct PointLightArray
{
    private Vector4 _element;
}
