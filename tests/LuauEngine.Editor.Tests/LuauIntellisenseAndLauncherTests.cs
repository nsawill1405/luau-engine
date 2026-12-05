using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class LuauIntellisenseAndLauncherTests
{
    [Fact]
    public void WorkspaceConfiguratorGeneratesLuauLspFilesAndPreservesUserSettings()
    {
        using TempAssetProject project = new();
        Directory.CreateDirectory(Path.Combine(project.RootPath, ".vscode"));
        File.WriteAllText(
            Path.Combine(project.RootPath, ".vscode", "settings.json"),
            "{ \"editor.tabSize\": 4, \"files.associations\": { \"*.custom\": \"plaintext\" } }\n");

        LuauWorkspaceConfigurator.EnsureWorkspaceConfigured(project.RootPath);

        string dtsPath = Path.Combine(project.RootPath, ".luau-engine", "luau-engine.d.luau");
        string docsPath = Path.Combine(project.RootPath, ".luau-engine", "luau-engine.docs.json");
        string luauRcPath = Path.Combine(project.RootPath, ".luaurc");
        string settingsPath = Path.Combine(project.RootPath, ".vscode", "settings.json");
        string extensionsPath = Path.Combine(project.RootPath, ".vscode", "extensions.json");

        Assert.True(File.Exists(dtsPath));
        Assert.True(File.Exists(docsPath));
        Assert.True(File.Exists(luauRcPath));
        Assert.True(File.Exists(settingsPath));
        Assert.True(File.Exists(extensionsPath));

        string dts = File.ReadAllText(dtsPath);
        string[] expectedNamespaces =
        [
            "declare transform:",
            "declare input:",
            "declare time:",
            "declare physics:",
            "declare physics2d:",
            "declare audio:",
            "declare scene:",
            "declare state:",
            "declare render:",
            "declare ui:",
            "declare net:",
            "declare log:"
        ];
        foreach (string expected in expectedNamespaces)
        {
            Assert.Contains(expected, dts);
        }

        JsonObject docs = JsonNode.Parse(File.ReadAllText(docsPath))!.AsObject();
        Assert.True(docs.ContainsKey("@luau-engine/global/transform.get_position"));
        Assert.True(docs.ContainsKey("@luau-engine/global/net.sync"));
        Assert.True(docs.ContainsKey("@luau-engine/global/ui.text"));

        JsonObject settings = JsonNode.Parse(File.ReadAllText(settingsPath))!.AsObject();
        Assert.Equal(4, settings["editor.tabSize"]!.GetValue<int>());
        Assert.Equal("standard", settings["luau-lsp.platform.type"]!.GetValue<string>());
        Assert.False(settings["luau-lsp.types.roblox"]!.GetValue<bool>());
        Assert.Equal(
            LuauWorkspaceConfigurator.TypeDefinitionsRelativePath,
            settings["luau-lsp.types.definitionFiles"]!["@luau-engine"]!.GetValue<string>());
        Assert.Equal("plaintext", settings["files.associations"]!["*.custom"]!.GetValue<string>());
        Assert.Equal("glsl", settings["files.associations"]!["*.shader"]!.GetValue<string>());

        // existing .luaurc should never be overwritten
        File.WriteAllText(luauRcPath, "{ \"languageMode\": \"strict\" }\n");
        LuauWorkspaceConfigurator.EnsureWorkspaceConfigured(project.RootPath);
        Assert.Contains("strict", File.ReadAllText(luauRcPath));
    }

    [Fact]
    public void OpeningSceneInProjectAutoConfiguresLuauIntelliSenseWorkspace()
    {
        using TempAssetProject project = new();
        SceneDocument scene = new();
        scene.CreateObject("HeroPlayer").AddComponent(new TransformComponent());
        string scenePath = Path.Combine(project.RootPath, "assets", "scenes", "main.scene");
        project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(scene));

        MainWindowViewModel viewModel = new(
            new FakeSceneFileDialog(),
            externalEditorLauncher: new FakeExternalEditorLauncher());
        viewModel.OpenScenePath(scenePath);

        string dtsPath = Path.Combine(project.RootPath, ".luau-engine", "luau-engine.d.luau");
        string snippetsPath = Path.Combine(project.RootPath, ".vscode", "luau-engine.code-snippets");
        Assert.True(File.Exists(dtsPath));
        Assert.True(File.Exists(Path.Combine(project.RootPath, ".vscode", "settings.json")));
        Assert.True(File.Exists(snippetsPath));

        string dts = File.ReadAllText(dtsPath);
        Assert.Contains("\"HeroPlayer\"", dts);
        Assert.Contains("\"Space\"", dts);
        Assert.Contains("\"jump\"", dts);
        Assert.Contains("\"move\"", dts);
        Assert.Contains("le-script", File.ReadAllText(snippetsPath));
    }

    [Fact]
    public void SanitizeChildEnvironmentRemovesElectronAndVsCodeVariables()
    {
        ProcessStartInfo startInfo = new("echo");
        startInfo.Environment["ELECTRON_RUN_AS_NODE"] = "1";
        startInfo.Environment["ELECTRON_NO_ATTACH_CONSOLE"] = "1";
        startInfo.Environment["VSCODE_IPC_HOOK"] = "/tmp/fake.sock";
        startInfo.Environment["VSCODE_PID"] = "12345";
        startInfo.Environment["LUAU_TEST_KEEP"] = "kept";

        MacOsExternalEditorLauncher.SanitizeChildEnvironment(startInfo);

        Assert.False(startInfo.Environment.ContainsKey("ELECTRON_RUN_AS_NODE"));
        Assert.False(startInfo.Environment.ContainsKey("ELECTRON_NO_ATTACH_CONSOLE"));
        Assert.False(startInfo.Environment.ContainsKey("VSCODE_IPC_HOOK"));
        Assert.False(startInfo.Environment.ContainsKey("VSCODE_PID"));
        Assert.Equal("kept", startInfo.Environment["LUAU_TEST_KEEP"]);
    }

    [Fact]
    public void LauncherIncludesDevinAndSupportsWorkspaceArgForCodeIdes()
    {
        Assert.NotNull(ExternalEditorCatalog.FindById("devin"));
        Assert.True(ExternalEditorCatalog.Cursor.SupportsWorkspaceArg);
        Assert.True(ExternalEditorCatalog.VisualStudioCode.SupportsWorkspaceArg);
        Assert.True(ExternalEditorCatalog.Devin.SupportsWorkspaceArg);
    }
}
