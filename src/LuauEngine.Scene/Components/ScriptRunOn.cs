namespace LuauEngine.Scene;

// where a script runs: authority scripts run offline and on the host, everyone scripts also run on clients
public enum ScriptRunOn
{
    Authority = 0,
    Everyone = 1,
}
