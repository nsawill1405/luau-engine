using System.Globalization;
using LuauEngine.Rendering;
using LuauEngine.RenderScene;
using LuauEngine.Scene;

const int UsageExitCode = 2;
const int RenderFailedExitCode = 1;

SceneRenderOptions options;
try
{
    options = RenderSceneCommandLine.Parse(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return UsageExitCode;
}

SceneRenderReport report;
try
{
    report = SceneImageExporter.Export(options);
}
catch (Exception exception) when (exception is IOException
    or UnauthorizedAccessException
    or SceneSerializationException
    or RendererUnavailableException
    or InvalidOperationException)
{
    Console.Error.WriteLine("Render failed: " + exception.Message);
    return RenderFailedExitCode;
}

Console.WriteLine("Wrote " + report.OutputPath + " (" + report.Width + "x" + report.Height + ", " +
    report.BackendName + ", " + report.RenderMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms)");
foreach (string warning in report.Warnings)
{
    Console.WriteLine("warning: " + warning);
}

return 0;
