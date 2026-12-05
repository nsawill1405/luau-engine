#!/usr/bin/env python3
"""Drives tools/run-mcp.sh over stdio and prints each tool result."""

import json
import subprocess
import sys
import time
from pathlib import Path
from typing import Any

REPO_ROOT: Path = Path(__file__).resolve().parent.parent
SERVER_SCRIPT: Path = REPO_ROOT / "tools" / "run-mcp.sh"
PROTOCOL_VERSION: str = "2025-06-18"
PREVIEW_LENGTH: int = 600


class McpClient:
    def __init__(self, process: subprocess.Popen) -> None:
        self.process = process
        self.next_id = 1

    def notify(self, method: str, params: dict[str, Any] | None = None) -> None:
        message: dict[str, Any] = {"jsonrpc": "2.0", "method": method}
        if params is not None:
            message["params"] = params
        self.send(message)

    def request(self, method: str, params: dict[str, Any]) -> dict[str, Any]:
        request_id = self.next_id
        self.next_id += 1
        self.send({"jsonrpc": "2.0", "id": request_id, "method": method, "params": params})
        while True:
            line = self.process.stdout.readline()
            if not line:
                raise RuntimeError("Server closed stdout before answering " + method)
            message = json.loads(line)
            if message.get("id") != request_id:
                continue
            if "error" in message:
                raise RuntimeError(method + " failed: " + json.dumps(message["error"]))
            return message["result"]

    def call_tool(self, name: str, arguments: dict[str, Any]) -> dict[str, Any]:
        result = self.request("tools/call", {"name": name, "arguments": arguments})
        if result.get("isError"):
            raise RuntimeError(name + " returned an error: " + json.dumps(result["content"]))
        return result

    def send(self, message: dict[str, Any]) -> None:
        self.process.stdin.write(json.dumps(message) + "\n")
        self.process.stdin.flush()


def first_text(result: dict[str, Any]) -> str:
    for block in result["content"]:
        if block["type"] == "text":
            return block["text"]
    raise RuntimeError("Tool result had no text content")


def describe_blocks(result: dict[str, Any]) -> str:
    descriptions = []
    for block in result["content"]:
        if block["type"] == "image":
            descriptions.append("image " + block["mimeType"] + " (" + str(len(block["data"])) + " base64 chars)")
        else:
            descriptions.append(block["type"])
    return ", ".join(descriptions)


def print_step(title: str, body: str) -> None:
    print("== " + title)
    if len(body) > PREVIEW_LENGTH:
        body = body[:PREVIEW_LENGTH] + " ..."
    print(body)


def run_smoke(client: McpClient, work_directory: str) -> None:
    initialize_params = {
        "protocolVersion": PROTOCOL_VERSION,
        "capabilities": {},
        "clientInfo": {"name": "mcp-smoke", "version": "1.0"},
    }
    initialized = client.request("initialize", initialize_params)
    print_step("initialize", json.dumps(initialized["serverInfo"]))
    client.notify("notifications/initialized")

    tool_list = client.request("tools/list", {})
    tool_names = sorted(tool["name"] for tool in tool_list["tools"])
    print_step("tools/list", ", ".join(tool_names))

    scene_path = work_directory + "/smoke.scene"
    created = client.call_tool("create_scene", {"path": scene_path, "withStarterObjects": True})
    print_step("create_scene", first_text(created))

    added = client.call_tool("add_object", {"path": scene_path, "name": "Smoke Crate", "kind": "mesh"})
    print_step("add_object", first_text(added))

    scene = client.call_tool("read_scene", {"path": scene_path})
    scene_json = json.loads(first_text(scene))
    object_names = [scene_object["name"] for scene_object in scene_json["objects"]]
    print_step("read_scene", str(len(object_names)) + " objects: " + ", ".join(object_names))

    output_path = work_directory + "/editor.png"
    render_arguments = {"outputPath": output_path, "scenePath": scene_path, "width": 1600, "height": 1000}
    rendered = client.call_tool("render_editor", render_arguments)
    print_step("render_editor", first_text(rendered) + "\ncontent: " + describe_blocks(rendered))

    scene_render_path = work_directory + "/scene.png"
    scene_render_arguments = {"scenePath": scene_path, "outputPath": scene_render_path, "width": 640, "height": 360}
    scene_rendered = client.call_tool("render_scene", scene_render_arguments)
    print_step("render_scene", first_text(scene_rendered) + "\ncontent: " + describe_blocks(scene_rendered))

    run_output_path = work_directory + "/run.png"
    run_arguments = {"scenePath": scene_path, "frames": 30, "outputPath": run_output_path}
    scene_run = client.call_tool("run_scene", run_arguments)
    print_step("run_scene", first_text(scene_run) + "\ncontent: " + describe_blocks(scene_run))


def main() -> int:
    timestamp = time.strftime("%Y%m%d-%H%M%S")
    work_directory = "artifacts/mcp-smoke/" + timestamp
    process = subprocess.Popen(
        ["bash", str(SERVER_SCRIPT)],
        cwd=str(REPO_ROOT),
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        stderr=sys.stderr,
        text=True,
    )
    client = McpClient(process)
    try:
        run_smoke(client, work_directory)
    finally:
        process.stdin.close()
        process.wait(timeout=30)
    return 0


if __name__ == "__main__":
    sys.exit(main())
