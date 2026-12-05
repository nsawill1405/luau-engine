using System.Numerics;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.StackValidation;

internal static class SceneRenderingValidation
{
    private const string Name = "Scene rendering";
    private const int FrameSize = 64;
    private const int StarterWidth = 640;
    private const int StarterHeight = 360;
    private const int MinimumLitChannel = 120;
    private const int MaximumOtherChannel = 60;
    private const float GreenCubeX = 1.5f;
    private const string StarterScenePath = "samples/starter/assets/scenes/main.scene";
    private const string StarterProjectPath = "samples/starter";
    private const string StarterOutputPath = "artifacts/render/starter.png";

    public static ValidationResult Run()
    {
        try
        {
            string cubeDetails = RenderRedCube(out bool cubePassed);
            string starterDetails = RenderStarterScene(out bool starterPassed);
            string hudDetails = RenderHudText(out bool hudPassed);
            string details = cubeDetails + "; " + starterDetails + "; " + hudDetails;
            if (cubePassed && starterPassed && hudPassed)
            {
                return ValidationResult.Pass(Name, details);
            }

            return ValidationResult.Fail(Name, details);
        }
        catch (Exception exception)
        {
            return ValidationResult.Fail(Name, exception.ToString());
        }
    }

    // red unit cube at the origin and a green one at x = +1.5, camera at z = -4 looking +Z,
    // white sun travelling +Z from behind the camera. the world is left-handed, so +X is screen right.
    private static string RenderRedCube(out bool passed)
    {
        SceneDocument document = new();
        SceneObject camera = document.CreateObject("Camera");
        camera.AddComponent(new TransformComponent { Position = new SceneVector3(0.0, 0.0, -4.0) });
        camera.AddComponent(new CameraComponent());
        SceneObject sun = document.CreateObject("Sun");
        sun.AddComponent(new TransformComponent());
        sun.AddComponent(new LightComponent { Kind = LightKind.Directional, Color = "#FFFFFF", Intensity = 1.0 });

        RenderFrameRequest extracted = SceneRenderExtractor.Extract(
            document,
            assets: null,
            overrideCamera: null,
            FrameSize,
            FrameSize,
            drawGrid: false);
        Vector4 red = new(1f, 0f, 0f, 1f);
        Vector4 green = new(0f, 1f, 0f, 1f);
        Matrix4x4 greenWorld = Matrix4x4.CreateTranslation(GreenCubeX, 0f, 0f);
        RenderItem redCube = new(BuiltInMeshes.CubeKey, BuiltInMeshes.Cube, Matrix4x4.Identity, red, null, null);
        RenderItem greenCube = new(BuiltInMeshes.CubeKey, BuiltInMeshes.Cube, greenWorld, green, null, null);
        RenderFrameRequest request = extracted with { Items = new[] { redCube, greenCube } };

        using SceneRenderer renderer = new(FrameSize, FrameSize);
        RenderedFrame frame = renderer.Render(request);
        byte[] center = PixelAt(frame, FrameSize / 2, FrameSize / 2);
        byte[] corner = PixelAt(frame, 0, 0);
        byte[] expectedClear = ToBytes(request.ClearColor);
        Vector3 greenFaceCenter = new(GreenCubeX, 0f, -0.5f);
        int greenColumn = ProjectToColumn(request.Camera, greenFaceCenter, FrameSize);
        byte[] greenPixel = PixelAt(frame, greenColumn, FrameSize / 2);

        bool centerIsLitRed = center[0] > MinimumLitChannel && center[1] < MaximumOtherChannel &&
            center[2] < MaximumOtherChannel;
        // the sky gradient covers the background now, so the corner reads sky blue, not the clear color
        bool cornerIsSky = !corner.AsSpan().SequenceEqual(expectedClear) && corner[2] > corner[0];
        bool greenIsOnTheRight = greenColumn > FrameSize / 2;
        bool greenIsLitGreen = greenPixel[1] > MinimumLitChannel && greenPixel[0] < MaximumOtherChannel &&
            greenPixel[2] < MaximumOtherChannel;
        passed = centerIsLitRed && cornerIsSky && greenIsOnTheRight && greenIsLitGreen;
        return renderer.BackendName + ", center " + Describe(center) + ", corner " + Describe(corner) +
            " (clear " + Describe(expectedClear) + "), green cube at column " + greenColumn + " " +
            Describe(greenPixel);
    }

