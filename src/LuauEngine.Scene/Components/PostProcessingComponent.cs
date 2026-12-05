namespace LuauEngine.Scene;

// camera-side post effects; zero intensity or strength switches an effect off
public sealed class PostProcessingComponent : EngineComponent
{
    // brightness a pixel needs before it feeds the bloom blur, in linear-ish 0..n
    public double BloomThreshold { get; set; } = 1.0;

    // how much of the blurred glow adds back onto the scene; zero means no bloom
    public double BloomIntensity { get; set; } = 0.0;

    // edge darkening from 0 (off) to 1 (heavy)
    public double VignetteStrength { get; set; } = 0.0;

    // flat lift added after everything else, negative dims
    public double Brightness { get; set; } = 0.0;

    // multiplier around middle grey, 1 leaves contrast alone
    public double Contrast { get; set; } = 1.0;

    // color multiplier, 0 goes black and white, 1 keeps the scene as it is
    public double Saturation { get; set; } = 1.0;

    // optional custom fullscreen effect asset (.post), runs before bloom and grading
    public string PostEffectAssetId { get; set; } = string.Empty;

    public override EngineComponent Clone()
    {
        return new PostProcessingComponent
        {
            BloomThreshold = BloomThreshold,
            BloomIntensity = BloomIntensity,
            VignetteStrength = VignetteStrength,
            Brightness = Brightness,
            Contrast = Contrast,
            Saturation = Saturation,
            PostEffectAssetId = PostEffectAssetId
        };
    }
}
