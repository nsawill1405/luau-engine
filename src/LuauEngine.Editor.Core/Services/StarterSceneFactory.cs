using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Services;

public static class StarterSceneFactory
{
    private const double CameraHeight = 4.0;
    private const double CameraDistance = -8.0;
    private const double PlayerHeight = 1.0;
    private const double GroundSize = 12.0;
    private const double DegreesPerRadian = 180.0 / Math.PI;
    private const double SunPitchDegrees = 50.0;
    private const double SunYawDegrees = -30.0;

    public static SceneDocument Create()
    {
        SceneDocument document = new();

        SceneObject camera = document.CreateObject("Main Camera");
        camera.AddComponent(new TransformComponent
        {
            Position = new Vector3(0.0, CameraHeight, CameraDistance),
            RotationDegrees = new Vector3(CameraPitchDegrees(), 0.0, 0.0)
        });
        camera.AddComponent(new CameraComponent());

        SceneObject sun = document.CreateObject("Sun");
        sun.AddComponent(new TransformComponent
        {
            RotationDegrees = new Vector3(SunPitchDegrees, SunYawDegrees, 0.0)
        });
        sun.AddComponent(new LightComponent { Kind = LightKind.Directional });

        SceneObject ground = document.CreateObject("Ground");
        ground.AddComponent(new TransformComponent { Scale = new Vector3(GroundSize, 1.0, GroundSize) });
        ground.AddComponent(new MeshRendererComponent());

        SceneObject player = document.CreateObject("Player");
        player.AddComponent(new TransformComponent { Position = new Vector3(0.0, PlayerHeight, 0.0) });
        player.AddComponent(new MeshRendererComponent());
        player.AddComponent(new ScriptComponent());

        SceneObject hud = document.CreateObject("HUD");
        hud.AddComponent(new TransformComponent());
        hud.AddComponent(new SpriteRendererComponent());

        return document;
    }

    // a positive X rotation tips the camera's forward (+Z) down, so this aims it from its height at the origin
    public static double CameraPitchDegrees()
    {
        double horizontalDistance = Math.Abs(CameraDistance);
        return Math.Atan2(CameraHeight, horizontalDistance) * DegreesPerRadian;
    }
}
