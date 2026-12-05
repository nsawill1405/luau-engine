namespace LuauEngine.Networking.Steam;

// a lobby member's connection on the host; it only gets a peer id once its hello checks out
internal sealed class SteamHostPeer
{
    public SteamHostPeer(SteamPeerConnection link)
    {
        Link = link;
    }

    public SteamPeerConnection Link { get; }

    public int PeerId { get; set; }

    public Guid MemberToken { get; set; }

    public bool CanBecomeHost { get; set; }

    public bool IsReady => PeerId != 0;
}
