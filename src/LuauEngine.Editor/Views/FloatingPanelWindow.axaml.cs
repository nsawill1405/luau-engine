using Avalonia.Controls;
using LuauEngine.Editor.Core.Layout;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

public partial class FloatingPanelWindow : Window
{
    private readonly DockPanelId panel;

    public event EventHandler<DockPanelId>? DockBackRequested;

    public event EventHandler<DockPanelId>? ClosedByUser;

    public bool SuppressRedock { get; set; }

    public FloatingPanelWindow()
    {
        InitializeComponent();
    }

    public FloatingPanelWindow(MainWindowViewModel viewModel, DockPanelId panel)
        : this()
    {
        this.panel = panel;
        DataContext = viewModel;
        Title = DockPanelMetadata.Title(panel);
        PanelTitle.Text = DockPanelMetadata.Title(panel);
    }

    public ContentControl PanelContentHost => PanelContent;

    private void DockBack_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        DockBackRequested?.Invoke(this, panel);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        PanelContent.Content = null;
        if (!SuppressRedock)
        {
            ClosedByUser?.Invoke(this, panel);
        }
    }
}
