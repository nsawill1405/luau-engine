using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
    }

    private void OnAssetListPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        AssetBrowserEntry? entry = FindClickedEntry(e.Source);
        if (entry is null)
        {
            lastClickedPath = null;
            return;
        }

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
