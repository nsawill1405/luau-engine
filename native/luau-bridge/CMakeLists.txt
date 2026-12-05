cmake_minimum_required(VERSION 3.20)
project(luau_bridge LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(LUAU_BUILD_CLI OFF CACHE BOOL "" FORCE)
set(LUAU_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(LUAU_BUILD_WEB OFF CACHE BOOL "" FORCE)
set(LUAU_EXTERN_C ON CACHE BOOL "" FORCE)

include(FetchContent)
# Luau 0.749, pinned by commit archive because the commit hash is immutable.
FetchContent_Declare(
    luau
    URL https://github.com/luau-lang/luau/archive/5d0e79e61d11ac01888802afabf2476d4e18a0f4.tar.gz
    URL_HASH SHA256=0a2c4e40177a4c46fd471169c1b6585aa76dc0de139ad2d2c3ddf7c020f946b5
)
FetchContent_MakeAvailable(luau)

add_library(luau_bridge SHARED src/bridge_calls.cpp src/bridge_core.cpp src/bridge_modules.cpp)
target_link_libraries(luau_bridge PRIVATE Luau.VM Luau.Compiler)
set_target_properties(luau_bridge PROPERTIES PREFIX "lib")
