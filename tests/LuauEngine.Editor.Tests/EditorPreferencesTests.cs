using System.Text.Json;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Headless;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorPreferencesTests
{
    [Fact]
    public void PreferencesRoundTripAndClampInvalidValues()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            EditorPreferencesStore store = new(path);
            store.Save(new EditorPreferences
            {
                CameraOrbitSensitivity = 1.7,
                InvertCameraY = true,
                CameraZoomSensitivity = 1.4,
                SnapEnabled = true,
                MoveSnapStep = 0.25,
                RotateSnapDegrees = 22.5,
                ScaleSnapStep = 0.25,
                AssetTileSize = 96,
                HotReloadEnabled = false,
                ShowOverlays = false,
                ShowScreenGuiPreview = false,
                ShowPlayDiagnostics = true
            });

            EditorPreferences loaded = store.Load();
            Assert.Equal(1.7, loaded.CameraOrbitSensitivity);
            Assert.True(loaded.InvertCameraY);
            Assert.Equal(1.4, loaded.CameraZoomSensitivity);
            Assert.True(loaded.SnapEnabled);
            Assert.Equal(0.25, loaded.MoveSnapStep);
            Assert.Equal(22.5, loaded.RotateSnapDegrees);
            Assert.Equal(0.25, loaded.ScaleSnapStep);
            Assert.Equal(96, loaded.AssetTileSize);
            Assert.False(loaded.HotReloadEnabled);
            Assert.False(loaded.ShowOverlays);
            Assert.False(loaded.ShowScreenGuiPreview);
            Assert.True(loaded.ShowPlayDiagnostics);

            File.WriteAllText(path, "{\"cameraOrbitSensitivity\":99,\"moveSnapStep\":0}");
            EditorPreferences clamped = store.Load();
            Assert.Equal(5.0, clamped.CameraOrbitSensitivity);
            Assert.Equal(0.01, clamped.MoveSnapStep);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void ViewModelLoadsAndSavesPreferences()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            EditorPreferencesStore store = new(path);
            store.Save(new EditorPreferences
            {
                CameraOrbitSensitivity = 2.0,
                InvertCameraY = true,
                SnapEnabled = true,
                ScaleSnapStep = 0.5,
                HotReloadEnabled = false
            });

            FixedPathSceneFileDialog dialog = new(null);
            MainWindowViewModel viewModel = new(
                dialog,
                loadEditorPreferences: true,
                editorPreferencesPath: path);
            Assert.Equal(2.0, viewModel.CameraOrbitSensitivity);
            Assert.True(viewModel.InvertCameraY);
            Assert.True(viewModel.IsSnapEnabled);
            Assert.Equal(0.5, viewModel.ScaleSnapStep);
            Assert.False(viewModel.HotReloadEnabled);

            viewModel.CameraOrbitSensitivity = 1.25;
            viewModel.ShowScreenGuiPreview = false;
            string json = File.ReadAllText(path);
            using JsonDocument document = JsonDocument.Parse(json);
            Assert.Equal(1.25, document.RootElement.GetProperty("CameraOrbitSensitivity").GetDouble());
            Assert.False(document.RootElement.GetProperty("ShowScreenGuiPreview").GetBoolean());
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
