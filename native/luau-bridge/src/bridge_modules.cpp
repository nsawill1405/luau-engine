#include "bridge_common.hpp"

#include <luacode.h>

#include <cstdlib>
#include <string>

namespace
{
void clear_error(char* error_buffer, int error_buffer_length)
{
    if (error_buffer != nullptr && error_buffer_length > 0)
    {
        error_buffer[0] = '\0';
    }
}

void set_error_text(char* error_buffer, int error_buffer_length, const char* text)
{
    luau_bridge::copy_text(error_buffer, error_buffer_length, text != nullptr ? text : "Luau call failed.");
}

int load_chunk(lua_State* thread, const char* chunk_name, const char* source, char* error_buffer, int error_buffer_length)
{
    size_t bytecode_size = 0;
    char* bytecode = luau_compile(source, std::strlen(source), nullptr, &bytecode_size);
    if (bytecode == nullptr)
    {
        set_error_text(error_buffer, error_buffer_length, "Luau compilation failed.");
        return 0;
    }

    const std::string full_chunk_name = std::string("@") + chunk_name;
    const int load_status = luau_load(thread, full_chunk_name.c_str(), bytecode, bytecode_size, 0);
    std::free(bytecode);
    if (load_status != 0)
    {
        luau_bridge::copy_lua_error(thread, error_buffer, error_buffer_length, "Luau compilation failed.");
        return 0;
    }

    return 1;
}
}

LUAU_BRIDGE_API int luau_bridge_load_module(
    void* vm_pointer,
    const char* chunk_name,
    const char* source,
    int* out_module_ref,
    char* error_buffer,
    int error_buffer_length)
{
    clear_error(error_buffer, error_buffer_length);
    if (out_module_ref != nullptr)
    {
        *out_module_ref = 0;
    }

    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || chunk_name == nullptr || source == nullptr || out_module_ref == nullptr)
    {
        set_error_text(error_buffer, error_buffer_length, "Missing Luau VM, chunk name, source, or module reference output.");
        return 0;
    }

    lua_State* main_state = vm->state;
    const int main_top = lua_gettop(main_state);
    lua_State* thread = lua_newthread(main_state);
    luaL_sandboxthread(thread);
    if (!load_chunk(thread, chunk_name, source, error_buffer, error_buffer_length))
    {
        lua_settop(main_state, main_top);
        return 0;
    }

    luau_bridge::begin_call_budget(vm);
    const int initial_thread_top = lua_gettop(thread);
    lua_pushcfunction(thread, luau_bridge::traceback, "traceback");
    lua_insert(thread, initial_thread_top);
    const int status = lua_pcall(thread, 0, 1, initial_thread_top);
    luau_bridge::end_call_budget(vm);
    if (status != 0)
    {
        luau_bridge::copy_lua_error(thread, error_buffer, error_buffer_length, "Luau module failed.");
        lua_settop(main_state, main_top);
        return 0;
    }

    if (!lua_istable(thread, -1))
    {
        set_error_text(error_buffer, error_buffer_length, "Luau module must return a table.");
        lua_settop(main_state, main_top);
        return 0;
    }

    *out_module_ref = lua_ref(thread, -1);
    lua_settop(main_state, main_top);
    return 1;
}

LUAU_BRIDGE_API int luau_bridge_create_instance(void* vm_pointer, int module_ref, int* out_instance_ref)
{
    if (out_instance_ref != nullptr)
    {
        *out_instance_ref = 0;
    }

    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || out_instance_ref == nullptr)
    {
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_createtable(state, 0, 8);
    lua_createtable(state, 0, 1);
    lua_getref(state, module_ref);
    if (!lua_istable(state, -1))
    {
        lua_settop(state, initial_top);
        return 0;
    }

    lua_setfield(state, -2, "__index");
    lua_setmetatable(state, -2);
    *out_instance_ref = lua_ref(state, -1);
    lua_settop(state, initial_top);
    return *out_instance_ref > 0 ? 1 : 0;
}

LUAU_BRIDGE_API int luau_bridge_instance_set_number(void* vm_pointer, int instance_ref, const char* key, double value)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || key == nullptr)
    {
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_getref(state, instance_ref);
    lua_pushnumber(state, value);
    lua_setfield(state, -2, key);
    lua_settop(state, initial_top);
    return 1;
}

LUAU_BRIDGE_API int luau_bridge_instance_set_boolean(void* vm_pointer, int instance_ref, const char* key, int value)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || key == nullptr)
    {
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_getref(state, instance_ref);
    lua_pushboolean(state, value);
    lua_setfield(state, -2, key);
    lua_settop(state, initial_top);
    return 1;
}

LUAU_BRIDGE_API int luau_bridge_instance_set_string(
    void* vm_pointer,
    int instance_ref,
    const char* key,
    const char* value,
    int length)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || key == nullptr || value == nullptr || length < 0)
    {
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_getref(state, instance_ref);
    lua_pushlstring(state, value, static_cast<size_t>(length));
    lua_setfield(state, -2, key);
    lua_settop(state, initial_top);
    return 1;
}

