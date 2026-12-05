namespace LuauEngine.Scene;

public sealed class NetworkIdentityComponent : EngineComponent
{
    public NetworkIdentityComponent(NetworkEntityId networkId)
    {
        NetworkId = networkId;
    }

    public NetworkEntityId NetworkId { get; set; }

    public int? OwnerPeerId { get; set; }

    public override EngineComponent Clone()
    {
        return new NetworkIdentityComponent(NetworkId)
        {
            OwnerPeerId = OwnerPeerId
        };
    }
}
