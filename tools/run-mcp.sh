#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT="$ROOT/tools/LuauEngine.Mcp/LuauEngine.Mcp.csproj"
SERVER_DLL="$ROOT/tools/LuauEngine.Mcp/bin/Release/net8.0/LuauEngine.Mcp.dll"

# lets the net8.0 build run on machines that only have a newer runtime
export DOTNET_ROLL_FORWARD=Major

# stdout is the MCP protocol stream, so build output has to go to stderr
dotnet build "$PROJECT" --configuration Release --nologo --verbosity quiet 1>&2

exec dotnet "$SERVER_DLL" --root "$ROOT"
