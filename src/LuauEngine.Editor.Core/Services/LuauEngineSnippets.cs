namespace LuauEngine.Editor.Core.Services;

public static class LuauEngineSnippets
{
    public const string CodeSnippetsJson =
        """
        {
          "Luau Engine Script Component": {
            "scope": "luau,lua",
            "prefix": "le-script",
            "description": "Create a Luau Engine script component with start and update hooks",
            "body": [
              "local ${1:component}: ScriptComponent = {}",
              "",
              "function ${1:component}:start()",
              "\t$2",
              "end",
              "",
              "function ${1:component}:update(dt: number)",
              "\t$0",
              "end",
              "",
              "return ${1:component}"
            ]
          },
          "Luau Engine Fixed Update": {
            "scope": "luau,lua",
            "prefix": "le-fixed",
            "description": "Add a fixed_update physics timestep callback",
            "body": [
              "function ${1:component}:fixed_update(dt: number)",
              "\t$0",
              "end"
            ]
          },
          "Luau Engine Trigger Entered": {
            "scope": "luau,lua",
            "prefix": "le-trigger",
            "description": "Add an on_trigger_entered physics callback",
            "body": [
              "function ${1:component}:on_trigger_entered(other: EntityId)",
              "\t$0",
              "end"
            ]
          },
          "Luau Engine Contact Began": {
            "scope": "luau,lua",
            "prefix": "le-contact",
            "description": "Add an on_contact_began collision callback",
            "body": [
              "function ${1:component}:on_contact_began(other: EntityId)",
              "\t$0",
              "end"
            ]
          },
          "Luau Engine Raycast": {
            "scope": "luau,lua",
            "prefix": "le-raycast",
            "description": "Perform a 3D physics raycast",
            "body": [
              "local hit, point, normal, dist = physics.raycast(${1:origin}, ${2:direction}, ${3:100})",
              "if hit then",
              "\t$0",
              "end"
            ]
          },
          "Luau Engine HUD Text": {
            "scope": "luau,lua",
            "prefix": "le-hud",
            "description": "Draw immediate-mode HUD text inside update()",
            "body": [
              "ui.color(${1:1}, ${2:1}, ${3:1}, ${4:1})",
              "ui.text(${5:\"Score: 0\"}, ${6:20}, ${7:20}, ${8:28}, \"${9|top_left,center,top_right,bottom_left|}\")"
            ]
          },
          "Luau Engine ScreenGui Button": {
            "scope": "luau,lua",
            "prefix": "le-button",
            "description": "Handle hover and click on a ScreenGui TextButton entity",
            "body": [
              "local hovered = ui.is_hovered(self.entity)",
              "ui.set_bg_color(self.entity, if hovered then \"#1D8CFF\" else \"#0077FF\")",
              "if ui.is_clicked(self.entity) then",
              "\t$0",
              "end"
            ]
          },
          "Luau Engine Sprite Animation": {
            "scope": "luau,lua",
            "prefix": "le-anim",
            "description": "Play or switch a sprite animation clip",
            "body": [
              "animation.play(self.entity, \"${1:run}\")"
            ]
          },
          "Luau Engine Animation State": {
            "scope": "luau,lua",
            "prefix": "le-animstate",
            "description": "Drive a sprite animation state machine from movement speed",
            "body": [
              "local move = input.axis(\"${1:move}\")",
              "animation.set_parameter(self.entity, \"speed\", vector.magnitude(move))",
              "$0"
            ]
          },
          "Luau Engine Net Sync": {
            "scope": "luau,lua",
            "prefix": "le-sync",
            "description": "Declare synced script fields inside start() for co-op & host migration",
            "body": [
              "net.sync(self, \"${1:field_name}\")"
            ]
          },
          "Luau Engine Custom Shader": {
            "scope": "glsl",
            "prefix": "le-shader",
            "description": "Create a custom mesh .shader with vertex and fragment shader_main()",
            "body": [
              "#vertex",
              "void shader_main()",
              "{",
              "    vec4 worldPosition = World * vec4(Position, 1.0);",
              "    fsWorldPosition = worldPosition.xyz;",
              "    fsWorldNormal = (NormalMatrix * vec4(Normal, 0.0)).xyz;",
              "    fsTexCoord = TexCoord;",
              "    gl_Position = Projection * View * worldPosition;",
              "}",
              "",
              "#fragment",
              "void shader_main()",
              "{",
              "    vec4 base = SampleBaseColor(fsTexCoord);",
              "    $0",
              "    OutColor = base;",
              "}"
            ]
          },
          "Luau Engine Post-Processing Effect": {
            "scope": "glsl",
            "prefix": "le-post",
            "description": "Create a fullscreen .post effect reading scene_color(fsUv)",
            "body": [
              "void shader_main()",
              "{",
              "    vec4 color = scene_color(fsUv);",
              "    $0",
              "    OutColor = color;",
              "}"
            ]
          }
        }
        """;
}
