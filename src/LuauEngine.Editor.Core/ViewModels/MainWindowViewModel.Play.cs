using System.Globalization;
using NumericsVector2 = System.Numerics.Vector2;
using CommunityToolkit.Mvvm.ComponentModel;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Networking;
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
    private NetworkDisconnectReason? pendingNetworkDisconnect;
    private NumericsVector2 playViewportSize;

    // counts up once per simulated frame so the viewport knows to redraw the play world
    [ObservableProperty]
    private int playFrame;

    [ObservableProperty]
    private bool showPlayDiagnostics;

    [ObservableProperty]
    private bool isPlayDiagnosticsVisible;

    [ObservableProperty]
    private string playDiagnosticsText = string.Empty;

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

        int fixedStepsThisFrame = playSession.Tick(frameSeconds);
        PlayFrame += 1;
        RefreshNetworkStatus();
        UpdatePlayDiagnostics(frameSeconds, fixedStepsThisFrame);
        if (pendingNetworkDisconnect is not null)
        {
            NetworkDisconnectReason reason = pendingNetworkDisconnect.Value;
            pendingNetworkDisconnect = null;
            LogError("Network session ended: " + reason + ".");
            StopPlay();
        }
    }

    private void UpdatePlayDiagnostics(double frameSeconds, int fixedStepsThisFrame)
    {
        if (playSession is null)
        {
            IsPlayDiagnosticsVisible = false;
            PlayDiagnosticsText = string.Empty;
            return;
        }

        IsPlayDiagnosticsVisible = ShowPlayDiagnostics;
        if (!ShowPlayDiagnostics)
        {
            PlayDiagnosticsText = string.Empty;
            return;
        }

        double milliseconds = frameSeconds * 1000.0;
        double fps = frameSeconds > 0.0 ? 1.0 / frameSeconds : 0.0;
        GameTime time = playSession.Context.Time;
        int entityCount = playSession.World.Entities.Count;
        int particleEmitters = playSession.World.Query<ParticleEmitterComponent>().Count();
        int tilemaps = playSession.World.Query<TilemapComponent>().Count();
        string scriptsLine = "scripts off";
        if (playSession.Scripts is not null)
        {
            scriptsLine = "scripts " + playSession.Scripts.ActiveScriptCount;
            if (playSession.Scripts.DisabledScriptCount > 0)
            {
                scriptsLine += " · " + playSession.Scripts.DisabledScriptCount + " disabled";
            }
        }

        string networkLine = playSession.NetworkMode switch
        {
            NetworkPlayMode.Host => "host · " + (playSession.HostPeerCount ?? 0) + " peers",
            NetworkPlayMode.Client => "client · " +
                (playSession.NetworkPingMs?.ToString(CultureInfo.InvariantCulture) ?? "?") + " ms",
            _ => "offline"
        };
        PlayDiagnosticsText =
            fps.ToString("0.0", CultureInfo.InvariantCulture) + " FPS · " +
            milliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms\n" +
            "frame " + time.FrameNumber + " · fixed " + time.FixedStepNumber +
            " · +" + fixedStepsThisFrame + " steps\n" +
            entityCount + " entities · " + particleEmitters + " emitters · " + tilemaps + " tilemaps\n" +
            scriptsLine + " · " + networkLine;
    }

    partial void OnShowPlayDiagnosticsChanged(bool value)
    {
        IsPlayDiagnosticsVisible = value && IsPlaying;
        if (!value)
        {
            PlayDiagnosticsText = string.Empty;
        }

        SavePreferences();
    }

    public void PlayKeyDown(Key key)
    {
        playSession?.Input.KeyDown(key);
    }

    public void PlayKeyUp(Key key)
    {
        playSession?.Input.KeyUp(key);
    }

    public void PlayMouseMove(NumericsVector2 position)
    {
        playSession?.Input.MouseMove(position);
    }

    public void PlayMouseButton(MouseButton button, bool isDown)
    {
        if (playSession is null)
        {
            return;
        }

        if (isDown)
        {
            playSession.Input.MouseButtonDown(button);
        }
        else
        {
            playSession.Input.MouseButtonUp(button);
        }
    }

    public void PlayMouseWheel(double deltaY, double deltaX = 0.0)
    {
        playSession?.Input.MouseWheel2D(deltaX, deltaY);
    }

    // remembered between runs so a session started later still knows the viewport size
    public void SetPlayViewportSize(NumericsVector2 size)
    {
        playViewportSize = size;
        playSession?.Input.SetScreenSize(size);
    }

    // focus loss: releases held keys and mouse buttons
    public void ReleasePlayInput()
    {
        playSession?.Input.ReleaseAll();
    }

    // pointer capture loss: a release outside the viewport may never arrive, so drop the buttons
    public void ReleasePlayMouseButtons()
    {
        playSession?.Input.ReleaseMouseButtons();
    }

    private void TryStartPlay(NetworkPlayOptions? network = null)
    {
        PlaySession? session = null;
        try
        {
            EcsWorld world = SceneWorldFactory.CreateWorld(Document);
            session = new PlaySession(world, ProjectAssets, playAudioOutput, LogScriptEntry, network);
            session.SystemFailed += OnPlaySystemFailed;
            session.NetworkDisconnected += reason => pendingNetworkDisconnect = reason;
            session.Input.SetScreenSize(playViewportSize);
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
        IsPlayDiagnosticsVisible = ShowPlayDiagnostics;
        PlayDiagnosticsText = string.Empty;
        StatusText = "Running scene";
        LogInfo(network is null ? "Entered play mode." : "Entered networked play mode.");
    }

    private void StopPlay()
    {
        if (playSession is null)
        {
            return;
        }

        ReleasePlayInput();
        bool handedOver = playSession.TryLeaveWithMigration();
        playSession.Dispose();
        playSession = null;
        IsPlaying = false;
        IsPaused = false;
        IsPlayDiagnosticsVisible = false;
        PlayDiagnosticsText = string.Empty;
        StatusText = "Ready";
        ResetNetworkStatus();
        AdvanceSceneVersion();
        LogInfo(handedOver
            ? "Handed the session to the next host and returned to edit mode."
            : "Returned to edit mode.");
    }

    private void LogScriptEntry(ScriptLogEntry entry)
    {
        string prefix = FormatFramePrefix(entry.Frame);
        if (entry.AssetPath is not null)
        {
            prefix += entry.AssetPath;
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

    // a short frame tag like "[f 412] " so the console lines up with time.frame() in scripts
    public static string FormatFramePrefix(long frame)
    {
        return "[f " + frame.ToString(CultureInfo.InvariantCulture) + "] ";
    }

    private void OnPlaySystemFailed(IGameSystem system, Exception exception)
    {
        LogError("System " + system.GetType().Name + " failed during play: " + exception.Message);
    }
}
