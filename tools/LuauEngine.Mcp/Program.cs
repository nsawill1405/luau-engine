using LuauEngine.Editor.Headless;
using LuauEngine.Mcp;
using LuauEngine.Mcp.Workspace;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// stdout carries the protocol, so stray console writes from any library go to stderr instead
TextWriter protocolSafeOut = Console.Error;
Console.SetOut(protocolSafeOut);

WorkspaceRoot workspaceRoot = McpCommandLine.ParseWorkspaceRoot(args, Directory.GetCurrentDirectory());

HostApplicationBuilderSettings settings = new()
{
    DisableDefaults = true
};
HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(settings);
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(workspaceRoot);
builder.Services.AddSingleton<EditorSnapshotRenderer>();
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

IHost host = builder.Build();
await host.RunAsync();
