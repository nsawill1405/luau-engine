using LuauEngine.Networking;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    private void RegisterNetApi()
    {
        runtime.Register("net", "mode", call =>
        {
            string mode = (networkHooks?.Mode ?? NetworkPlayMode.Offline) switch
            {
                NetworkPlayMode.Host => "host",
                NetworkPlayMode.Client => "client",
                _ => "offline",
            };
            return call.Return(mode);
        });

        runtime.Register("net", "owner", call =>
        {
            if (!TryGetEntityArgument(call, "net.owner", 1, out Entity entity, out int error))
            {
                return error;
            }

            GameContext current = RequireContext();
            if (!current.World.Entities.Contains(entity))
            {
                return call.Error("net.owner: entity " + entity.Id + " does not exist.");
            }

            if (current.World.TryGetComponent(entity, out NetworkIdentityComponent? identity) &&
                identity.OwnerPeerId is not null)
            {
                return call.Return((double)identity.OwnerPeerId.Value);
            }

            return call.ReturnNil();
        });

        runtime.Register("net", "local_entity", call =>
        {
            int? localPeerId = networkHooks?.LocalPeerId?.Invoke();
            if (localPeerId is null)
            {
                return call.ReturnNil();
            }

            GameContext current = RequireContext();
            Entity? owned = FindEntityOwnedBy(current.World, localPeerId.Value);
            return owned is null ? call.ReturnNil() : call.Return((double)owned.Value.Id);
        });

        runtime.Register("net", "axis", call =>
        {
            if (!TryGetEntityArgument(call, "net.axis", 1, out Entity entity, out int error))
            {
                return error;
            }

            string axisName = call.GetString(2);
            GameContext current = RequireContext();
            if (TryReadRemoteAxis(current, entity, axisName, out NumericsVector3 remoteValue))
            {
                return call.Return(remoteValue);
            }

            try
            {
                System.Numerics.Vector2 value = current.InputMap.Axis(current.Input, axisName);
                return call.Return(new NumericsVector3(value.X, value.Y, 0f));
            }
            catch (KeyNotFoundException)
            {
                return call.Error("net.axis: unknown axis '" + axisName + "'.");
            }
        });

        runtime.Register("net", "action_down", call =>
        {
            if (!TryGetEntityArgument(call, "net.action_down", 1, out Entity entity, out int error))
            {
                return error;
            }

            string actionName = call.GetString(2);
            GameContext current = RequireContext();
            if (TryReadRemoteButton(current, entity, actionName, pressedOnly: false, out bool remoteDown))
            {
                return call.Return(remoteDown);
            }

            try
            {
                return call.Return(current.InputMap.ActionDown(current.Input, actionName));
            }
            catch (KeyNotFoundException)
            {
                return call.Error("net.action_down: unknown action '" + actionName + "'.");
            }
        });

        runtime.Register("net", "action_pressed", call =>
        {
            if (!TryGetEntityArgument(call, "net.action_pressed", 1, out Entity entity, out int error))
            {
                return error;
            }

            string actionName = call.GetString(2);
            GameContext current = RequireContext();
            if (TryReadRemoteButton(current, entity, actionName, pressedOnly: true, out bool remotePressed))
            {
                return call.Return(remotePressed);
            }

            try
            {
                bool pressed = phase == ScriptPhase.FixedUpdate
                    ? current.InputMap.ActionPressedSinceLastFixedStep(current.Input, actionName)
                    : current.InputMap.ActionPressed(current.Input, actionName);
                return call.Return(pressed);
            }
            catch (KeyNotFoundException)
            {
                return call.Error("net.action_pressed: unknown action '" + actionName + "'.");
            }
        });
    }

    // remote means owned by a peer that is not this machine: on the host every peer is remote,
    // on a client the entity it owns itself falls back to local input
    private bool IsRemoteOwned(GameContext context, Entity entity, out int peerId)
    {
        peerId = 0;
        if (networkHooks?.RemoteInput is null)
        {
            return false;
        }

        if (!context.World.TryGetComponent(entity, out NetworkIdentityComponent? identity) ||
            identity.OwnerPeerId is null)
        {
            return false;
        }

        int? localPeerId = networkHooks.LocalPeerId?.Invoke();
        if (localPeerId is not null && identity.OwnerPeerId.Value == localPeerId.Value)
        {
            return false;
        }

        peerId = identity.OwnerPeerId.Value;
        return true;
    }

    private bool TryReadRemoteAxis(GameContext context, Entity entity, string axisName, out NumericsVector3 value)
    {
        value = default;
        if (axisName != "move" || !IsRemoteOwned(context, entity, out int peerId))
        {
            return false;
        }

        // no applied command yet reads as neutral rather than falling back to the host's keyboard
        NetworkInputState remoteInput = networkHooks!.RemoteInput!;
        if (!remoteInput.TryGetLatest(peerId, out ClientInputCommand command))
        {
            value = NumericsVector3.Zero;
            return true;
        }

        // clients pack the move axis as x into X and y into Z; scripts read axes as x/y again
        value = new NumericsVector3((float)command.Movement.X, (float)command.Movement.Z, 0f);
        return true;
    }

    private bool TryReadRemoteButton(
        GameContext context,
        Entity entity,
        string actionName,
        bool pressedOnly,
        out bool result)
    {
        result = false;
        uint? button = actionName switch
        {
            "jump" => NetworkButtons.Jump,
            "fire" => NetworkButtons.Fire,
            "interact" => NetworkButtons.Interact,
            _ => null,
        };
        if (button is null || !IsRemoteOwned(context, entity, out int peerId))
        {
            return false;
        }

        NetworkInputState remoteInput = networkHooks!.RemoteInput!;
        if (pressedOnly)
        {
            result = remoteInput.WasPressed(peerId, button.Value);
            return true;
        }

        result = remoteInput.TryGetLatest(peerId, out ClientInputCommand command) &&
            (command.Buttons & button.Value) != 0;
        return true;
    }

    private static Entity? FindEntityOwnedBy(EcsWorld world, int peerId)
    {
        foreach ((Entity entity, NetworkIdentityComponent identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId == peerId)
            {
                return entity;
            }
        }

        return null;
    }
}
