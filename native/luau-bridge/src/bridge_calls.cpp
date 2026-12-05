#include "bridge_common.hpp"

LUAU_BRIDGE_API int luau_bridge_call_arg_count(void* call)
{
    auto* state = static_cast<lua_State*>(call);
    LuauBridgeCallFrame* frame = luau_bridge::current_call_frame(state);
    return frame != nullptr ? frame->argument_count : lua_gettop(state);
}

LUAU_BRIDGE_API int luau_bridge_call_arg_type(void* call, int index)
{
    auto* state = static_cast<lua_State*>(call);
    switch (lua_type(state, index))
    {
    case LUA_TNIL:
        return 0;
    case LUA_TBOOLEAN:
        return 1;
    case LUA_TNUMBER:
        return 2;
    case LUA_TSTRING:
        return 3;
    case LUA_TVECTOR:
        return 4;
    case LUA_TTABLE:
        return 5;
    case LUA_TFUNCTION:
        return 6;
    case LUA_TUSERDATA:
        return 7;
    default:
        return 8;
    }
}

LUAU_BRIDGE_API double luau_bridge_call_arg_number(void* call, int index)
{
    return lua_tonumberx(static_cast<lua_State*>(call), index, nullptr);
}

LUAU_BRIDGE_API int luau_bridge_call_arg_boolean(void* call, int index)
{
    return lua_toboolean(static_cast<lua_State*>(call), index);
}

LUAU_BRIDGE_API const char* luau_bridge_call_arg_string(void* call, int index, int* length)
{
    size_t string_length = 0;
    const char* value = lua_tolstring(static_cast<lua_State*>(call), index, &string_length);
    if (length != nullptr)
    {
        *length = static_cast<int>(string_length);
    }

    return value;
}

LUAU_BRIDGE_API int luau_bridge_call_arg_vector(void* call, int index, float* x, float* y, float* z)
{
    const LUA_VECTOR_TYPE* vector = lua_tovector(static_cast<lua_State*>(call), index);
    if (vector == nullptr)
    {
        return 0;
    }

    *x = static_cast<float>(vector[0]);
    *y = static_cast<float>(vector[1]);
    *z = static_cast<float>(vector[2]);
    return 1;
}

LUAU_BRIDGE_API void luau_bridge_call_set_error(void* call, const char* message, int length)
{
    auto* state = static_cast<lua_State*>(call);
    LuauBridgeCallFrame* frame = luau_bridge::current_call_frame(state);
    if (frame == nullptr || message == nullptr || length < 0)
    {
        return;
    }

    frame->error.assign(message, static_cast<size_t>(length));
}

LUAU_BRIDGE_API void luau_bridge_call_push_nil(void* call)
{
    lua_pushnil(static_cast<lua_State*>(call));
}

LUAU_BRIDGE_API void luau_bridge_call_push_boolean(void* call, int value)
{
    lua_pushboolean(static_cast<lua_State*>(call), value);
}

LUAU_BRIDGE_API void luau_bridge_call_push_number(void* call, double value)
{
    lua_pushnumber(static_cast<lua_State*>(call), value);
}

LUAU_BRIDGE_API void luau_bridge_call_push_string(void* call, const char* value, int length)
{
    lua_pushlstring(static_cast<lua_State*>(call), value, static_cast<size_t>(length));
}

LUAU_BRIDGE_API void luau_bridge_call_push_vector(void* call, float x, float y, float z)
{
#if LUA_VECTOR_SIZE == 4
    lua_pushvector(static_cast<lua_State*>(call), x, y, z, 0.0f);
#else
    lua_pushvector(static_cast<lua_State*>(call), x, y, z);
#endif
}

LUAU_BRIDGE_API void luau_bridge_call_push_number_array(void* call, const double* values, int count)
{
    auto* state = static_cast<lua_State*>(call);
    if (count < 0 || (values == nullptr && count > 0))
    {
        lua_pushnil(state);
        return;
    }

    lua_createtable(state, count, 0);
    for (int index = 0; index < count; index++)
    {
        lua_pushnumber(state, values[index]);
        lua_rawseti(state, -2, index + 1);
    }
}
