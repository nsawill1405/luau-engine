using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string DiscardText = "Discard";
    private const string DiscardAndCloseText = "Discard and Close";

    private bool isCloseConfirmed;

    public event EventHandler? CloseConfirmed;

    public string DiscardButtonText
    {
        get
        {
            if (PendingSceneAction == PendingSceneAction.CloseWindow)
            {
                return DiscardAndCloseText;
            }

            return DiscardText;
        }
    }

    public bool RequestClose()
    {
        if (isCloseConfirmed || !IsDirty)
        {
            StopPlay();
            return true;
        }

        PendingSceneAction = PendingSceneAction.CloseWindow;
        return false;
    }

    private void ConfirmClose()
    {
        StopPlay();
        isCloseConfirmed = true;
        CloseConfirmed?.Invoke(this, EventArgs.Empty);
    }
}
