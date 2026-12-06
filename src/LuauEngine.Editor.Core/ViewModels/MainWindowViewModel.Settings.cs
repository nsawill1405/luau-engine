using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    public const double DefaultScaleSnapStep = 0.1;

    private EditorPreferencesStore? preferencesStore;
    private bool applyingPreferences;

    [ObservableProperty]
    private bool isSettingsOpen;

    [ObservableProperty]
    private double cameraOrbitSensitivity = 1.0;

    [ObservableProperty]
    private bool invertCameraY;

    [ObservableProperty]
    private double cameraZoomSensitivity = 1.0;

    [ObservableProperty]
    private double scaleSnapStep = DefaultScaleSnapStep;

    [ObservableProperty]
    private bool hotReloadEnabled = true;

    [RelayCommand]
    private void OpenSettings()
    {
        IsSettingsOpen = true;
    }

    [RelayCommand]
    private void CloseSettings()
    {
        IsSettingsOpen = false;
    }

    [RelayCommand]
    private void ResetSettings()
    {
        applyingPreferences = true;
        try
        {
            ApplyPreferences(new EditorPreferences());
        }
        finally
        {
            applyingPreferences = false;
        }

        SavePreferences();
    }

    private void InitialiseEditorPreferences(bool loadPreferences, string? preferencesPath)
    {
        if (!loadPreferences)
        {
            return;
        }

        EditorPreferencesStore store = new(preferencesPath);
        preferencesStore = store;
        applyingPreferences = true;
        try
        {
            ApplyPreferences(store.Load());
        }
        finally
        {
            applyingPreferences = false;
        }
    }

    private void ApplyPreferences(EditorPreferences preferences)
    {
        EditorPreferences clean = EditorPreferences.Sanitized(preferences);
        CameraOrbitSensitivity = clean.CameraOrbitSensitivity;
        InvertCameraY = clean.InvertCameraY;
        CameraZoomSensitivity = clean.CameraZoomSensitivity;
        IsSnapEnabled = clean.SnapEnabled;
        MoveSnapStep = clean.MoveSnapStep;
        RotateSnapDegrees = clean.RotateSnapDegrees;
        ScaleSnapStep = clean.ScaleSnapStep;
        AssetTileSize = clean.AssetTileSize;
        HotReloadEnabled = clean.HotReloadEnabled;
        ShowOverlays = clean.ShowOverlays;
        ShowScreenGuiPreview = clean.ShowScreenGuiPreview;
        ShowPlayDiagnostics = clean.ShowPlayDiagnostics;
    }

    private void SavePreferences()
    {
        if (applyingPreferences || preferencesStore is null)
        {
            return;
        }

        preferencesStore.Save(new EditorPreferences
        {
            CameraOrbitSensitivity = CameraOrbitSensitivity,
            InvertCameraY = InvertCameraY,
            CameraZoomSensitivity = CameraZoomSensitivity,
            SnapEnabled = IsSnapEnabled,
            MoveSnapStep = MoveSnapStep,
            RotateSnapDegrees = RotateSnapDegrees,
            ScaleSnapStep = ScaleSnapStep,
            AssetTileSize = AssetTileSize,
            HotReloadEnabled = HotReloadEnabled,
            ShowOverlays = ShowOverlays,
            ShowScreenGuiPreview = ShowScreenGuiPreview,
            ShowPlayDiagnostics = ShowPlayDiagnostics
        });
    }

    partial void OnCameraOrbitSensitivityChanged(double value) => SavePreferences();

    partial void OnInvertCameraYChanged(bool value) => SavePreferences();

    partial void OnCameraZoomSensitivityChanged(double value) => SavePreferences();

    partial void OnIsSnapEnabledChanged(bool value) => SavePreferences();

    partial void OnMoveSnapStepChanged(double value) => SavePreferences();

    partial void OnRotateSnapDegreesChanged(double value) => SavePreferences();

    partial void OnScaleSnapStepChanged(double value) => SavePreferences();

    partial void OnShowOverlaysChanged(bool value)
    {
        AdvanceViewVersion();
        SavePreferences();
    }

    partial void OnShowScreenGuiPreviewChanged(bool value)
    {
        AdvanceViewVersion();
        SavePreferences();
    }

    partial void OnHotReloadEnabledChanged(bool value)
    {
        if (!value)
        {
            StopHotReloader();
        }
        else if (assetProjectRoot is not null)
        {
            StartHotReloader(assetProjectRoot);
        }

        SavePreferences();
    }
}
