# Permanent Project Rules — unity-free-cloud

## 1. Git Workflow & Progressive Pushing
- Work **directly on the `main` branch** (do not leave work stranded on temporary branches unless requested).
- Commit and push changes to GitHub after **every major phase**:
  ```bash
  git add -A
  git commit -m "<clear phase summary>"
  git push origin main
  ```
- Never commit secrets, Unity credentials, keyring files, `.alf` requests, or `.ulf` license files.
- Keep `docs/` (including `docs/.nojekyll`) tracked and committed for GitHub Pages deployment.

## 2. Unity Editor CLI Discipline
- **Always pass `-projectPath ./UnityProject`** (or the full path to `UnityProject`) whenever invoking `unity-editor` in headless/batchmode so Unity never pollutes the repository root with empty project directories.
- Use `-batchmode -nographics -quit` for automated scene generation, script compilation checks, and WebGL builds, writing logs to `/tmp/unity-*.log` rather than the repo root.
- Keep Unity Editor and Hub installed locally under `~/.local/opt/unity` with symlinks in `~/.local/bin` (`unity`, `unityhub`, `unity-editor`).

## 3. License Check & Cloud Session Recovery
- Before running builds or Editor automation, verify the license is active:
  ```bash
  unity license status --no-banner --non-interactive
  ```
- If no license is active (e.g., cloud container session expired):
  1. Check sign-in status via `unity auth status`.
  2. If signed out, run `env BROWSER=echo unity auth login --insecure-storage --no-banner` and ask the user to approve the OAuth URL from their browser.
  3. Re-activate Unity Personal online via `unity license activate --personal --accept-eula --no-banner --non-interactive`.
  4. Verify entitlements with `Unity.Licensing.Client --showEntitlements`.

## 4. WebGL & GitHub Pages Build Standards
- Build output must always be exported directly to `./docs/` with an empty `./docs/.nojekyll` file so GitHub Pages serves all assets properly.
- Ensure `PlayerSettings.WebGL.threadsSupport = false` (GitHub Pages does not send COOP/COEP headers).
- Use `WebGLCompressionFormat.Gzip` with `decompressionFallback = true` (or `Disabled` if needed for zero-error fallback), and verify every file under `docs/Build/` is strictly under **95 MB**.
- Support High DPI / Retina displays and touch controls for both Portrait and Landscape mobile screens.
- Ignore heavy binary/build assets in `.antigravityignore` (`*.wasm*`, `*.data*`, `*.unityweb`, `*.apk`, `*.glb`, `*.png`) to minimize token consumption.

## 5. Unity-MCP & Blender-MCP Dual Automation
- Both MCP servers are configured in `.antigravity/mcp_config.json`:
  - `unity`: headless Unity Editor via `./scripts/start-unity-mcp.sh` (`com.ivanmurzak.unity.mcp` / `unity-mcp-cli`).
  - `blender`: Blender LTS via `./scripts/start-blender-mcp.sh` (`mcp-for-blender` + `blender_mcp` addon on `localhost:9876` with `use_online_access = True`, launched under `xvfb-run`).
- Start both together via `./scripts/start-unity-mcp.sh --with-blender` or separately using the two scripts.
- Place exported Blender FBX assets (Apply Transform, Forward `-Z`, Up `Y`, Scale `1.0`, Path Mode `Copy` + Embed Textures) inside `./UnityProject/Assets/Art/BlenderModels/`.
- Keep `*.fbx`, `*.blend`, and `*.blend1` ignored in `.antigravityignore` to save token usage.
