using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

public partial class HierarchyPanel
{
    private MainWindowViewModel? viewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (viewModel is not null)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        viewModel = DataContext as MainWindowViewModel;
        if (viewModel is not null)
        {
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.IsSmartInsertOpen))
        {
            return;
        }

        if (viewModel?.IsSmartInsertOpen == true)
        {
            Dispatcher.UIThread.Post(
                () => SmartInsertSearchBox.Focus(),
                DispatcherPriority.Input);
        }
    }

    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (viewModel?.IsSmartInsertOpen != true)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            viewModel.CloseSmartInsertCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && ReferenceEquals(e.Source, SmartInsertSearchBox))
        {
            viewModel.InsertFirstFilteredOption();
            e.Handled = true;
        }
    }

    private void OnSmartInsertButtonClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        Button? button = sender as Button;
        SceneNode? node = button?.DataContext as SceneNode;
        if (node is null || viewModel is null)
        {
            return;
        }

        viewModel.OpenSmartInsertCommand.Execute(node);
    }

    private void OnSmartInsertOptionClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        Button? button = sender as Button;
        SmartInsertOption? option = button?.DataContext as SmartInsertOption;
        if (option is null || viewModel is null)
        {
            return;
        }

        viewModel.InsertSmartOptionCommand.Execute(option);
    }

    private static bool IsSmartAddButtonSource(object? source)
    {
        if (source is not Visual visual)
        {
            return false;
        }

        if (visual is Button directButton && directButton.Classes.Contains("smartAdd"))
        {
            return true;
        }

        foreach (Button button in visual.GetVisualAncestors().OfType<Button>())
        {
            if (button.Classes.Contains("smartAdd"))
            {
                return true;
            }
        }

        return false;
    }
}
