namespace LuauEngine.Scene;

// runtime-only tint multiplied into a renderer's base color; scripts set it through render.set_color.
// the scene validator rejects it in saved scenes, like the other runtime-generated components.
public sealed class ColorTintComponent : EngineComponent
{
    public Vector3 Color { get; set; } = Vector3.One;

    public override EngineComponent Clone()
    {
        return new ColorTintComponent
        {
            Color = Color
        };
    }
}
