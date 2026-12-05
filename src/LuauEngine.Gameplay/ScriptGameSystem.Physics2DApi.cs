using LuauEngine.Physics.TwoD;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private void RegisterPhysics2DApi()
    {
        runtime.Register("physics2d", "velocity", call =>
        {
            if (!TryRequirePhysics2D(call, "physics2d.velocity", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "physics2d.velocity", 1, out Entity entity, out error))
            {
                return error;
            }

            Vector2 velocity = physics2D!.GetLinearVelocity(entity);
            return call.Return(new NumericsVector3((float)velocity.X, (float)velocity.Y, 0f));
        });

        runtime.Register("physics2d", "set_velocity", call =>
        {
            if (!TryRequirePhysics2D(call, "physics2d.set_velocity", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "physics2d.set_velocity", 1, out Entity entity, out error))
            {
                return error;
            }

            NumericsVector3 velocity = call.GetVector(2);
            physics2D!.SetLinearVelocity(entity, new Vector2(velocity.X, velocity.Y));
            return 0;
        });

        runtime.Register("physics2d", "impulse", call =>
        {
            if (!TryRequirePhysics2D(call, "physics2d.impulse", out int error))
            {
                return error;
            }

            if (!TryGetEntityArgument(call, "physics2d.impulse", 1, out Entity entity, out error))
            {
                return error;
            }

            NumericsVector3 impulse = call.GetVector(2);
            physics2D!.ApplyImpulse(entity, new Vector2(impulse.X, impulse.Y));
            return 0;
        });

        runtime.Register("physics2d", "raycast", call =>
        {
            if (!TryRequirePhysics2D(call, "physics2d.raycast", out int error))
            {
                return error;
            }

            NumericsVector3 origin = call.GetVector(1);
            NumericsVector3 direction = call.GetVector(2);
            double maxDistance = call.GetNumber(3);
            if (!TryReadMask(call, "physics2d.raycast", 4, out uint mask, out error))
            {
                return error;
            }

            bool hit = physics2D!.Raycast(
                new Vector2(origin.X, origin.Y),
                new Vector2(direction.X, direction.Y),
                maxDistance,
                mask,
                out RaycastHit2D raycastHit);
            if (!hit)
            {
                return call.ReturnNil();
            }

            call.PushNumber(raycastHit.Entity.Id);
            call.PushVector(new NumericsVector3((float)raycastHit.Point.X, (float)raycastHit.Point.Y, 0f));
            call.PushVector(new NumericsVector3((float)raycastHit.Normal.X, (float)raycastHit.Normal.Y, 0f));
            call.PushNumber(raycastHit.Distance);
            return 4;
        });

        runtime.Register("physics2d", "overlap_box", call =>
        {
            if (!TryRequirePhysics2D(call, "physics2d.overlap_box", out int error))
            {
                return error;
            }

            NumericsVector3 center = call.GetVector(1);
            NumericsVector3 size = call.GetVector(2);
            if (!TryReadMask(call, "physics2d.overlap_box", 3, out uint mask, out error))
            {
                return error;
            }

            IReadOnlyList<Entity> hits = physics2D!.OverlapBox(
                new Vector2(center.X, center.Y),
                new Vector2(size.X, size.Y),
                mask);
            return PushEntityList(call, hits);
        });

        runtime.Register("physics2d", "overlap_circle", call =>
        {
            if (!TryRequirePhysics2D(call, "physics2d.overlap_circle", out int error))
            {
                return error;
            }

            NumericsVector3 center = call.GetVector(1);
            double radius = call.GetNumber(2);
            if (!TryReadMask(call, "physics2d.overlap_circle", 3, out uint mask, out error))
            {
                return error;
            }

            IReadOnlyList<Entity> hits = physics2D!.OverlapCircle(
                new Vector2(center.X, center.Y),
                radius,
                mask);
            return PushEntityList(call, hits);
        });
    }

    private bool TryRequirePhysics2D(LuauCall call, string functionName, out int error)
    {
        if (physics2D is null)
        {
            error = call.Error(functionName + ": no 2D physics world is running.");
            return false;
        }

        error = 0;
        return true;
    }

    private static bool TryReadMask(LuauCall call, string functionName, int index, out uint mask, out int error)
    {
        mask = DefaultRaycastMask;
        error = 0;
        if (call.ArgCount < index || call.GetType(index) == LuauType.Nil)
        {
            return true;
        }

        double maskValue = call.GetNumber(index);
        if (!double.IsFinite(maskValue) || maskValue < 0.0 || maskValue > uint.MaxValue)
        {
            error = call.Error(functionName + ": argument " + index + " must be a non-negative integer layer mask.");
            return false;
        }

        mask = (uint)maskValue;
        return true;
    }

    private static int PushEntityList(LuauCall call, IReadOnlyList<Entity> entities)
    {
        double[] ids = new double[entities.Count];
        for (int index = 0; index < entities.Count; index++)
        {
            ids[index] = entities[index].Id;
        }

        call.PushNumberArray(ids);
        return 1;
    }
}