LUAU_BRIDGE_API int luau_bridge_instance_set_vector(
    void* vm_pointer,
    int instance_ref,
    const char* key,
    float x,
    float y,
    float z)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || key == nullptr)
    {
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_getref(state, instance_ref);
#if LUA_VECTOR_SIZE == 4
    lua_pushvector(state, x, y, z, 0.0f);
#else
    lua_pushvector(state, x, y, z);
#endif
    lua_setfield(state, -2, key);
    lua_settop(state, initial_top);
    return 1;
}

LUAU_BRIDGE_API int luau_bridge_instance_get_field(
    void* vm_pointer,
    int instance_ref,
    const char* key,
    int* out_type,
    double* out_number,
    float* out_vector,
    char* string_buffer,
    int string_buffer_length,
    int* out_string_length)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || key == nullptr || out_type == nullptr)
    {
        return 0;
    }

    *out_type = 0;
    if (out_string_length != nullptr)
    {
        *out_string_length = 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_getref(state, instance_ref);
    if (!lua_istable(state, -1))
    {
        lua_settop(state, initial_top);
        return 0;
    }

    // raw lookup: synced fields live on the instance itself, and a metamethod could raise outside a pcall
    lua_pushstring(state, key);
    lua_rawget(state, -2);
    switch (lua_type(state, -1))
    {
    case LUA_TNIL:
        *out_type = 0;
        break;
    case LUA_TBOOLEAN:
        *out_type = 1;
        if (out_number != nullptr)
        {
            *out_number = lua_toboolean(state, -1) != 0 ? 1.0 : 0.0;
        }
        break;
    case LUA_TNUMBER:
        *out_type = 2;
        if (out_number != nullptr)
        {
            *out_number = lua_tonumberx(state, -1, nullptr);
        }
        break;
    case LUA_TSTRING:
    {
        *out_type = 3;
        size_t string_length = 0;
        const char* value = lua_tolstring(state, -1, &string_length);
        if (out_string_length != nullptr)
        {
            *out_string_length = static_cast<int>(string_length);
        }

        if (string_buffer != nullptr && string_buffer_length > 0 && value != nullptr)
        {
            const size_t copy_length = string_length < static_cast<size_t>(string_buffer_length - 1)
                ? string_length
                : static_cast<size_t>(string_buffer_length - 1);
            memcpy(string_buffer, value, copy_length);
            string_buffer[copy_length] = '\0';
        }
        break;
    }
    case LUA_TVECTOR:
    {
        *out_type = 4;
        const LUA_VECTOR_TYPE* vector = lua_tovector(state, -1);
        if (out_vector != nullptr && vector != nullptr)
        {
            out_vector[0] = static_cast<float>(vector[0]);
            out_vector[1] = static_cast<float>(vector[1]);
            out_vector[2] = static_cast<float>(vector[2]);
        }
        break;
    }
    case LUA_TTABLE:
        *out_type = 5;
        break;
    case LUA_TFUNCTION:
        *out_type = 6;
        break;
    case LUA_TUSERDATA:
        *out_type = 7;
        break;
    default:
        *out_type = 8;
        break;
    }

    lua_settop(state, initial_top);
    return 1;
}

LUAU_BRIDGE_API void luau_bridge_release_ref(void* vm_pointer, int reference)
{
    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr)
    {
        return;
    }

    lua_unref(vm->state, reference);
}

LUAU_BRIDGE_API int luau_bridge_call_method(
    void* vm_pointer,
    int instance_ref,
    const char* method_name,
    int has_number_arg,
    double number_arg,
    int* out_called,
    char* error_buffer,
    int error_buffer_length)
{
    clear_error(error_buffer, error_buffer_length);
    if (out_called != nullptr)
    {
        *out_called = 0;
    }

    auto* vm = static_cast<LuauBridgeVm*>(vm_pointer);
    if (vm == nullptr || method_name == nullptr || out_called == nullptr)
    {
        set_error_text(error_buffer, error_buffer_length, "Missing Luau VM, method name, or called output.");
        return 0;
    }

    lua_State* state = vm->state;
    const int initial_top = lua_gettop(state);
    lua_pushcfunction(state, luau_bridge::traceback, "traceback");
    const int error_handler = lua_gettop(state);
    lua_getref(state, instance_ref);
    if (!lua_istable(state, -1))
    {
        set_error_text(error_buffer, error_buffer_length, "Luau instance reference is not a table.");
        lua_settop(state, initial_top);
        return 0;
    }

    lua_getfield(state, -1, method_name);
    if (lua_isnil(state, -1))
    {
        lua_settop(state, initial_top);
        return 1;
    }

    if (!lua_isfunction(state, -1))
    {
        set_error_text(error_buffer, error_buffer_length, "Luau instance method is not a function.");
        lua_settop(state, initial_top);
        return 0;
    }

    lua_pushvalue(state, -2);
    int argument_count = 1;
    if (has_number_arg != 0)
    {
        lua_pushnumber(state, number_arg);
        argument_count++;
    }

    luau_bridge::begin_call_budget(vm);
    const int status = lua_pcall(state, argument_count, 0, error_handler);
    luau_bridge::end_call_budget(vm);
    if (status != 0)
    {
        luau_bridge::copy_lua_error(state, error_buffer, error_buffer_length, "Luau method failed.");
        lua_settop(state, initial_top);
        return 0;
    }

    *out_called = 1;
    lua_settop(state, initial_top);
    return 1;
}
