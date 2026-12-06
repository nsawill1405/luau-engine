using System.Text.Json.Serialization;

namespace LuauEngine.Scene;

public sealed class LightComponent : EngineComponent
{
    public const double DefaultInnerConeAngleDegrees = 20.0;

    public const double DefaultOuterConeAngleDegrees = 35.0;

    public LightKind Kind { get; set; } = LightKind.Directional;

    public string Color { get; set; } = "#FFFFFF";

    public double Intensity { get; set; } = 1.0;

    [JsonIgnore]
    public double InnerConeAngleDegrees { get; set; } = DefaultInnerConeAngleDegrees;

    [JsonIgnore]
    public double OuterConeAngleDegrees { get; set; } = DefaultOuterConeAngleDegrees;

    // serialized only for spot lights or non-default values; older scenes omit them entirely
    [JsonInclude]
    [JsonPropertyName("innerConeAngleDegrees")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? InnerConeAngleDegreesSerialized
    {
        get => Kind == LightKind.Spot || InnerConeAngleDegrees != DefaultInnerConeAngleDegrees
            ? InnerConeAngleDegrees
            : null;
        private set => InnerConeAngleDegrees = value ?? DefaultInnerConeAngleDegrees;
    }

    [JsonInclude]
    [JsonPropertyName("outerConeAngleDegrees")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? OuterConeAngleDegreesSerialized
    {
        get => Kind == LightKind.Spot || OuterConeAngleDegrees != DefaultOuterConeAngleDegrees
            ? OuterConeAngleDegrees
            : null;
        private set => OuterConeAngleDegrees = value ?? DefaultOuterConeAngleDegrees;
    }

    public override EngineComponent Clone()
    {
        return new LightComponent
        {
            Kind = Kind,
            Color = Color,
            Intensity = Intensity,
            InnerConeAngleDegrees = InnerConeAngleDegrees,
            OuterConeAngleDegrees = OuterConeAngleDegrees
        };
    }
}
