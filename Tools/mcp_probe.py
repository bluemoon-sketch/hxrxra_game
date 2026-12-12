"""Inspect/test installed local Unity and Blender MCP servers.

Run with ~/.local/share/hxrxra-mcp/venv/Scripts/python.exe.
No server calls are made beyond initialize and discovery unless requested.
"""
import argparse
import asyncio
import json
import os
from pathlib import Path
from contextlib import asynccontextmanager
from datetime import timedelta

from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client
from mcp.client.streamable_http import streamable_http_client


@asynccontextmanager
async def connection(server):
    if server == "unity":
        async with streamable_http_client("http://127.0.0.1:8080/mcp") as (reader, writer, _):
            async with ClientSession(reader, writer, read_timeout_seconds=timedelta(seconds=45)) as session:
                await session.initialize()
                yield session
    else:
        command = Path.home() / ".local/share/hxrxra-mcp/venv/Scripts/mcp-for-blender.exe"
        parameters = StdioServerParameters(command=str(command), env={**os.environ, "DISABLE_TELEMETRY": "true"})
        async with stdio_client(parameters) as (reader, writer):
            async with ClientSession(reader, writer, read_timeout_seconds=timedelta(seconds=45)) as session:
                await session.initialize()
                yield session


async def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("server", choices=["unity", "blender"])
    parser.add_argument("--tool")
    parser.add_argument("--arguments", default="{}")
    parser.add_argument("--arguments-file")
    parser.add_argument("--resource")
    parser.add_argument("--schema")
    args = parser.parse_args()
    async with connection(args.server) as session:
        if args.tool:
            payload = Path(args.arguments_file).read_text(encoding="utf-8-sig") if args.arguments_file else args.arguments
            result = await session.call_tool(args.tool, json.loads(payload))
        elif args.resource:
            result = await session.read_resource(args.resource)
        else:
            tools = await session.list_tools()
            if args.schema:
                result = next(t for t in tools.tools if t.name == args.schema)
            else:
                resources = await session.list_resources()
                result = {"tools": [t.name for t in tools.tools], "resources": [str(r.uri) for r in resources.resources]}
        print(json.dumps(result.model_dump(mode="json") if hasattr(result, "model_dump") else result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    asyncio.run(main())
