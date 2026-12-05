using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace LuauEngine.Editor.Views;

public partial class InspectorPanel : UserControl
{
    public InspectorPanel()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnPanelKeyDown, RoutingStrategies.Bubble);
    }

    // field boxes write back on lost focus, and Enter commits the same way without leaving the box
    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.Source is not TextBox textBox)
        {
            return;
        }

        BindingExpressionBase? binding = BindingOperations.GetBindingExpressionBase(textBox, TextBox.TextProperty);
        binding?.UpdateSource();
        e.Handled = true;
    }
}
