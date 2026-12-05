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
    public BottomDock()
    {
        InitializeComponent();

        // use ClickCount == 2 directly rather than DoubleTapped so slight trackpad motion never drops opens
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

        if (e.ClickCount != 2 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        AssetBrowserEntry? entry = FindClickedEntry(e.Source);
        if (entry is null)
        {
            return;
        }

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