    // white "HUD 123" at the top-left of a 64x64 frame; enough glyph pixels must land in the box
    private static string RenderHudText(out bool passed)
    {
        SceneDocument document = new();
        SceneObject camera = document.CreateObject("Camera");
        camera.AddComponent(new TransformComponent { Position = new SceneVector3(0.0, 0.0, -4.0) });
        camera.AddComponent(new CameraComponent());
        RenderFrameRequest extracted = SceneRenderExtractor.Extract(
            document,
            assets: null,
            overrideCamera: null,
            FrameSize,
            FrameSize,
            drawGrid: false);
        RenderOverlay overlay = new(new OverlayElement[]
        {
            new OverlayText("HUD 123", 2f, 2f, 12, new Vector4Color(1f, 1f, 1f, 1f)),
        });
        RenderFrameRequest request = extracted with { Overlay = overlay };

        using SceneRenderer renderer = new(FrameSize, FrameSize);
        RenderedFrame frame = renderer.Render(request);
        byte[] expectedClear = ToBytes(request.ClearColor);
        int litPixels = 0;
        for (int y = 2; y < 18; y++)
        {
            for (int x = 2; x < 60; x++)
            {
                byte[] pixel = PixelAt(frame, x, y);
                bool isClear = pixel.AsSpan().SequenceEqual(expectedClear);
                if (!isClear)
                {
                    litPixels++;
                }
            }
        }

        const int minimumLitPixels = 40;
        passed = litPixels >= minimumLitPixels;
        return "hud text lit " + litPixels + " of the expected box pixels (need " + minimumLitPixels + ")";
    }

    private static string RenderStarterScene(out bool passed)
    {
        string repositoryRoot = FindRepositoryRoot();
        string outputPath = Path.Combine(repositoryRoot, StarterOutputPath);
        SceneRenderOptions options = new(
            Path.Combine(repositoryRoot, StarterScenePath),
            outputPath,
            StarterWidth,
            StarterHeight,
            Path.Combine(repositoryRoot, StarterProjectPath),
            DrawGrid: true);
        SceneRenderReport report = SceneImageExporter.Export(options);
        long fileBytes = new FileInfo(report.OutputPath).Length;
        passed = fileBytes > 0;
        return "starter scene written to " + StarterOutputPath + " (" + fileBytes + " bytes)";
    }

    private static int ProjectToColumn(RenderCamera camera, Vector3 worldPoint, int frameWidth)
    {
        Matrix4x4 viewProjection = camera.View * camera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(worldPoint, 1f), viewProjection);
        float ndcX = clip.X / clip.W;
        float column = (ndcX + 1f) * 0.5f * frameWidth;
        return Math.Clamp((int)column, 0, frameWidth - 1);
    }

    private static byte[] PixelAt(RenderedFrame frame, int x, int y)
    {
        int offset = ((y * frame.Width) + x) * 4;
        return frame.RgbaPixels.AsSpan(offset, 4).ToArray();
    }

    private static byte[] ToBytes(Vector4 color)
    {
        return new[]
        {
            ToByte(color.X),
            ToByte(color.Y),
            ToByte(color.Z),
            ToByte(color.W)
        };
    }

    private static byte ToByte(float channel)
    {
        float scaled = MathF.Round(Math.Clamp(channel, 0f, 1f) * 255f);
        return (byte)scaled;
    }

    private static string Describe(byte[] pixel)
    {
        return pixel[0] + "," + pixel[1] + "," + pixel[2] + "," + pixel[3];
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            bool hasSolution = File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln"));
            if (hasSolution)
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln above " + AppContext.BaseDirectory + ".");
    }
}
