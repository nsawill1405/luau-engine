using System.Numerics;
using Avalonia;
using Avalonia.Input;
using LuauEngine.Editor.Core.Camera;

namespace LuauEngine.Editor.Views;

// smooth desktop camera motion driven on every VSync animation frame:
// damped WASD/QE fly velocity, micro-smoothed mouse look, eased zoom-to-cursor,
// and animated orientation-gizmo angle snaps. Headless tests bypass damping for exact checks.
public partial class ViewportPanel
{
    private const double FlyAccelerationRate = 14.0;
    private const double FlyDecelerationRate = 10.0;
    private const double LookDampingRate = 34.0;
    private const double ZoomDampingRate = 16.0;
    private const double SnapDampingRate = 14.0;
    private const double SnapStopToleranceDegrees = 0.05;
    private const float FlyStopVelocitySquared = 1e-6f;

    private Vector3 flyVelocity;
    private double pendingLookYaw;
    private double pendingLookPitch;
    private double pendingZoomSteps;
    private Point pendingZoomPoint;
    private bool isSnappingView;
    private double snapTargetYaw;
    private double snapTargetPitch;

    private void ResetSmoothCameraState()
    {
        flyKeys.Clear();
        flyVelocity = Vector3.Zero;
        pendingLookYaw = 0.0;
        pendingLookPitch = 0.0;
        pendingZoomSteps = 0.0;
        isSnappingView = false;
    }

    private void QueueCameraLook(EditorCamera camera, double deltaYawDegrees, double deltaPitchDegrees)
    {
        CancelCameraSnap();
        if (!IsDesktopRuntime)
        {
            camera.Look(deltaYawDegrees, deltaPitchDegrees);
            return;
        }

        pendingLookYaw += deltaYawDegrees;
        pendingLookPitch += deltaPitchDegrees;
    }

    private void QueueCameraZoom(EditorCamera camera, double wheelSteps, Point wheelPoint)
    {
        CancelCameraSnap();
        if (!IsDesktopRuntime)
        {
            Ray3 cursorRay = camera.ScreenPointToRay(wheelPoint.X, wheelPoint.Y, Bounds.Width, Bounds.Height);
            camera.ZoomAt(wheelSteps, cursorRay);
            return;
        }

        pendingZoomSteps += wheelSteps;
        pendingZoomPoint = wheelPoint;
    }

    private void SnapCameraToAngles(double targetYawDegrees, double targetPitchDegrees)
    {
        if (viewModel is null)
        {
            return;
        }

        if (!IsDesktopRuntime)
        {
            viewModel.EditorCamera.SetViewAngles(targetYawDegrees, targetPitchDegrees);
            UpdateOrientationGizmo();
            return;
        }

        pendingLookYaw = 0.0;
        pendingLookPitch = 0.0;
        snapTargetYaw = targetYawDegrees;
        snapTargetPitch = targetPitchDegrees;
        isSnappingView = true;
    }

    private void CancelCameraSnap()
    {
        isSnappingView = false;
    }

    private void AdvanceSmoothCamera(double deltaSeconds)
    {
        if (viewModel is null || viewModel.IsPlaying)
        {
            flyVelocity = Vector3.Zero;
            pendingLookYaw = 0.0;
            pendingLookPitch = 0.0;
            pendingZoomSteps = 0.0;
            isSnappingView = false;
            return;
        }

        EditorCamera camera = viewModel.EditorCamera;
        AdvanceSmoothFly(camera, deltaSeconds);
        AdvanceSmoothLook(camera, deltaSeconds);
        AdvanceSmoothZoom(camera, deltaSeconds);
        AdvanceSmoothSnap(camera, deltaSeconds);
    }

