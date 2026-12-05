namespace LuauEngine.Scene;

// host authority simulates the entity on the host for everyone; owner authority lets the owning
// client simulate it locally and stream its state to the host, which validates and redistributes it
public enum NetworkAuthority
{
    Host = 0,
    Owner = 1,
}
