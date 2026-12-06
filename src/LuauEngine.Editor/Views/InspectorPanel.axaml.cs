using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

public partial class InspectorPanel : UserControl
{
    public static readonly StyledProperty<bool> ShowTitleHeaderProperty =
        AvaloniaProperty.Register<InspectorPanel, bool>(nameof(ShowTitleHeader), defaultValue: true);

    private MainWindowViewModel? viewModel;

    public bool ShowTitleHeader
    {
        get => GetValue(ShowTitleHeaderProperty);
        set => SetValue(ShowTitleHeaderProperty, value);
    }

    public InspectorPanel()
    {
        InitializeComponent();
        TitleHeaderBorder.Bind(
            Visual.IsVisibleProperty,
            new Avalonia.Data.Binding(nameof(ShowTitleHeader)) { Source = this });
        AddHandler(KeyDownEvent, OnPanelKeyDown, RoutingStrategies.Bubble);
    }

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
        if (e.PropertyName != nameof(MainWindowViewModel.IsAddComponentPickerOpen))
        {
            return;
        }

        if (viewModel?.IsAddComponentPickerOpen == true)
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    InspectorScrollViewer.ScrollToEnd();
                    AddComponentSearchBox.Focus();
                },
                DispatcherPriority.Input);
        }
    }

    // field boxes write back on lost focus, and Enter commits the same way without leaving the box
    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source == AddComponentSearchBox && viewModel is not null)
        {
            if (e.Key == Key.Escape)
            {
                viewModel.CloseAddComponentPickerCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Enter)
            {
                AddableComponentOption? firstAvailable = viewModel.FilteredAddableComponents
                    .FirstOrDefault(option => option.IsAvailable);
                if (firstAvailable is not null)
                {
                    viewModel.AddComponentCommand.Execute(firstAvailable);
                }

                e.Handled = true;
                return;
            }
        }

        if (e.Key != Key.Enter || e.Source is not TextBox textBox)
        {
            return;
        }

        BindingExpressionBase? binding = BindingOperations.GetBindingExpressionBase(textBox, TextBox.TextProperty);
        binding?.UpdateSource();
        e.Handled = true;
    }
    private async void OnCopyPositionClicked(object? sender, RoutedEventArgs e)
    {
        if (viewModel?.SelectedNode is null)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.Clipboard is null)
        {
            return;
        }

        SceneNode node = viewModel.SelectedNode;
        string positionText = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{node.Transform.PositionX}, {node.Transform.PositionY}, {node.Transform.PositionZ}");
        await topLevel.Clipboard.SetTextAsync(positionText);
    }

}
