using System.Text.Encodings.Web;
using System.Text.Json;
using LuauEngine.Rendering;
using LuauEngine.RunScene;
using LuauEngine.Scene;

const int UsageExitCode = 2;
const int RunFailedExitCode = 1;

RunSceneOptions options;
try
{
    options = RunSceneCommandLine.Parse(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return UsageExitCode;
}

RunSceneReport report;
try
{
    report = SceneRunner.Run(options);
}
catch (Exception exception) when (exception is IOException
    or UnauthorizedAccessException
    or SceneSerializationException
    or FormatException
    or ArgumentException
    or RendererUnavailableException
    or InvalidOperationException)
{
    Console.Error.WriteLine("Run failed: " + exception.Message);
    return RunFailedExitCode;
}

JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};
Console.WriteLine(JsonSerializer.Serialize(report, jsonOptions));

// a system that threw was disabled mid-run, so the result is not trustworthy even though it finished
bool anySystemFailed = report.FailedSystems.Count > 0;
if (anySystemFailed)
{
    return RunFailedExitCode;
}

return 0;
