using System.Diagnostics.CodeAnalysis;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private void RegisterEngineApi()
    {
        RegisterTransformApi();
        RegisterInputApi();
        RegisterTimeApi();
        RegisterPhysicsApi();
        RegisterPhysics2DApi();
        RegisterAudioApi();
        RegisterParticleApi();
        RegisterTilemapApi();
        RegisterAnimationApi();
        RegisterSceneApi();
        RegisterStateApi();
        RegisterRenderApi();
        RegisterUiApi();
        RegisterNetApi();
        RegisterLogApi();
    }

    private void RegisterTransformApi()
    {
        runtime.Register("transform", "get_position", call =>
        {
            if (!TryGetEntityArgument(call, "transform.get_position", 1, out Entity entity, out int error))
            {
                return error;
            }

            if (!TryRequireTransform(call, "transform.get_position", entity,
                    out TransformComponent? transform, out error))
            {
                return error;
            }

            return call.Return(ScriptVector.ToNumerics(transform.Position));
        });

        runtime.Register("transform", "set_position", call =>
        {
            if (!TryGetEntityArgument(call, "transform.set_position", 1, out Entity entity, out int error))
            {
                return error;
            }

            NumericsVector3 position = call.GetVector(2);
            if (!TryRequireTransform(call, "transform.set_position", entity,
                    out TransformComponent? transform, out error))
            {
                return error;
            }

            transform.Position = ScriptVector.ToScene(position);
            return 0;
        });

        runtime.Register("transform", "get_rotation", call =>
        {
            if (!TryGetEntityArgument(call, "transform.get_rotation", 1, out Entity entity, out int error))
            {
                return error;
            }

            if (!TryRequireTransform(call, "transform.get_rotation", entity,
                    out TransformComponent? transform, out error))
            {
                return error;
            }

            return call.Return(ScriptVector.ToNumerics(transform.RotationDegrees));
        });

        runtime.Register("transform", "set_rotation", call =>
        {
            if (!TryGetEntityArgument(call, "transform.set_rotation", 1, out Entity entity, out int error))
            {
                return error;
            }

            NumericsVector3 rotation = call.GetVector(2);
            if (!TryRequireTransform(call, "transform.set_rotation", entity,
                    out TransformComponent? transform, out error))
            {
                return error;
            }

            transform.RotationDegrees = ScriptVector.ToScene(rotation);
            return 0;
        });

        runtime.Register("transform", "get_scale", call =>
        {
            if (!TryGetEntityArgument(call, "transform.get_scale", 1, out Entity entity, out int error))
            {
                return error;
            }

            if (!TryRequireTransform(call, "transform.get_scale", entity, out TransformComponent? transform, out error))
            {
                return error;
            }

            return call.Return(ScriptVector.ToNumerics(transform.Scale));
        });

        runtime.Register("transform", "set_scale", call =>
        {
            if (!TryGetEntityArgument(call, "transform.set_scale", 1, out Entity entity, out int error))
            {
                return error;
            }

            NumericsVector3 scale = call.GetVector(2);
            if (!TryRequireTransform(call, "transform.set_scale", entity, out TransformComponent? transform, out error))
            {
                return error;
            }

            transform.Scale = ScriptVector.ToScene(scale);
            return 0;
        });

        runtime.Register("transform", "translate", call =>
        {
            if (!TryGetEntityArgument(call, "transform.translate", 1, out Entity entity, out int error))
            {
                return error;
            }

            NumericsVector3 offset = call.GetVector(2);
            if (!TryRequireTransform(call, "transform.translate", entity, out TransformComponent? transform, out error))
            {
                return error;
            }

            Vector3 position = transform.Position;
            transform.Position = new Vector3(position.X + offset.X, position.Y + offset.Y, position.Z + offset.Z);
            return 0;
        });

        runtime.Register("transform", "forward", call =>
            TransformDirection(call, "transform.forward", NumericsVector3.UnitZ));
        runtime.Register("transform", "right", call =>
            TransformDirection(call, "transform.right", NumericsVector3.UnitX));
        runtime.Register("transform", "up", call =>
            TransformDirection(call, "transform.up", NumericsVector3.UnitY));
    }

    // world convention is left-handed: +Z forward, +X right, +Y up
    private int TransformDirection(LuauCall call, string functionName, NumericsVector3 localDirection)
    {
        if (!TryGetEntityArgument(call, functionName, 1, out Entity entity, out int error))
        {
            return error;
        }

        if (!TryRequireTransform(call, functionName, entity, out TransformComponent? transform, out error))
        {
            return error;
        }

        System.Numerics.Quaternion rotation = Rotation.FromEulerDegrees(transform.RotationDegrees);
        NumericsVector3 direction = NumericsVector3.Transform(localDirection, rotation);
        return call.Return(NumericsVector3.Normalize(direction));
    }

    private void RegisterInputApi()
    {
        runtime.Register("input", "axis", call =>
        {
            string axisName = call.GetString(1);
            GameContext current = RequireContext();
            System.Numerics.Vector2 value;
            try
            {
                value = current.InputMap.Axis(current.Input, axisName);
            }
            catch (KeyNotFoundException)
            {
                return call.Error("input.axis: unknown axis '" + axisName + "'.");
            }

            return call.Return(new NumericsVector3(value.X, value.Y, 0f));
        });

        runtime.Register("input", "action_down", call =>
        {
            string actionName = call.GetString(1);
            GameContext current = RequireContext();
            try
            {
                return call.Return(current.InputMap.ActionDown(current.Input, actionName));
            }
            catch (KeyNotFoundException)
            {
                return call.Error("input.action_down: unknown action '" + actionName + "'.");
            }
        });

        runtime.Register("input", "action_pressed", call =>
        {
            string actionName = call.GetString(1);
            GameContext current = RequireContext();
            try
            {
                bool pressed = phase == ScriptPhase.FixedUpdate
                    ? current.InputMap.ActionPressedSinceLastFixedStep(current.Input, actionName)
                    : current.InputMap.ActionPressed(current.Input, actionName);
                return call.Return(pressed);
            }
            catch (KeyNotFoundException)
            {
                return call.Error("input.action_pressed: unknown action '" + actionName + "'.");
            }
        });

        runtime.Register("input", "action_released", call =>
        {
            string actionName = call.GetString(1);
            GameContext current = RequireContext();
            try
            {
                bool released = phase == ScriptPhase.FixedUpdate
                    ? current.InputMap.ActionReleasedSinceLastFixedStep(current.Input, actionName)
                    : current.InputMap.ActionReleased(current.Input, actionName);
                return call.Return(released);
            }
            catch (KeyNotFoundException)
            {
                return call.Error("input.action_released: unknown action '" + actionName + "'.");
            }
        });

        runtime.Register("input", "key_down", call =>
        {
            if (!TryReadKey(call, "input.key_down", out Key key, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            return call.Return(current.Input.IsDown(key));
        });

        runtime.Register("input", "key_pressed", call =>
        {
            if (!TryReadKey(call, "input.key_pressed", out Key key, out int error))
            {
                return error;
            }

            InputState input = RequireContext().Input;
            bool pressed = phase == ScriptPhase.FixedUpdate
                ? input.WasPressedSinceLastFixedStep(key)
                : input.WasPressed(key);
            return call.Return(pressed);
        });

        runtime.Register("input", "key_released", call =>
        {
            if (!TryReadKey(call, "input.key_released", out Key key, out int error))
            {
                return error;
            }

            InputState input = RequireContext().Input;
            bool released = phase == ScriptPhase.FixedUpdate
                ? input.WasReleasedSinceLastFixedStep(key)
                : input.WasReleased(key);
            return call.Return(released);
        });

        RegisterMouseApi();
    }

    private static bool TryReadKey(LuauCall call, string functionName, out Key key, out int error)
    {
        string keyName = call.GetString(1);
        if (!Enum.TryParse(keyName, ignoreCase: true, out key) || !Enum.IsDefined(key) || key == Key.Unknown)
        {
            error = call.Error(functionName + ": argument 1 is not a known key ('" + keyName + "').");
            return false;
        }

        error = 0;
        return true;
    }

    private void RegisterTimeApi()
    {
        runtime.Register("time", "delta", call => call.Return(RequireContext().Time.DeltaSeconds));
        runtime.Register("time", "fixed_delta", call => call.Return(RequireContext().Time.FixedDeltaSeconds));
        runtime.Register("time", "now", call => call.Return(RequireContext().Time.TotalSeconds));
        runtime.Register("time", "frame", call => call.Return(RequireContext().Time.FrameNumber));
    }

    private static bool TryGetEntityArgument(
        LuauCall call,
        string functionName,
        int index,
        out Entity entity,
        out int error)
    {
        double value = call.GetNumber(index);
        bool isValid = double.IsFinite(value) && value == Math.Floor(value) && value >= 1.0 && value <= int.MaxValue;
        if (!isValid)
        {
            entity = default;
            error = call.Error(
                functionName + ": argument " + index + " must be a positive integer entity id.");
            return false;
        }

        entity = new Entity((int)value);
        error = 0;
        return true;
    }

    private bool TryRequireTransform(
        LuauCall call,
        string functionName,
        Entity entity,
        [NotNullWhen(true)] out TransformComponent? transform,
        out int error)
    {
        GameContext current = RequireContext();
        if (!current.World.TryGetComponent(entity, out transform))
        {
            error = call.Error(functionName + ": entity " + entity.Id + " does not exist or has no transform.");
            return false;
        }

        error = 0;
        return true;
    }
}
