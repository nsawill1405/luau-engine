using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

public partial class BottomDock : UserControl
{
    private const double DoubleClickWindowMilliseconds = 450.0;
    private const double ReopenGuardMilliseconds = 300.0;

    private readonly Stopwatch clickTimer = Stopwatch.StartNew();
    private string? lastClickedPath;
    private double lastClickMilliseconds = -1000.0;
    private double lastOpenMilliseconds = -1000.0;

    public BottomDock()
    {
        InitializeComponent();

        // listen in Tunnel with both ClickCount >= 2 and a timestamp fallback so macOS trackpad
        // taps and focus-activating clicks never drop a double-click
        AssetGridList.AddHandler(PointerPressedEvent, OnAssetListPointerPressed, RoutingStrategies.Tunnel);
        AssetDetailList.AddHandler(PointerPressedEvent, OnAssetListPointerPressed, RoutingStrategies.Tunnel);
        AssetGridList.AddHandler(KeyDownEvent, OnAssetListKeyDown, RoutingStrategies.Tunnel);
        AssetDetailList.AddHandler(KeyDownEvent, OnAssetListKeyDown, RoutingStrategies.Tunnel);
        AssetGridList.AddHandler(PointerMovedEvent, OnAssetListPointerMoved, RoutingStrategies.Tunnel);
        AssetDetailList.AddHandler(PointerMovedEvent, OnAssetListPointerMoved, RoutingStrategies.Tunnel);
        ImportButton.Click += OnImportClicked;
        AssetFolderTree.AddHandler(PointerPressedEvent, OnFolderTreePointerPressed, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragOverEvent, OnFileDragOver);
        AddHandler(DragDrop.DropEvent, OnFileDrop);
    }

    public static readonly DataFormat<string> AssetEntryFormat =
        DataFormat.CreateStringApplicationFormat("LuauEngine.AssetEntry");

    private AssetBrowserEntry? pressedEntry;
    private Point pressedPoint;

    private async void OnAssetListPointerMoved(object? sender, PointerEventArgs e)
    {
        if (pressedEntry is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        Point position = e.GetPosition(this);
        Vector travel = position - pressedPoint;
        if (Math.Abs(travel.X) < 4.0 && Math.Abs(travel.Y) < 4.0)
        {
            return;
        }

        AssetBrowserEntry entry = pressedEntry;
        pressedEntry = null;
        DataTransfer data = new();
        data.Add(DataTransferItem.Create(AssetEntryFormat, entry.RelativePath));
        await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Copy);
    }

    private async void OnImportClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider is null)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Import Assets",
                AllowMultiple = true
            });
        var paths = new List<string>();
        foreach (var file in files)
        {
            if (file.TryGetLocalPath() is string localPath)
            {
                paths.Add(localPath);
            }
        }

        if (paths.Count > 0)
        {
            viewModel.ImportAssetFiles(paths);
        }
    }

    private void OnFileDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnFileDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var paths = new List<string>();
        foreach (DataTransferItem item in e.DataTransfer.Items)
        {
            if (item.TryGetRaw(DataFormat.File) is IStorageItem storageItem &&
                storageItem.TryGetLocalPath() is string localPath)
            {
                paths.Add(localPath);
            }
        }

        if (paths.Count > 0)
        {
            viewModel.ImportAssetFiles(paths);
        }

        e.Handled = true;
    }

    private void OnAssetListPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        PointerPointProperties pressProperties = e.GetCurrentPoint(this).Properties;
        if (pressProperties.IsRightButtonPressed)
        {
            AssetBrowserEntry? rightClickedEntry = FindClickedEntry(e.Source);
            if (rightClickedEntry is not null)
            {
                viewModel.SelectedAssetEntry = rightClickedEntry;
            }

            return;
        }

        if (!pressProperties.IsLeftButtonPressed)
        {
            return;
        }

        AssetBrowserEntry? entry = FindClickedEntry(e.Source);
        if (entry is null)
        {
            lastClickedPath = null;
            pressedEntry = null;
            return;
        }

        pressedEntry = entry;
        pressedPoint = e.GetPosition(this);

        double now = clickTimer.Elapsed.TotalMilliseconds;
        bool isNativeDoubleClick = e.ClickCount >= 2;
        bool isTimedDoubleClick =
            string.Equals(lastClickedPath, entry.RelativePath, StringComparison.OrdinalIgnoreCase) &&
            (now - lastClickMilliseconds) <= DoubleClickWindowMilliseconds;

        lastClickedPath = entry.RelativePath;
        lastClickMilliseconds = now;

        if (!isNativeDoubleClick && !isTimedDoubleClick)
        {
            return;
        }

        if ((now - lastOpenMilliseconds) < ReopenGuardMilliseconds)
        {
            e.Handled = true;
            return;
        }

        lastOpenMilliseconds = now;
        lastClickedPath = null;
        viewModel.SelectedAssetEntry = entry;
        viewModel.OpenAssetEntryCommand.Execute(entry);
        e.Handled = true;
    }

    private void OnAssetListKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter && viewModel.SelectedAssetEntry is not null)
        {
            viewModel.OpenAssetEntryCommand.Execute(viewModel.SelectedAssetEntry);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back && viewModel.CanNavigateUpFolder)
        {
            viewModel.NavigateUpFolderCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnFolderTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
        {
            return;
        }

        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        Visual? current = e.Source as Visual;
        while (current is not null)
        {
            if (current is StyledElement styled && styled.DataContext is AssetFolderNode folderNode)
            {
                viewModel.SelectedAssetFolder = folderNode;
                return;
            }

            current = current.GetVisualParent();
        }
    }

    private async void OnCopySelectedConsoleMessageClicked(object? sender, RoutedEventArgs e)
    {
        if (ConsoleList.SelectedItem is not EditorConsoleEntry entry)
        {
            return;
        }

        await CopyTextToClipboard(entry.Message);
    }

    private async void OnCopyAllConsoleOutputClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        await CopyTextToClipboard(viewModel.GetAllConsoleText());
    }

    private async void OnCopyAssetIdClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        await CopyTextToClipboard(viewModel.GetAssetIdText(viewModel.SelectedAssetEntry));
    }

    private async void OnCopyAssetPathClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || viewModel.SelectedAssetEntry is null)
        {
            return;
        }

        await CopyTextToClipboard(viewModel.SelectedAssetEntry.RelativePath);
    }

    private async void OnCopyFolderPathClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || viewModel.SelectedAssetFolder is null)
        {
            return;
        }

        await CopyTextToClipboard(viewModel.SelectedAssetFolder.RelativePath);
    }

    private async System.Threading.Tasks.Task CopyTextToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.Clipboard is not null)
        {
            await topLevel.Clipboard.SetTextAsync(text);
        }
    }

    private static AssetBrowserEntry? FindClickedEntry(object? source)
    {
        Visual? current = source as Visual;
        while (current is not null)
        {
            if (current is StyledElement styled && styled.DataContext is AssetBrowserEntry entry)
            {
                return entry;
            }

            current = current.GetVisualParent();
        }

        return null;
    }
}
