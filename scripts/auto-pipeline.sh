#!/usr/bin/env bash
set -euo pipefail

# Master Auto-Pipeline bootstrapper for Unity 6.7 LTS + Blender LTS studio environment.
# Idempotent: checks Unity license (attempts silent personal activation if signed in),
# verifies CLI toolchains, and starts Blender MCP (port 9876 via xvfb-run) and Unity MCP.
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT_PATH="$REPO_ROOT/UnityProject"
export PATH="$HOME/.local/bin:/opt/pipx/bin:$PATH"

CHECK_ONLY=false
SKIP_UNITY=false
STATUS_ONLY=false
for arg in "$@"; do
  case "$arg" in
    --check-only) CHECK_ONLY=true ;;
    --skip-unity) SKIP_UNITY=true ;;
    --status) STATUS_ONLY=true ;;
  esac
done

echo "=== SkyBridge Studio Master Auto-Pipeline ==="

# 1. Verify binaries
for bin in unity unity-editor blender; do
  if command -v "$bin" >/dev/null 2>&1; then
    echo "[OK] $bin -> $(command -v "$bin")"
  else
    echo "[WARN] Missing binary on PATH: $bin" >&2
  fi
done

# 2. Verify / recover Unity Personal license
LICENSE_OK=false
if command -v unity >/dev/null 2>&1; then
  if unity license status --no-banner --non-interactive 2>/dev/null | grep -q "Assigned"; then
    echo "[OK] Unity Personal license is Assigned."
    LICENSE_OK=true
  else
    echo "[INFO] Unity license not active. Checking auth status..."
    if unity auth status --no-banner --non-interactive >/dev/null 2>&1 && ! $STATUS_ONLY; then
      echo "[INFO] Attempting silent Unity Personal license activation..."
      if unity license activate --personal --accept-eula --no-banner --non-interactive >/dev/null 2>&1; then
        echo "[OK] Unity Personal license re-activated automatically."
        LICENSE_OK=true
      else
        echo "[WARN] Silent license activation failed; run OAuth login manually." >&2
      fi
    else
      echo "[WARN] Unity auth session inactive. Run: env BROWSER=echo unity auth login --insecure-storage --no-banner" >&2
    fi
  fi
fi

# 3. Check MCP service status
BLENDER_PORT="${BLENDER_MCP_PORT:-9876}"
BLENDER_UP=false
if python3 -c "import socket; s=socket.create_connection(('127.0.0.1',$BLENDER_PORT),0.5); s.close()" 2>/dev/null; then
  echo "[OK] Blender MCP socket active on 127.0.0.1:$BLENDER_PORT"
  BLENDER_UP=true
else
  echo "[INFO] Blender MCP socket not listening on 127.0.0.1:$BLENDER_PORT"
fi

UNITY_PID_FILE="${UNITY_MCP_PID_FILE:-/tmp/unity-mcp-editor.pid}"
UNITY_UP=false
if [[ -f "$UNITY_PID_FILE" ]] && kill -0 "$(cat "$UNITY_PID_FILE")" 2>/dev/null; then
  echo "[OK] Unity-MCP Editor running (PID $(cat "$UNITY_PID_FILE"))"
  UNITY_UP=true
else
  echo "[INFO] Unity-MCP Editor not running"
fi

if $STATUS_ONLY || $CHECK_ONLY; then
  echo "[OK] Pre-flight check complete (license=$LICENSE_OK, blender_mcp=$BLENDER_UP, unity_mcp=$UNITY_UP)."
  exit 0
fi

# 4. Ensure Blender MCP (xvfb-run, port 9876) is running
if ! $BLENDER_UP && [[ -x "$SCRIPT_DIR/start-blender-mcp.sh" ]]; then
  "$SCRIPT_DIR/start-blender-mcp.sh" || echo "[WARN] Blender MCP launch returned non-zero." >&2
fi

# 5. Ensure Unity MCP Editor is running (unless skipped for batchmode builds)
if ! $SKIP_UNITY && ! $UNITY_UP && $LICENSE_OK && [[ -x "$SCRIPT_DIR/start-unity-mcp.sh" ]]; then
  "$SCRIPT_DIR/start-unity-mcp.sh" || echo "[WARN] Unity MCP launch returned non-zero." >&2
fi

echo "=== Studio Auto-Pipeline Ready ==="
