# Shaders and post-processing

Materials, mesh shaders, and fullscreen post-processing effects are plain text assets stored under `assets/`. Create them from the Assets browser `+ Create` menu or edit them directly in your external IDE (`.shader` and `.post` files are automatically associated with GLSL highlighting).

## Materials (`.material`)

Materials are strict JSON files with `formatVersion: 1`:

```json
{
  "formatVersion": 1,
  "baseColor": "#D9A441",
  "baseTexture": null,
  "roughness": 0.45,
  "metallic": 0.1,
  "shader": "b7c0e321-51a4-4f42-9c7e-2e5a9f701234"
}
```

Fields:

- `formatVersion`: must be `1`.
- `baseColor`: `#RRGGBB` hex string.
- `baseTexture`: `null` or the GUID of a `.png` texture asset.
- `roughness`: number from `0` to `1`.
- `metallic`: number from `0` to `1`.
- `shader` (optional): `null` to use the built-in lit shader, or the GUID of a `.shader` asset.

## Custom mesh shaders (`.shader`)

A `.shader` file contains a `#vertex` section and a `#fragment` section, each defining `void shader_main()`. The engine prepends all uniforms, vertex inputs, samplers, and lighting helpers automatically and compiles GLSL 450 through SPIR-V to Metal.

Example (`samples/coin-run/assets/shaders/checker.shader`):

```glsl
#vertex
void shader_main()
{
    vec4 worldPosition = World * vec4(Position, 1.0);
    fsWorldPosition = worldPosition.xyz;
    fsWorldNormal = (NormalMatrix * vec4(Normal, 0.0)).xyz;
    fsTexCoord = TexCoord;
    gl_Position = Projection * View * worldPosition;
}

#fragment
void shader_main()
{
    vec3 cell = floor(fsWorldPosition * 2.0);
    float parity = mod(cell.x + cell.y + cell.z, 2.0);
    vec3 a = vec3(1.0, 0.2, 0.8);
    vec3 b = vec3(0.1, 0.9, 1.0);
    OutColor = vec4(mix(a, b, parity), 1.0);
}
```

### Available uniforms (`DrawUniforms`)

Available in both `#vertex` and `#fragment`:

- `mat4 View`, `mat4 Projection`, `mat4 World`, `mat4 NormalMatrix`
- `vec4 BaseColor`, `vec4 CameraPosition`, `vec4 AmbientColor`
- `vec4 SunDirection` (`w > 0.5` when a directional sun exists), `vec4 SunColor`
- `vec4 PointPositions[4]` (`xyz` position, `w` radius), `vec4 PointColors[4]` (`rgb` color, `w` intensity)
- `vec4 LightCounts` (`x` = point light count, `y > 0.5` = shadow map enabled)
- `mat4 LightView`, `mat4 LightProjection`

### Vertex inputs and fragment varyings

- Vertex inputs: `vec3 Position`, `vec3 Normal`, `vec2 TexCoord`.
- Varyings (write in `#vertex`, read in `#fragment`): `vec3 fsWorldPosition`, `vec3 fsWorldNormal`, `vec2 fsTexCoord`.
- Fragment output: `vec4 OutColor`.

### Built-in fragment helpers

- `texture(sampler2D(BaseTexture, BaseSampler), vec2(fsTexCoord.x, 1.0 - fsTexCoord.y))`: samples the material texture (OBJ UVs have origin at bottom-left, texture rows start at top).
- `vec3 luau_lighting(vec3 worldPosition, vec3 normal)`: hemisphere ambient plus shadowed sun diffuse plus point lights.
- `vec3 luau_specular(vec3 worldPosition, vec3 normal)`: shadowed directional specular highlight.
- `float luau_shadow(vec3 worldPosition, vec3 normal)`: 3x3 PCF shadow factor (`1.0` lit, `0.0` shadowed).

If a custom shader fails to compile, the renderer logs a warning and falls back to the built-in lit shader instead of crashing the editor.

## Post-processing (`PostProcessingComponent` and `.post`)

Attach a `PostProcessingComponent` to an object that has a `CameraComponent` (via `+ Add Component` or the `Post FX` ribbon button).

Built-in grading and bloom parameters:

- `BloomThreshold` (default `0.85`): brightness cutoff for bloom extraction.
- `BloomIntensity` (default `0.0`): `0` disables bloom; values like `0.25` to `0.8` add a soft separable Gaussian glow.
- `VignetteStrength` (`0..1`, default `0.0`): darkens screen edges.
- `Brightness` (default `0.0`): additive offset after contrast.
- `Contrast` (default `1.0`): contrast around middle grey (`0.5`).
- `Saturation` (default `1.0`): `0` is grayscale, `1` is neutral.
- `PostEffectAssetId`: optional GUID of a `.post` fullscreen shader.

### Custom `.post` shaders

A `.post` file defines `void shader_main()` for a fullscreen fragment pass. Read the composited scene with `scene_color(fsUv)` (where `fsUv` is `0..1` with origin at top-left) and write `OutColor`. `Resolution` (`vec4`) is available in `PostUniforms`.

Example (`samples/coin-run/assets/postfx/warmth.post`):

```glsl
void shader_main()
{
    vec4 color = scene_color(fsUv);
    vec3 warm = color.rgb * vec3(1.12, 1.0, 0.82);
    float luma = dot(color.rgb, vec3(0.299, 0.587, 0.114));
    vec3 shadows = mix(vec3(0.0, 0.05, 0.09), vec3(0.0), clamp(luma * 2.0, 0.0, 1.0));
    OutColor = vec4(warm + shadows, color.a);
}
```
