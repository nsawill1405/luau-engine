#pragma once

#include <cstdint>
#include <cstddef>
#include <cstring>
#include <mutex>
#include <string>
#include <unordered_map>
#include <vector>

#include <lua.h>
#include <lualib.h>

#if defined(_WIN32)
#define LUAU_BRIDGE_API extern "C" __declspec(dllexport)
#else
#define LUAU_BRIDGE_API extern "C" __attribute__((visibility("default")))
#endif

using LuauBridgeHostCallback = int (*)(void* user_data, int function_id, void* call);

struct LuauBridgeVm
{
    lua_State* state;
    LuauBridgeHostCallback host_callback;
    void* user_data;
    bool sealed;
    int call_budget_ms;
    bool call_deadline_active;
    // thread cpu time, so a busy machine pausing the thread doesn't count against the script
    std::int64_t call_deadline_cpu_ns;
};

struct LuauBridgeCallFrame
{
    int argument_count;
    std::string error;
};

namespace luau_bridge
{
void copy_text(char* buffer, int buffer_length, const std::string& text);
void copy_lua_error(lua_State* state, char* buffer, int buffer_length, const char* fallback);
void push_call_frame(lua_State* state);
LuauBridgeCallFrame* current_call_frame(lua_State* state);
std::string pop_call_frame(lua_State* state);
void begin_call_budget(LuauBridgeVm* vm);
void end_call_budget(LuauBridgeVm* vm);
int host_function_trampoline(lua_State* state);
int traceback(lua_State* state);
}
