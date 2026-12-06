using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using LuauEngine.Gameplay;
using LuauEngine.Rendering;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;
using AvaloniaMouseButton = Avalonia.Input.MouseButton;
using NumericsVector2 = System.Numerics.Vector2;
using RuntimeMouseButton = LuauEngine.Runtime.MouseButton;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class ScreenGuiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;

    [Fact]
    public void ScreenGuiAndGuiElementRoundTripAndValidate()
    {
        SceneDocument document = new();
        SceneObject hud = document.CreateObject("HUD");
        hud.AddComponent(new TransformComponent());
        hud.AddComponent(new ScreenGuiComponent
        {
            Enabled = true,
            DisplayOrder = 5,
            ReferenceWidth = 1920,
            ReferenceHeight = 1080
        });

        SceneObject button = document.CreateObject("PlayButton", hud.Id);
        button.AddComponent(new TransformComponent());
        button.AddComponent(new GuiElementComponent
        {
            Kind = GuiElementKind.TextButton,
            Anchor = GuiAnchor.BottomRight,
            Position = new Vector2(32, 24),
            Size = new Vector2(200, 54),
            BackgroundColor = "#0077FF",
            BackgroundOpacity = 0.95,
            BorderColor = "#FFFFFF",
            BorderThickness = 2,
            Text = "Play",
            TextColor = "#FFFFFF",
            FontSize = 22
        });

        string json = SceneSerializer.Serialize(document);
        SceneDocument loaded = SceneSerializer.Deserialize(json);

        SceneObject loadedButton = loaded.Objects.First(obj => obj.Name == "PlayButton");
        GuiElementComponent loadedElement = loadedButton.GetComponent<GuiElementComponent>()!;
        Assert.Equal(GuiElementKind.TextButton, loadedElement.Kind);
        Assert.Equal(GuiAnchor.BottomRight, loadedElement.Anchor);
        Assert.Equal("Play", loadedElement.Text);
        Assert.Equal("#0077FF", loadedElement.BackgroundColor);

        loadedElement.BackgroundColor = "not-a-hex";
        Assert.Throws<SceneSerializationException>(() => SceneValidator.Validate(loaded));
    }

    [Fact]
    public void ComputeReferencePositionInvertsComputeRectForEveryAnchor()
    {
        ScreenGuiRect container = new(37f, 51f, 640f, 360f);
        ScreenGuiRect rect = new(122f, 94f, 180f, 72f);
        const float scale = 1.75f;

        foreach (GuiAnchor anchor in Enum.GetValues<GuiAnchor>())
        {
            Vector2 position = ScreenGuiLayout.ComputeReferencePosition(anchor, rect, container, scale);
            Vector2 size = new(rect.Width / scale, rect.Height / scale);
            ScreenGuiRoundTrip(rect, ScreenGuiLayout.ComputeRect(anchor, position, size, container, scale));
        }
    }

    private static void ScreenGuiRoundTrip(ScreenGuiRect expected, ScreenGuiRect actual)
    {
        Assert.Equal(expected.X, actual.X, 3);
        Assert.Equal(expected.Y, actual.Y, 3);
        Assert.Equal(expected.Width, actual.Width, 3);
        Assert.Equal(expected.Height, actual.Height, 3);
    }

    [Fact]
    public void ScreenGuiOverlayRendersFrameProgressBarAndTextOnGpu()
    {
        SceneDocument document = new();
        SceneObject hud = document.CreateObject("HUD");
        hud.AddComponent(new TransformComponent());
        hud.AddComponent(new ScreenGuiComponent());

        SceneObject bar = document.CreateObject("HealthBar", hud.Id);
        bar.AddComponent(new TransformComponent());
        bar.AddComponent(new GuiElementComponent
        {
            Kind = GuiElementKind.ProgressBar,
            Anchor = GuiAnchor.TopLeft,
            Position = new Vector2(40, 40),
            Size = new Vector2(400, 80),
            BackgroundColor = "#101010",
            BackgroundOpacity = 1.0,
            BorderThickness = 0.0,
            Progress = 0.5,
            FillColor = "#00FF00",
            Text = "HP",
            TextColor = "#FFFFFF",
            FontSize = 32
        });

        const int width = 640;
        const int height = 360;
        RenderFrameRequest request = SceneRenderExtractor.Extract(
            document,
            assets: null,
            overrideCamera: null,
            width,
            height,
            drawGrid: false);
        Assert.False(request.Overlay.IsEmpty);

        using SceneRenderer renderer = new(width, height);
        RenderedFrame frame = renderer.Render(request);

        // at 640x360 (scale = 0.5), bar spans x=20..220, y=20..60; left half is green fill, right half is dark bg
        byte[] filledPixel = ReadPixel(frame, 60, 40);
        Assert.True(filledPixel[1] > 180 && filledPixel[0] < 80, "left half of progress bar should be green");
        byte[] emptyPixel = ReadPixel(frame, 180, 40);
        Assert.True(emptyPixel[1] < 80, "right half of progress bar should be dark background");
    }

    [Fact]
    public void LuauScriptUpdatesScreenGuiAndHandlesHoverAndClick()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "le-gui-script-" + Guid.NewGuid().ToString("N"));
        string scriptsDir = Path.Combine(tempRoot, "assets", "scripts");
        Directory.CreateDirectory(scriptsDir);
        try
        {
            string scriptPath = Path.Combine(scriptsDir, "ui_ctrl.luau");
            File.WriteAllText(
                scriptPath,
                """
                local ctrl = {}
                function ctrl:start()
                    self.btn = scene.find("PlayButton")
                    self.bar = scene.find("HealthBar")
                    ui.set_text(self.btn, "Ready")
                end
                function ctrl:update(dt)
                    if ui.is_hovered(self.btn) then
                        state.set("hovered", true)
                    end
                    if ui.is_clicked(self.btn) then
                        state.set("clicked", true)
                        ui.set_text(self.btn, "Clicked!")
                        ui.set_progress(self.bar, 0.25)
                        ui.set_bg_color(self.btn, "#FF0000", 0.5)
                        ui.set_visible(self.bar, false)
                    end
                end
                return ctrl
                """);

            AssetDatabase assets = new(tempRoot);
            assets.Refresh();
            AssetRecord scriptRecord = assets.Assets.Single(record => record.Type == AssetType.Script);

            SceneDocument document = new();
            SceneObject hud = document.CreateObject("HUD");
            hud.AddComponent(new TransformComponent());
            hud.AddComponent(new ScreenGuiComponent());
            hud.AddComponent(new ScriptComponent { ScriptAssetId = scriptRecord.Id.Value.ToString() });

            SceneObject button = document.CreateObject("PlayButton", hud.Id);
            button.AddComponent(new TransformComponent());
            button.AddComponent(new GuiElementComponent
            {
                Kind = GuiElementKind.TextButton,
                Anchor = GuiAnchor.TopLeft,
                Position = new Vector2(100, 100),
                Size = new Vector2(200, 60),
                Text = "Start"
            });

            SceneObject bar = document.CreateObject("HealthBar", hud.Id);
            bar.AddComponent(new TransformComponent());
            bar.AddComponent(new GuiElementComponent
            {
                Kind = GuiElementKind.ProgressBar,
                Progress = 1.0
            });

            EcsWorld world = SceneWorldFactory.CreateWorld(document);
            List<ScriptLogEntry> logs = new();
            using PlaySession session = new(world, assets, AudioOutput.Silent, logs.Add);
            session.Input.SetScreenSize(new NumericsVector2(1280f, 720f));
            session.Start();

            session.Input.MouseMove(new NumericsVector2(150f, 120f));
            session.Input.MouseButtonDown(RuntimeMouseButton.Left);
            session.Tick(1.0 / 60.0);

            Assert.DoesNotContain(logs, entry => entry.Level == ScriptLogLevel.Error);

            Entity buttonEntity = FindEntityByName(world, "PlayButton");
            Entity barEntity = FindEntityByName(world, "HealthBar");
            GuiElementComponent liveButton = world.GetComponent<GuiElementComponent>(buttonEntity);
            GuiElementComponent liveBar = world.GetComponent<GuiElementComponent>(barEntity);

            Assert.Equal("Clicked!", liveButton.Text);
            Assert.Equal("#FF0000", liveButton.BackgroundColor);
            Assert.Equal(0.5, liveButton.BackgroundOpacity, 4);
            Assert.Equal(0.25, liveBar.Progress, 4);
            Assert.False(liveBar.Visible);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [AvaloniaFact]
    public void UiRibbonInsertAnchorAndViewportDragResizeWorkWithUndo()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        EditorMenuBar menuBar = window.GetVisualDescendants().OfType<EditorMenuBar>().Single();
        Button uiTab = menuBar.FindControl<Button>("UiTabButton")!;
        uiTab.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        viewModel.AddGuiElementCommand.Execute("TextButton");
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(viewModel.SelectedNode);
        Assert.Equal(SceneNodeKind.GuiElement, viewModel.SelectedNode.Kind);
        GuiElementComponent button = viewModel.SelectedNode.RequireSceneObject().GetComponent<GuiElementComponent>()!;
        Assert.Equal(GuiElementKind.TextButton, button.Kind);
        Assert.Equal(GuiAnchor.Center, button.Anchor);

        viewModel.SetSelectedGuiAnchorCommand.Execute("TopLeft");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(GuiAnchor.TopLeft, button.Anchor);

        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();
        Point centerLocal = viewport.GetSelectedGuiCenterPoint()!.Value;
        Point centerWin = viewport.TranslatePoint(centerLocal, window)!.Value;
        double startX = button.Position.X;

        Point dragEnd = new(centerWin.X + 40.0, centerWin.Y + 20.0);
        window.MouseDown(centerWin, AvaloniaMouseButton.Left, RawInputModifiers.None);
        window.MouseMove(dragEnd, RawInputModifiers.LeftMouseButton);
        window.MouseUp(dragEnd, AvaloniaMouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.True(button.Position.X > startX + 10.0, "dragging GUI element should increase X position");

        double widthBeforeResize = button.Size.X;
        Point seLocal = viewport.GetSelectedGuiHandlePoint(4)!.Value;
        Point seWin = viewport.TranslatePoint(seLocal, window)!.Value;
        window.MouseDown(seWin, AvaloniaMouseButton.Left, RawInputModifiers.None);
        window.MouseMove(new Point(seWin.X + 36.0, seWin.Y + 14.0), RawInputModifiers.LeftMouseButton);
        window.MouseUp(new Point(seWin.X + 36.0, seWin.Y + 14.0), AvaloniaMouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.True(button.Size.X > widthBeforeResize + 10.0, "dragging SE handle should widen GUI element");

        string outputDir = Path.Combine(FindRepositoryRoot(), "artifacts", "ui-verify");
        Directory.CreateDirectory(outputDir);
        CaptureWindow(window, Path.Combine(outputDir, "screengui-tools.png"));

        Guid buttonId = viewModel.SelectedNode.RequireSceneObject().Id.Value;
        viewModel.UndoCommand.Execute(null);
        GuiElementComponent afterUndo = viewModel.Document.FindObject(new SceneObjectId(buttonId))!
            .GetComponent<GuiElementComponent>()!;
        Assert.Equal(widthBeforeResize, afterUndo.Size.X, 1);

        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static Entity FindEntityByName(EcsWorld world, string name)
    {
        foreach ((Entity entity, NameComponent nameComp) in world.Query<NameComponent>())
        {
            if (nameComp.Value == name)
            {
                return entity;
            }
        }

        throw new InvalidOperationException("Entity not found: " + name);
    }

    private static byte[] ReadPixel(RenderedFrame frame, int x, int y)
    {
        int offset = ((y * frame.Width) + x) * 4;
        byte[] pixel = new byte[4];
        Array.Copy(frame.RgbaPixels, offset, pixel, 0, 4);
        return pixel;
    }

    private static void CaptureWindow(MainWindow window, string outputPath)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(outputPath);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln.");
    }
}
