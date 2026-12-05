using LuauEngine.Networking;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

internal static class ClientPredictionTestHelpers
{
    public static Action<Entity, ClientInputCommand> CreateMovementCallback(EcsWorld world)
    {
        return (entity, command) =>
        {
            var transform = world.GetComponent<TransformComponent>(entity);
            transform.Position = new Vector3(
                transform.Position.X + command.Movement.X * 0.5,
                transform.Position.Y + command.Movement.Y * 0.5,
                transform.Position.Z + command.Movement.Z * 0.5);
        };
    }

    public static Action<Entity, ClientInputCommand> CreateClampedMovementCallback(EcsWorld world)
    {
        return (entity, command) =>
        {
            var transform = world.GetComponent<TransformComponent>(entity);
            transform.Position = new Vector3(
                Math.Min(0.25, transform.Position.X + command.Movement.X * 0.5),
                transform.Position.Y + command.Movement.Y * 0.5,
                transform.Position.Z + command.Movement.Z * 0.5);
        };
    }
}
