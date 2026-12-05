using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// post effects for one frame, extracted from the camera's post processing component;
// null on the request means the frame composites straight to the output
public sealed record RenderPost(
    float BloomThreshold,
    float BloomIntensity,
    float VignetteStrength,
    float Brightness,
    float Contrast,
    float Saturation)
{
    // custom fullscreen effect source; null when the camera has none or it failed to load
    public object? EffectKey { get; init; }

    public PostEffectData? Effect { get; init; }

    public bool HasBloom => BloomIntensity > 0.0001f;

    public bool HasGrading =>
        VignetteStrength > 0.0001f ||
        Brightness != 0.0f ||
        Contrast != 1.0f ||
        Saturation != 1.0f;

    public bool HasEffect => Effect is not null;

    public bool AnythingEnabled => HasBloom || HasGrading || HasEffect;
}
