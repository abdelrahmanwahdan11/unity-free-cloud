#!/usr/bin/env bash
set -euo pipefail

# Launches Blender LTS headlessly via xvfb-run with blender_mcp addon enabled
# and Allow Online Access (use_online_access = True) listening on port 9876.
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
BLENDER_BIN="${BLENDER_BIN:-$(command -v blender || echo "$HOME/.local/bin/blender")}"
MCP_PORT="${BLENDER_MCP_PORT:-9876}"
LOG_FILE="${BLENDER_MCP_LOG_FILE:-/tmp/blender-mcp.log}"
PID_FILE="${BLENDER_MCP_PID_FILE:-/tmp/blender-mcp.pid}"
BLEND_FILE="${1:-}"

export PATH="$HOME/.local/bin:/opt/pipx/bin:$PATH"

if [[ ! -x "$BLENDER_BIN" ]]; then
  echo "Error: Blender executable not found at $BLENDER_BIN" >&2
  exit 1
fi

if [[ -f "$PID_FILE" ]] && kill -0 "$(cat "$PID_FILE")" 2>/dev/null; then
  echo "Blender MCP is already running (PID $(cat "$PID_FILE")) on port $MCP_PORT. Log: $LOG_FILE"
  exit 0
fi

# Bootstrap script ensures addon is enabled, online access is allowed, and socket server runs on MCP_PORT
BOOTSTRAP_PY="/tmp/blender_mcp_bootstrap.py"
cat > "$BOOTSTRAP_PY" <<PYEOF
import bpy
import os

port = int(os.environ.get("BLENDER_MCP_PORT", "9876"))

# Enable Allow Online Access (Blender 4.2+ preference)
try:
    bpy.context.preferences.system.use_online_access = True
except Exception as e:
    print(f"[blender_mcp_bootstrap] Note use_online_access: {e}")

# Enable blender_mcp addon
enabled = False
for mod_name in ("blender_mcp", "addon"):
    try:
        bpy.ops.preferences.addon_enable(module=mod_name)
        enabled = True
        print(f"[blender_mcp_bootstrap] Enabled addon module: {mod_name}")
        break
    except Exception as e:
        print(f"[blender_mcp_bootstrap] Could not enable {mod_name}: {e}")

if not enabled:
    print("[blender_mcp_bootstrap] Warning: blender_mcp addon not yet registered in addons dir.")

# Configure port & start MCP socket server
try:
    scene = bpy.context.scene
    if hasattr(scene, "blendermcp_port"):
        scene.blendermcp_port = port
    if hasattr(bpy.ops, "blendermcp") and hasattr(bpy.ops.blendermcp, "start_server"):
        bpy.ops.blendermcp.start_server()
        print(f"[blender_mcp_bootstrap] Started BlenderMCP server on 127.0.0.1:{port}")
    else:
        print("[blender_mcp_bootstrap] blendermcp.start_server operator not found; checking module directly...")
        import blender_mcp
        if hasattr(blender_mcp, "BlenderMCPServer"):
            srv = blender_mcp.BlenderMCPServer(host="localhost", port=port)
            srv.start()
            bpy.app.driver_namespace["blendermcp_server"] = srv
            print(f"[blender_mcp_bootstrap] Started BlenderMCPServer directly on 127.0.0.1:{port}")
except Exception as e:
    print(f"[blender_mcp_bootstrap] Error starting server: {e}")

try:
    bpy.ops.wm.save_userpref()
except Exception:
    pass
PYEOF

export BLENDER_MCP_PORT="$MCP_PORT"
ARGS=(--python "$BOOTSTRAP_PY")
if [[ -n "$BLEND_FILE" && -f "$BLEND_FILE" ]]; then
  ARGS=("$BLEND_FILE" "${ARGS[@]}")
fi

echo "Starting Blender LTS + blender_mcp via xvfb-run on port $MCP_PORT ..."
nohup xvfb-run -a -s "-screen 0 1280x720x24" "$BLENDER_BIN" "${ARGS[@]}" >"$LOG_FILE" 2>&1 &
BPID=$!
echo "$BPID" > "$PID_FILE"
echo "Launched Blender MCP (PID $BPID). Log: $LOG_FILE"
PY_WAIT=0
while [[ $PY_WAIT -lt 20 ]]; do
  if python3 -c "import socket; s=socket.create_connection(('127.0.0.1',$MCP_PORT),0.5); s.close()" 2>/dev/null; then
    echo "Blender MCP socket is READY on 127.0.0.1:$MCP_PORT"
    exit 0
  fi
  sleep 1
  PY_WAIT=$((PY_WAIT + 1))
done
echo "Warning: Blender launched (PID $BPID) but port $MCP_PORT did not respond within 20s; check $LOG_FILE" >&2
