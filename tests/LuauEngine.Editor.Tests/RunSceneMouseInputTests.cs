using System.Text.Json;
using LuauEngine.Assets;
using LuauEngine.RunScene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RunSceneMouseInputTests
{
    private const string ClickerSource = """
        local Clicker = {}

        function Clicker:update(dt)
            if input.mouse_pressed("left") then
                local x, y = input.mouse_position()
                local width, height = input.screen_size()
                log.info("click " .. x .. "," .. y .. " of " .. width .. "x" .. height)
            end

            local wheel = input.wheel()
            if wheel ~= 0 then
                log.info("wheel " .. wheel)
            end
        end

        return Clicker
        """;

    private const string InputJson = """
        [
          { "frame": 3, "move": [12, 34] },
          { "frame": 3, "mouse": "left", "down": true },
          { "frame": 4, "mouse": "left", "down": false },
          { "frame": 6, "wheel": -1 }
        ]
        """;

    [Fact]
    public void MouseEventsReachScriptsAndLogsCarryFrameNumbers()
    {
        using TempAssetProject project = new();
        string scenePath = WriteClickerProject(project);
        RunSceneOptions options = new(
            scenePath,
            Frames: 8,
            FramesPerSecond: 60,
            ProjectRoot: null,
            InputScriptPath: Path.Combine(project.AssetsPath, "input.json"),
            OutputPath: null,
            Width: 320,
            Height: 200);

        RunSceneReport report = SceneRunner.Run(options);

        Assert.Empty(report.ScriptErrors);
        // input script frames are zero-based and applied before that tick, so frame 3 lands in game frame 4
        ScriptLogMessage click = Assert.Single(report.ScriptLogs, entry => entry.Message.StartsWith("click"));
        Assert.Equal("click 12,34 of 320x200", click.Message);
        Assert.Equal(4, click.Frame);
        Assert.Equal(4, click.FixedStep);
        ScriptLogMessage wheel = Assert.Single(report.ScriptLogs, entry => entry.Message.StartsWith("wheel"));
        Assert.Equal("wheel -1", wheel.Message);
        Assert.Equal(7, wheel.Frame);

        string json = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"frame\":4", json);
        Assert.Contains("\"fixedStep\":4", json);
    }

    private static string WriteClickerProject(TempAssetProject project)
    {
        project.WriteAsset("scripts/clicker.luau", ClickerSource);
        AssetDatabase database = new(project.RootPath);
        database.Refresh();
        bool found = database.TryGetId("assets/scripts/clicker.luau", out AssetId scriptId);
        Assert.True(found);
        string scene = """
            {
              "formatVersion": 1,
              "objects": [
                {
                  "id": "4f1d2c8e-3b6a-4e0f-9a1d-7c2b5e8f9a01",
                  "parentId": null,
                  "name": "Clicker",
                  "components": [
                    {
                      "type": "transform",
                      "version": 1,
                      "data": {
                        "position": { "x": 0, "y": 0, "z": 0 },
                        "rotationDegrees": { "x": 0, "y": 0, "z": 0 },
                        "scale": { "x": 1, "y": 1, "z": 1 }
                      }
                    },
                    {
                      "type": "script",
                      "version": 1,
                      "data": { "scriptAssetId": "SCRIPT_ID" }
                    }
                  ]
                }
              ]
            }
            """;
        string scenePath = project.WriteAsset("scenes/main.scene", scene.Replace("SCRIPT_ID", scriptId.ToString()));
        project.WriteAsset("input.json", InputJson);
        return scenePath;
    }
}
