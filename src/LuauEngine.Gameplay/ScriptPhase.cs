namespace LuauEngine.Gameplay;

// which lifecycle call is running right now; input edges mean different things per phase
internal enum ScriptPhase
{
    None,
    Update,
    FixedUpdate
}
