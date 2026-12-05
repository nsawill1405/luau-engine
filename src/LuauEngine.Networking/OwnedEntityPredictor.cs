using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class OwnedEntityPredictor
{
    private readonly Action<Entity, ClientInputCommand> _applyInput;

    public OwnedEntityPredictor(Action<Entity, ClientInputCommand> applyInput)
    {
        ArgumentNullException.ThrowIfNull(applyInput);
        _applyInput = applyInput;
    }

    public void Apply(Entity entity, ClientInputCommand command)
    {
        _applyInput(entity, command);
    }

    public double CorrectAndReplay(
        Entity entity,
        TransformComponent transform,
        TransformSnapshotEntry authoritativeEntry,
        IReadOnlyList<ClientInputCommand> pendingInputs)
    {
        var predictedPosition = transform.Position;
        transform.Position = authoritativeEntry.Position;
        transform.RotationDegrees = authoritativeEntry.RotationDegrees;
        transform.Scale = authoritativeEntry.Scale;
        foreach (var command in pendingInputs)
        {
            _applyInput(entity, command);
        }

        var correctedPosition = transform.Position;
        var deltaX = predictedPosition.X - correctedPosition.X;
        var deltaY = predictedPosition.Y - correctedPosition.Y;
        var deltaZ = predictedPosition.Z - correctedPosition.Z;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ);
    }
}
