using Avalonia.Controls;

namespace LuauEngine.Editor.Views;

public partial class BottomDock : UserControl
{
    public BottomDock()
    {
        InitializeComponent();
    }

    private void OnAssetDoubleTapped(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        if (DataContext is not LuauEngine.Editor.Core.ViewModels.MainWindowViewModel viewModel)
        {
            return;
        }

        if (sender is ListBox listBox && listBox.SelectedItem is LuauEngine.Editor.Core.Models.AssetItem asset)
        {
            viewModel.OpenAssetInEditorCommand.Execute(asset);
        }
    }
}
