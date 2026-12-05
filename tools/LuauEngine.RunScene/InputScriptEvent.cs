using LuauEngine.Runtime;

namespace LuauEngine.RunScene;

// Frame is zero-based; the event is applied just before that frame's Tick
public sealed record InputScriptEvent(int Frame, Key Key, bool Down);