    private void AdvanceSmoothFly(EditorCamera camera, double deltaSeconds)
    {
        Vector3 targetVelocity = Vector3.Zero;
        if (flyKeys.Count > 0 && IsKeyboardFocusWithin)
        {
            Vector3 direction = DesiredFlyDirection(camera);
            if (direction != Vector3.Zero)
            {
                CancelCameraSnap();
                float speed = (float)(camera.Distance * 1.15);
                if (flyKeys.Contains(Key.LeftShift) || flyKeys.Contains(Key.RightShift))
                {
                    speed *= 3f;
                }

                targetVelocity = Vector3.Normalize(direction) * speed;
            }
        }

        double rate = targetVelocity != Vector3.Zero ? FlyAccelerationRate : FlyDecelerationRate;
        float blend = (float)(1.0 - Math.Exp(-rate * deltaSeconds));
        flyVelocity = Vector3.Lerp(flyVelocity, targetVelocity, blend);
        if (flyVelocity.LengthSquared() < FlyStopVelocitySquared)
        {
            flyVelocity = Vector3.Zero;
            return;
        }

        camera.Move(flyVelocity * (float)deltaSeconds);
    }

    private Vector3 DesiredFlyDirection(EditorCamera camera)
    {
        Vector3 move = Vector3.Zero;
        if (flyKeys.Contains(Key.W) || flyKeys.Contains(Key.Up))
        {
            move += camera.Forward;
        }

        if (flyKeys.Contains(Key.S) || flyKeys.Contains(Key.Down))
        {
            move -= camera.Forward;
        }

        if (flyKeys.Contains(Key.D) || flyKeys.Contains(Key.Right))
        {
            move += camera.Right;
        }

        if (flyKeys.Contains(Key.A) || flyKeys.Contains(Key.Left))
        {
            move -= camera.Right;
        }

        if (flyKeys.Contains(Key.E))
        {
            move += Vector3.UnitY;
        }

        if (flyKeys.Contains(Key.Q))
        {
            move -= Vector3.UnitY;
        }

        return move;
    }

    private void AdvanceSmoothLook(EditorCamera camera, double deltaSeconds)
    {
        if (Math.Abs(pendingLookYaw) < 1e-4 && Math.Abs(pendingLookPitch) < 1e-4)
        {
            pendingLookYaw = 0.0;
            pendingLookPitch = 0.0;
            return;
        }

        double factor = 1.0 - Math.Exp(-LookDampingRate * deltaSeconds);
        double stepYaw = pendingLookYaw * factor;
        double stepPitch = pendingLookPitch * factor;
        pendingLookYaw -= stepYaw;
        pendingLookPitch -= stepPitch;
        camera.Look(stepYaw, stepPitch);
    }

    private void AdvanceSmoothZoom(EditorCamera camera, double deltaSeconds)
    {
        if (Math.Abs(pendingZoomSteps) < 1e-4)
        {
            pendingZoomSteps = 0.0;
            return;
        }

        double factor = 1.0 - Math.Exp(-ZoomDampingRate * deltaSeconds);
        double step = pendingZoomSteps * factor;
        pendingZoomSteps -= step;
        Ray3 cursorRay = camera.ScreenPointToRay(
            pendingZoomPoint.X,
            pendingZoomPoint.Y,
            Bounds.Width,
            Bounds.Height);
        camera.ZoomAt(step, cursorRay);
    }

    private void AdvanceSmoothSnap(EditorCamera camera, double deltaSeconds)
    {
        if (!isSnappingView)
        {
            return;
        }

        double yawDelta = EditorCamera.ShortestAngleDelta(camera.YawDegrees, snapTargetYaw);
        double pitchDelta = snapTargetPitch - camera.PitchDegrees;
        if (Math.Abs(yawDelta) < SnapStopToleranceDegrees
            && Math.Abs(pitchDelta) < SnapStopToleranceDegrees)
        {
            camera.SetViewAngles(snapTargetYaw, snapTargetPitch);
            isSnappingView = false;
            return;
        }

        double factor = 1.0 - Math.Exp(-SnapDampingRate * deltaSeconds);
        camera.SetViewAngles(
            camera.YawDegrees + (yawDelta * factor),
            camera.PitchDegrees + (pitchDelta * factor));
    }
}
