using CommunityToolkit.Mvvm.ComponentModel;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// play mode runs the document in a throwaway world through PlaySession; the document itself is never
// mutated, so Stop always returns to the exact scene being edited. input forwarding methods are no-ops
// outside play mode.
public partial class MainWindowViewModel
{
    private readonly AudioOutput playAudioOutput;
    private PlaySession? playSession;

    // counts up once per simulated frame so the viewport knows to redraw the play world
    [ObservableProperty]
    private int playFrame;

    public bool CanEditScene => !IsPlaying;

    public EcsWorld? PlayWorld => playSession?.World;

    // what scripts drew in the last play update; null outside play mode so edit mode never draws a hud
    public LuauEngine.Gameplay.HudFrame? PlayHud => IsPlaying ? playSession?.Hud : null;

    public InputState? PlayInput => playSession?.Input;

    public void AdvancePlay(double frameSeconds)
    {
        if (!IsPlaying || IsPaused || playSession is null)
        {
            return;
        }

        playSession.Tick(frameSeconds);
        PlayFrame += 1;
    }

    public void PlayKeyDown(Key key)
    {
        playSession?.Input.KeyDown(key);
    }

    public void PlayKeyUp(Key key)
    {
        playSession?.Input.KeyUp(key);
    }

    public void ReleasePlayInput()
    {
        playSession?.Input.ReleaseAll();
    }

    private void TryStartPlay()
    {
        PlaySession? session = null;
        try
        {
            EcsWorld world = SceneWorldFactory.CreateWorld(Document);
            session = new PlaySession(world, ProjectAssets, playAudioOutput, LogScriptEntry);
            session.SystemFailed += OnPlaySystemFailed;
            session.Start();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            session?.Dispose();
            LogError("Could not start play mode: " + exception.Message);
            return;
        }

        playSession = session;
        IsPlaying = true;
        IsPaused = false;
        StatusText = "Running scene";
        LogInfo("Entered play mode.");
    }

    private void StopPlay()
    {
        if (playSession is null)
        {
            return;
        }

        ReleasePlayInput();
        playSession.Dispose();
        playSession = null;
        IsPlaying = false;
        IsPaused = false;
        StatusText = "Ready";
        AdvanceSceneVersion();
        LogInfo("Returned to edit mode.");
    }

    private void LogScriptEntry(ScriptLogEntry entry)
    {
        string prefix = string.Empty;
        if (entry.AssetPath is not null)
        {
            prefix = entry.AssetPath;
            if (entry.EntityName is not null)
            {
                prefix += " (" + entry.EntityName + ")";
            }

            prefix += ": ";
        }

        string message = prefix + entry.Message;
        switch (entry.Level)
        {
            case ScriptLogLevel.Info:
                LogInfo(message);
                break;
            case ScriptLogLevel.Warning:
                LogWarning(message);
                break;
            default:
                LogError(message);
                break;
        }
    }

    private void OnPlaySystemFailed(IGameSystem system, Exception exception)
    {
        LogError("System " + system.GetType().Name + " failed during play: " + exception.Message);
    }
}
