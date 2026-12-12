# hxrxra_game MCP environment

Configured and verified on 2026-10-24 (Windows).

## Installed components

- Unity 6000.6.2f1: MCP for Unity 10.3.0, upstream tag `v10.3.0`, commit `aa5fc638d623f56178d50329d9ad8c541a57fe66`.
- Blender 5.3.0 Beta: MCP for Blender 2.2.4, commit `febcd90ece59c3416d7c55fd3723cea46bcaa59d`.
- Source checkouts and Python virtual environment: `C:/Users/verge/.local/share/hxrxra-mcp/`.
- Blender addon: `%APPDATA%/Blender Foundation/Blender/5.3/scripts/addons/blender_mcp.py`.
- Codex entries: `unity` (HTTP) and `blender` (stdio) in `C:/Users/verge/.codex/config.toml`.

Unity loads the pinned 10.3.0 editor package from `LocalPackages/MCPForUnity`. The local Python MCP service still uses the machine-specific environment above.

## Connections and startup

- Unity HTTP MCP endpoint: `http://127.0.0.1:8080/mcp`.
- Blender addon socket: `127.0.0.1:9876`. The stdio MCP server connects to it on demand.
- Opening this Unity project runs `Assets/Editor/HxrxraMcpConnection.cs`, which starts the local server without a console window if needed, then connects the editor. Manual retry: **Horora > Connect MCP**.
- Blender's addon is enabled in saved preferences and its automatic server start is enabled. Keep Blender open when using its tools.
- Codex's native tool discovery may require **Settings > MCP servers > Restart** after adding the entries. Both servers can already be called through `mcp_probe.py` in an existing chat.

## Verification

PowerShell, from the project root:

```powershell
$mcpPython = 'C:/Users/verge/.local/share/hxrxra-mcp/venv/Scripts/python.exe'
& $mcpPython Tools/mcp_probe.py unity
& $mcpPython Tools/mcp_probe.py blender
& $mcpPython Tools/mcp_probe.py unity --tool manage_scene --arguments '{"action":"get_active"}'
& $mcpPython Tools/mcp_probe.py blender --tool get_scene_info
```

The probe uses the MCP Python SDK (initialize, tools/list, resources/read, tools/call). Use `--schema TOOL` before forming an unfamiliar call. Blender server diagnostic output goes to stderr.

Verified: Unity MCP returned the `Horora` scene and its four root objects; Blender MCP returned Cube, Camera and Light, and confirmed addon enabled, server running and auto-start enabled. No scene content was changed by connection tests.

## Sources

- https://coplaydev.github.io/unity-mcp/getting-started/install
- https://github.com/ahujasid/mcp-for-blender
- https://learn.chatgpt.com/docs/extend/mcp
