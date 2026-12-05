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
    // checkerboard in world space, deliberately unlit: proves the custom path end to end
    vec3 cell = floor(fsWorldPosition * 2.0);
    float parity = mod(cell.x + cell.y + cell.z, 2.0);
    vec3 a = vec3(1.0, 0.2, 0.8);
    vec3 b = vec3(0.1, 0.9, 1.0);
    OutColor = vec4(mix(a, b, parity), 1.0);
}
