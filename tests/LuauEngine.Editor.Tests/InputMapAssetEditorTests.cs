using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Runtime;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InputMapAssetEditorTests
{
    [Fact]
    public void EditorLoadsActionsAndAxesFromInputMapJson()
    {
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, "input.inputmap");
        File.WriteAllText(path, InputMapSerializer.DefaultJson());

        InputMapAssetEditorViewModel editor = InputMapAssetEditorViewModel.Load(
            path,
            "assets/input.inputmap",
            () => { })!;

        Assert.Contains(editor.Actions, row => row.Name == "jump" && row.BindingsText.Contains("Space"));
        InputAxisRowViewModel move = Assert.Single(editor.Axes);
        Assert.Equal("move", move.Name);
        Assert.Contains("D", move.PositiveXText);
        Assert.False(editor.HasValidationError);
    }

    [Fact]
    public void EditorSavesCanonicalJsonAndRejectsUnknownBindings()
    {
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, "input.inputmap");
        File.WriteAllText(path, InputMapSerializer.DefaultJson());
        int saves = 0;
        InputMapAssetEditorViewModel editor = InputMapAssetEditorViewModel.Load(
            path,
            "assets/input.inputmap",
            () => saves++)!;
        editor.Actions[0].BindingsText = "X, MouseRight";

        editor.SaveCommand.Execute(null);
        InputMap saved = InputMapSerializer.Deserialize(File.ReadAllText(path));

        Assert.Equal(1, saves);
        Assert.Equal("X", saved.Actions[0].Bindings[0].ToString());
        Assert.Equal("MouseRight", saved.Actions[0].Bindings[1].ToString());
        editor.Actions[0].BindingsText = "NotAKey";
        editor.SaveCommand.Execute(null);
        Assert.True(editor.HasValidationError);
        Assert.Contains("NotAKey", editor.ValidationError);
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            string id = Guid.NewGuid().ToString("N");
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "inputmap-editor-" + id);
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
