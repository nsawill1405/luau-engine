using Avalonia.Headless;
using LuauEngine.Editor.Headless;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(HeadlessEditorAppBuilder))]

namespace LuauEngine.Editor.Tests;

// avalonia keeps its services in process-wide statics, so headless sessions must never run side by side
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HeadlessEditorCollection
{
    public const string Name = "Headless editor";
}
