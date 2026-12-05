using System.Globalization;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Rendering;

namespace LuauEngine.RenderScene;

public static class RenderSceneCommandLine
{
    public const string Usage =
        "Usage: LuauEngine.RenderScene --scene <path.scene> --out <path.png> " +
        "[--width 1280] [--height 720] [--project <root>] [--grid] [--editor-camera]";

    public const int DefaultWidth = 1280;
    public const int DefaultHeight = 720;

    private const string SceneOption = "--scene";
    private const string OutputOption = "--out";
    private const string WidthOption = "--width";
    private const string HeightOption = "--height";
    private const string ProjectOption = "--project";
    private const string GridOption = "--grid";
    private const string EditorCameraOption = "--editor-camera";

    public static SceneRenderOptions Parse(IReadOnlyList<string> args)
    {
        string? scenePath = null;
        string? outputPath = null;
        string? projectRoot = null;
        int width = DefaultWidth;
        int height = DefaultHeight;
        bool drawGrid = false;
        bool useEditorCamera = false;

        int index = 0;
        while (index < args.Count)
        {
            string option = args[index];
            if (option == GridOption)
            {
                drawGrid = true;
                index += 1;
                continue;
            }

            if (option == EditorCameraOption)
            {
                useEditorCamera = true;
                index += 1;
                continue;
            }

            string value = ReadValue(args, index);
            switch (option)
            {
                case SceneOption:
                    scenePath = value;
                    break;
                case OutputOption:
                    outputPath = value;
                    break;
                case ProjectOption:
                    projectRoot = value;
                    break;
                case WidthOption:
                    width = ParseSize(option, value);
                    break;
                case HeightOption:
                    height = ParseSize(option, value);
                    break;
                default:
                    throw new ArgumentException("Unknown argument '" + option + "'. " + Usage);
            }

            index += 2;
        }

        string requiredScene = RequireExtension(SceneOption, scenePath, ".scene");
        string requiredOutput = RequireExtension(OutputOption, outputPath, ".png");
        RenderCamera? overrideCamera = null;
        if (useEditorCamera)
        {
            // the editor viewport's default view, so a render matches what a freshly opened editor shows
            EditorCamera editorCamera = new();
            overrideCamera = editorCamera.ToViewportCamera(width, height);
        }

        return new SceneRenderOptions(
            requiredScene,
            requiredOutput,
            width,
            height,
            projectRoot,
            drawGrid,
            overrideCamera);
    }

    private static string ReadValue(IReadOnlyList<string> args, int optionIndex)
    {
        bool hasValue = optionIndex + 1 < args.Count;
        if (!hasValue)
        {
            throw new ArgumentException(args[optionIndex] + " needs a value. " + Usage);
        }

        return args[optionIndex + 1];
    }

    private static int ParseSize(string option, string value)
    {
        bool parsed = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int size);
        bool inRange = size >= SceneImageExporter.MinimumSize && size <= SceneImageExporter.MaximumSize;
        if (!parsed || !inRange)
        {
            throw new ArgumentException(
                option + " must be a whole number from " + SceneImageExporter.MinimumSize +
                " to " + SceneImageExporter.MaximumSize + ".");
        }

        return size;
    }

    private static string RequireExtension(string option, string? path, string extension)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException(option + " is required. " + Usage);
        }

        bool hasExtension = path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
        if (!hasExtension)
        {
            throw new ArgumentException(option + " must point to a " + extension + " file.");
        }

        return path;
    }
}
