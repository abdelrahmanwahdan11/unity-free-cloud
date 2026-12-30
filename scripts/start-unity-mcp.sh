#!/usr/bin/env bash
set -euo pipefail

# Background launcher for Unity Editor (headless/batchmode) connected to Unity-MCP.
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT_PATH="$REPO_ROOT/UnityProject"
LOG_FILE="${UNITY_MCP_LOG_FILE:-/tmp/unity-mcp-editor.log}"
PID_FILE="${UNITY_MCP_PID_FILE:-/tmp/unity-mcp-editor.pid}"
MCP_HOST="${UNITY_MCP_HOST:-http://127.0.0.1:8080}"
MCP_AUTH="${UNITY_MCP_AUTH_OPTION:-none}"
MCP_START_SERVER="${UNITY_MCP_START_SERVER:-true}"

export PATH="$HOME/.local/bin:$PATH"

if [[ ! -d "$PROJECT_PATH/Assets" || ! -f "$PROJECT_PATH/Packages/manifest.json" ]]; then
  echo "Error: Unity project not found at $PROJECT_PATH" >&2
  exit 1
fi

if ! command -v unity-editor >/dev/null 2>&1; then
  echo "Error: unity-editor not found on PATH (~/.local/bin)." >&2
  exit 1
fi

if command -v unity >/dev/null 2>&1; then
  if ! unity license status --no-banner --non-interactive 2>/dev/null | grep -q "Assigned"; then
    echo "No active Unity license detected; attempting silent Personal activation..."
    if ! unity license activate --personal --accept-eula --no-banner --non-interactive >/dev/null 2>&1; then
      echo "Warning: Auto-activation failed. Run 'env BROWSER=echo unity auth login --insecure-storage' and 'unity license activate --personal --accept-eula' first." >&2
    fi
  fi
fi

if [[ -f "$PID_FILE" ]] && kill -0 "$(cat "$PID_FILE")" 2>/dev/null; then
  echo "Unity-MCP Editor is already running (PID $(cat "$PID_FILE")). Log: $LOG_FILE"
  exit 0
fi

export UNITY_MCP_HOST="$MCP_HOST"
export UNITY_MCP_KEEP_CONNECTED="true"
export UNITY_MCP_AUTH_OPTION="$MCP_AUTH"
export UNITY_MCP_START_SERVER="$MCP_START_SERVER"

if [[ "${1:-}" == "--with-blender" ]]; then
  shift
  "$SCRIPT_DIR/start-blender-mcp.sh" || echo "Warning: Blender MCP startup returned non-zero; continuing with Unity MCP." >&2
fi

if [[ "${1:-}" == "--cli" ]]; then
  shift
  exec npx --yes unity-mcp-cli open "$PROJECT_PATH" \
    --editor-path "$(command -v unity-editor)" \
    --url "$MCP_HOST" \
    --auth "$MCP_AUTH" \
    --keep-connected \
    --start-server "$MCP_START_SERVER" \
    --headless "$@"
fi

if [[ "${1:-}" == "--foreground" ]]; then
  exec unity-editor -batchmode -nographics -projectPath "$PROJECT_PATH" -logfile "$LOG_FILE"
fi

echo "Starting Unity Editor (headless) connected to Unity-MCP at $MCP_HOST ..."
nohup unity-editor -batchmode -nographics -projectPath "$PROJECT_PATH" -logfile "$LOG_FILE" >/dev/null 2>&1 &
EDITOR_PID=$!
echo "$EDITOR_PID" > "$PID_FILE"
echo "Launched Unity-MCP Editor (PID $EDITOR_PID). Log: $LOG_FILE"
echo "Stop with: kill $EDITOR_PID && rm -f $PID_FILE"
