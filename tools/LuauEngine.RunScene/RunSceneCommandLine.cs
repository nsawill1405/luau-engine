using System.Globalization;
using LuauEngine.Rendering;

namespace LuauEngine.RunScene;

public static class RunSceneCommandLine
{
    public const string Usage =
        "Usage: LuauEngine.RunScene --scene <path.scene> --frames <n> [--fps 60] [--project <root>] " +
        "[--input <script.json>] [--out <path.png>] [--width 1280] [--height 720]";

    public const int DefaultFramesPerSecond = 60;
    public const int MaximumFramesPerSecond = 1000;
    public const int MaximumFrames = 100_000;
    public const int DefaultWidth = 1280;
    public const int DefaultHeight = 720;

    private const string SceneOption = "--scene";
    private const string FramesOption = "--frames";
    private const string FpsOption = "--fps";
    private const string ProjectOption = "--project";
    private const string InputOption = "--input";
    private const string OutputOption = "--out";
    private const string WidthOption = "--width";
    private const string HeightOption = "--height";

    public static RunSceneOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? scenePath = null;
        int? frames = null;
        int framesPerSecond = DefaultFramesPerSecond;
        string? projectRoot = null;
        string? inputScriptPath = null;
        string? outputPath = null;
        int width = DefaultWidth;
        int height = DefaultHeight;

        for (int index = 0; index < args.Count; index += 2)
        {
            string option = args[index];
            string value = ReadValue(args, index);
            switch (option)
            {
                case SceneOption:
                    scenePath = value;
                    break;
                case FramesOption:
                    frames = ParseWholeNumber(option, value, 1, MaximumFrames);
                    break;
                case FpsOption:
                    framesPerSecond = ParseWholeNumber(option, value, 1, MaximumFramesPerSecond);
                    break;
                case ProjectOption:
                    projectRoot = value;
                    break;
                case InputOption:
                    inputScriptPath = value;
                    break;
                case OutputOption:
                    outputPath = RequireExtension(option, value, ".png");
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
        }

        if (scenePath is null)
        {
            throw new ArgumentException(SceneOption + " is required. " + Usage);
        }

        if (frames is not int requiredFrames)
        {
            throw new ArgumentException(FramesOption + " is required. " + Usage);
        }

        string requiredScene = RequireExtension(SceneOption, scenePath, ".scene");
        return new RunSceneOptions(
            requiredScene,
            requiredFrames,
            framesPerSecond,
            projectRoot,
            inputScriptPath,
            outputPath,
            width,
            height);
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
        return ParseWholeNumber(option, value, SceneImageExporter.MinimumSize, SceneImageExporter.MaximumSize);
    }

    private static int ParseWholeNumber(string option, string value, int minimum, int maximum)
    {
        bool parsed = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number);
        bool inRange = number >= minimum && number <= maximum;
        if (!parsed || !inRange)
        {
            throw new ArgumentException(
                option + " must be a whole number from " + minimum + " to " + maximum + ".");
        }

        return number;
    }

    private static string RequireExtension(string option, string path, string extension)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException(option + " needs a path. " + Usage);
        }

        bool hasExtension = path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
        if (!hasExtension)
        {
            throw new ArgumentException(option + " must point to a " + extension + " file.");
        }

        return path;
    }
}
