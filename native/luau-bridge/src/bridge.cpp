#include <cstddef>
#include <cstdlib>
#include <cstring>
#include <string>

#include <lua.h>
#include <lualib.h>
#include <luacode.h>

#if defined(_WIN32)
#define LUAU_BRIDGE_API extern "C" __declspec(dllexport)
#else
#define LUAU_BRIDGE_API extern "C" __attribute__((visibility("default")))
#endif

namespace
{
void copy_error(lua_State* state, char* error_buffer, int error_buffer_length, const char* fallback)
{
    if (error_buffer == nullptr || error_buffer_length <= 0)
    {
        return;
    }

    const char* error = lua_tostring(state, -1);
    if (error == nullptr)
    {
        error = fallback;
    }

    std::strncpy(error_buffer, error, static_cast<size_t>(error_buffer_length) - 1);
    error_buffer[error_buffer_length - 1] = '\0';
}
}

LUAU_BRIDGE_API void* luau_bridge_create()
{
    lua_State* state = luaL_newstate();
    if (state != nullptr)
    {
        luaL_openlibs(state);
    }

    return state;
}

LUAU_BRIDGE_API void luau_bridge_destroy(void* state)
{
    if (state != nullptr)
    {
        lua_close(static_cast<lua_State*>(state));
    }
}


LUAU_BRIDGE_API void luau_bridge_set_number(void* state, const char* name, double value)
{
    if (state == nullptr || name == nullptr)
    {
        return;
    }

    lua_State* lua = static_cast<lua_State*>(state);
    lua_pushnumber(lua, value);
    lua_setglobal(lua, name);
}

LUAU_BRIDGE_API int luau_bridge_prepare_number_script(
    void* state,
    const char* script_id,
    const char* source,
    char* error_buffer,
    int error_buffer_length)
{
    if (error_buffer != nullptr && error_buffer_length > 0)
    {
        error_buffer[0] = '\0';
    }

    if (state == nullptr || script_id == nullptr || source == nullptr)
    {
        if (error_buffer != nullptr && error_buffer_length > 0)
        {
            std::strncpy(error_buffer, "Missing Luau state, script id, or source.", static_cast<size_t>(error_buffer_length) - 1);
            error_buffer[error_buffer_length - 1] = '\0';
        }

        return 1;
    }

    lua_State* lua = static_cast<lua_State*>(state);
    const int initial_top = lua_gettop(lua);
    size_t bytecode_size = 0;
    char* bytecode = luau_compile(source, std::strlen(source), nullptr, &bytecode_size);

    if (bytecode == nullptr)
    {
        copy_error(lua, error_buffer, error_buffer_length, "Luau compilation failed.");
        return 1;
    }

    if (luau_load(lua, "=prepared_script", bytecode, bytecode_size, 0) != 0)
    {
        copy_error(lua, error_buffer, error_buffer_length, "Luau compilation failed.");
        std::free(bytecode);
        lua_settop(lua, initial_top);
        return 1;
    }

    std::free(bytecode);
    const std::string key = std::string("__luau_bridge_script_") + script_id;
    lua_setfield(lua, LUA_REGISTRYINDEX, key.c_str());
    lua_settop(lua, initial_top);
    return 0;
}

LUAU_BRIDGE_API int luau_bridge_call_number_script(
    void* state,
    const char* script_id,
    double* number_result,
    int* has_number_result,
    char* error_buffer,
    int error_buffer_length)
{
    if (error_buffer != nullptr && error_buffer_length > 0)
    {
        error_buffer[0] = '\0';
    }

    if (number_result != nullptr)
    {
        *number_result = 0.0;
    }

    if (has_number_result != nullptr)
    {
        *has_number_result = 0;
    }

    if (state == nullptr || script_id == nullptr)
    {
        if (error_buffer != nullptr && error_buffer_length > 0)
        {
            std::strncpy(error_buffer, "Missing Luau state or script id.", static_cast<size_t>(error_buffer_length) - 1);
            error_buffer[error_buffer_length - 1] = '\0';
        }

        return 1;
    }

    lua_State* lua = static_cast<lua_State*>(state);
    const int initial_top = lua_gettop(lua);
    const std::string key = std::string("__luau_bridge_script_") + script_id;
    lua_getfield(lua, LUA_REGISTRYINDEX, key.c_str());
    if (!lua_isfunction(lua, -1))
    {
        if (error_buffer != nullptr && error_buffer_length > 0)
        {
            std::strncpy(error_buffer, "Prepared Luau script was not found.", static_cast<size_t>(error_buffer_length) - 1);
            error_buffer[error_buffer_length - 1] = '\0';
        }

        lua_settop(lua, initial_top);
        return 1;
    }

    if (lua_pcall(lua, 0, LUA_MULTRET, 0) != 0)
    {
        copy_error(lua, error_buffer, error_buffer_length, "Luau execution failed.");
        lua_settop(lua, initial_top);
        return 1;
    }

    const int result_count = lua_gettop(lua) - initial_top;
    if (result_count > 0 && number_result != nullptr && has_number_result != nullptr)
    {
        int is_number = 0;
        const double value = lua_tonumberx(lua, -1, &is_number);
        if (is_number != 0)
        {
            *number_result = value;
            *has_number_result = 1;
        }
    }

    lua_settop(lua, initial_top);
    return 0;
}

LUAU_BRIDGE_API int luau_bridge_execute_number(
    void* state,
    const char* source,
    double* number_result,
    int* has_number_result,
    char* error_buffer,
    int error_buffer_length)
{
    if (error_buffer != nullptr && error_buffer_length > 0)
    {
        error_buffer[0] = '\0';
    }

    if (number_result != nullptr)
    {
        *number_result = 0.0;
    }

    if (has_number_result != nullptr)
    {
        *has_number_result = 0;
    }

    if (state == nullptr || source == nullptr)
    {
        if (error_buffer != nullptr && error_buffer_length > 0)
        {
            std::strncpy(error_buffer, "Missing Luau state or source.", static_cast<size_t>(error_buffer_length) - 1);
            error_buffer[error_buffer_length - 1] = '\0';
        }

        return 1;
    }

    lua_State* lua = static_cast<lua_State*>(state);
    const int initial_top = lua_gettop(lua);
    size_t bytecode_size = 0;
    char* bytecode = luau_compile(source, std::strlen(source), nullptr, &bytecode_size);

    if (bytecode == nullptr)
    {
        copy_error(lua, error_buffer, error_buffer_length, "Luau compilation failed.");
        return 1;
    }

    if (luau_load(lua, "=stack_validation", bytecode, bytecode_size, 0) != 0)
    {
        copy_error(lua, error_buffer, error_buffer_length, "Luau compilation failed.");
        std::free(bytecode);
        lua_settop(lua, initial_top);
        return 1;
    }

    std::free(bytecode);

    if (lua_pcall(lua, 0, LUA_MULTRET, 0) != 0)
    {
        copy_error(lua, error_buffer, error_buffer_length, "Luau execution failed.");
        lua_settop(lua, initial_top);
        return 1;
    }

    const int result_count = lua_gettop(lua) - initial_top;
    if (result_count > 0 && number_result != nullptr && has_number_result != nullptr)
    {
        int is_number = 0;
        const double value = lua_tonumberx(lua, -1, &is_number);
        if (is_number != 0)
        {
            *number_result = value;
            *has_number_result = 1;
        }
    }

    lua_settop(lua, initial_top);
    return 0;
}
