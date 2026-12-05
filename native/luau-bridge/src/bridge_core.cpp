#include "bridge_common.hpp"

#include <luacode.h>

#include <ctime>
#include <string>

namespace
{
std::mutex g_call_frames_mutex;
std::unordered_map<lua_State*, std::vector<LuauBridgeCallFrame>> g_call_frames;
thread_local std::string g_trampoline_error;

std::int64_t thread_cpu_ns()
{
    timespec now{};
    clock_gettime(CLOCK_THREAD_CPUTIME_ID, &now);
    return static_cast<std::int64_t>(now.tv_sec) * 1000000000LL + now.tv_nsec;
}

LuauBridgeVm* vm_from_state(lua_State* state)
{
    return static_cast<LuauBridgeVm*>(lua_callbacks(state)->userdata);
}

void interrupt_callback(lua_State* state, int gc)
{
    (void)gc;
    LuauBridgeVm* vm = vm_from_state(state);
    if (vm == nullptr || !vm->call_deadline_active)
    {
        return;
    }

    if (thread_cpu_ns() < vm->call_deadline_cpu_ns)
    {
        return;
    }

    vm->call_deadline_active = false;
    luaL_error(state, "script exceeded its time budget (%d ms)", vm->call_budget_ms);
}
}

namespace luau_bridge
{
void copy_text(char* buffer, int buffer_length, const std::string& text)
{
    if (buffer == nullptr || buffer_length <= 0)
    {
        return;
    }

    const size_t copy_length = std::min<size_t>(text.size(), static_cast<size_t>(buffer_length - 1));
    std::memcpy(buffer, text.data(), copy_length);
    buffer[copy_length] = '\0';
}

void copy_lua_error(lua_State* state, char* buffer, int buffer_length, const char* fallback)
{
    if (buffer == nullptr || buffer_length <= 0)
    {
        return;
    }

    const char* error = lua_tostring(state, -1);
    copy_text(buffer, buffer_length, error != nullptr ? error : fallback);
}

void push_call_frame(lua_State* state)
{
    std::lock_guard<std::mutex> lock(g_call_frames_mutex);
    g_call_frames[state].push_back({lua_gettop(state), {}});
}

LuauBridgeCallFrame* current_call_frame(lua_State* state)
{
    std::lock_guard<std::mutex> lock(g_call_frames_mutex);
    auto found = g_call_frames.find(state);
    if (found == g_call_frames.end() || found->second.empty())
    {
        return nullptr;
    }

    return &found->second.back();
}

std::string pop_call_frame(lua_State* state)
{
    std::lock_guard<std::mutex> lock(g_call_frames_mutex);
    auto found = g_call_frames.find(state);
    if (found == g_call_frames.end() || found->second.empty())
    {
        return {};
    }

    std::string error = found->second.back().error;
    found->second.pop_back();
    if (found->second.empty())
    {
        g_call_frames.erase(found);
    }

    return error;
}

void begin_call_budget(LuauBridgeVm* vm)
{
    const std::int64_t budget_ns = static_cast<std::int64_t>(vm->call_budget_ms) * 1000000LL;
    vm->call_deadline_cpu_ns = thread_cpu_ns() + budget_ns;
    vm->call_deadline_active = true;
}

void end_call_budget(LuauBridgeVm* vm)
{
    vm->call_deadline_active = false;
}

int host_function_trampoline(lua_State* state)
{
    LuauBridgeVm* vm = vm_from_state(state);
    const int function_id = lua_tointegerx(state, lua_upvalueindex(1), nullptr);
    push_call_frame(state);
    const int result = vm->host_callback(vm->user_data, function_id, state);
    g_trampoline_error = pop_call_frame(state);
    if (result >= 0)
    {
        return result;
    }

    if (g_trampoline_error.empty())
    {
        g_trampoline_error = "host function failed";
    }

    lua_pushlstring(state, g_trampoline_error.data(), g_trampoline_error.size());
    lua_error(state);
    return 0;
}

int traceback(lua_State* state)
{
    const char* message = lua_tostring(state, 1);
    if (message == nullptr)
    {
        message = "(error object is not a string)";
    }

    luaL_traceback(state, state, message, 1);
    const char* traced = lua_tostring(state, -1);
    if (traced == nullptr)
    {
        return 1;
    }

    std::string labelled = traced;
    const size_t first_line_end = labelled.find('\n');
    if (first_line_end == std::string::npos)
    {
        labelled += "\nstack:";
    }
    else
    {
        labelled.insert(first_line_end + 1, "stack:\n");
    }

    lua_pushlstring(state, labelled.data(), labelled.size());
    return 1;
}
}

LUAU_BRIDGE_API void* luau_bridge_vm_create(LuauBridgeHostCallback host_callback, void* user_data)
{
    if (host_callback == nullptr)
    {
        return nullptr;
    }

    lua_State* state = luaL_newstate();
    if (state == nullptr)
    {
        return nullptr;
    }

    auto* vm = new LuauBridgeVm{
        state,
        host_callback,
        user_data,
        false,
        20,
        false,
        0};
    luaL_openlibs(state);
    lua_callbacks(state)->userdata = vm;
    lua_callbacks(state)->interrupt = interrupt_callback;
    return vm;
}

LUAU_BRIDGE_API void luau_bridge_vm_destroy(void* vm_pointer)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr)
    {
        return;
    }

    lua_close(vm->state);
    delete vm;
}

LUAU_BRIDGE_API int luau_bridge_register_function(
    void* vm_pointer,
    const char* namespace_name,
    const char* function_name,
    int function_id)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || function_name == nullptr || function_name[0] == '\0' || vm->sealed)
    {
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    int table_index = LUA_GLOBALSINDEX;
    const bool has_namespace = namespace_name != nullptr && namespace_name[0] != '\0';
    if (has_namespace)
    {
        lua_getglobal(state, namespace_name);
        if (lua_isnil(state, -1))
        {
            lua_pop(state, 1);
            lua_createtable(state, 0, 4);
            lua_pushvalue(state, -1);
            lua_setglobal(state, namespace_name);
        }
        else if (!lua_istable(state, -1))
        {
            lua_settop(state, initial_top);
            return 0;
        }

        table_index = lua_gettop(state);
    }

    lua_pushinteger(state, function_id);
    lua_pushcclosure(state, luau_bridge::host_function_trampoline, function_name, 1);
    lua_setfield(state, table_index, function_name);
    lua_settop(state, initial_top);
    return 1;
}

LUAU_BRIDGE_API void luau_bridge_vm_seal(void* vm_pointer)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || vm->sealed)
    {
        return;
    }

    luaL_sandbox(vm->state);
    vm->sealed = true;
}

LUAU_BRIDGE_API void luau_bridge_vm_set_call_budget_ms(void* vm_pointer, int milliseconds)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || milliseconds <= 0)
    {
        return;
    }

    vm->call_budget_ms = milliseconds;
}
