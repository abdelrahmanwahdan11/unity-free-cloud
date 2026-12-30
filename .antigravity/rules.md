# Master Auto-Pipeline Studio Rules — unity-free-cloud

This repository is a reusable **permanent cloud game studio template** for Unity 6.7 LTS + Blender LTS + WebGL (GitHub Pages) + free WebRTC P2P multiplayer. Follow every section automatically for any new game or feature request without requiring manual setup instructions.

## 1. Pre-Task Auto-Check & Dual MCP Startup
- **Always run before starting builds or asset tasks:**
  ```bash
  ./scripts/auto-pipeline.sh
  ```
  (Use `./scripts/auto-pipeline.sh --check-only` for a quick health check without spawning Unity Editor.)
- **Unity License Check & Recovery:**
  1. Verify active entitlement via `unity license status --no-banner --non-interactive`.
  2. If expired/unassigned: check `unity auth status --no-banner --non-interactive`.
  3. If signed in, re-activate silently: `unity license activate --personal --accept-eula --no-banner --non-interactive`.
  4. If signed out, run `env BROWSER=echo unity auth login --insecure-storage --no-banner` and ask the user to approve the OAuth URL from their browser.
  5. Confirm via `Unity.Licensing.Client --showEntitlements`.
- **Dual MCP Servers (`.antigravity/mcp_config.json`):**
  - `unity`: headless Unity Editor via `./scripts/start-unity-mcp.sh` (`com.ivanmurzak.unity.mcp` / `unity-mcp-cli`).
  - `blender`: Blender LTS via `./scripts/start-blender-mcp.sh` (`mcp-for-blender` + `blender_mcp` addon on `127.0.0.1:9876` with `use_online_access = True`, launched via `xvfb-run`).
  - Keep both entries intact in `.antigravity/mcp_config.json`; start both together via `./scripts/auto-pipeline.sh` or `./scripts/start-unity-mcp.sh --with-blender`.

## 2. Git Workflow & Progressive Auto-Push
- Work **directly on the `main` branch** (never leave work stranded on temporary branches unless explicitly requested).
- **Automatically commit and push after every major phase** without asking for permission:
  ```bash
  git add -A
  git commit -m "<clear phase summary>"
  git push origin main
  ```
- Never commit secrets, Unity credentials, keyring files, `.alf` requests, or `.ulf` license files.
- Keep `docs/` (including `docs/.nojekyll`) tracked and committed for GitHub Pages deployment.

## 3. Unity Editor CLI Discipline
- **Always pass `-projectPath ./UnityProject`** (or absolute path) whenever invoking `unity-editor` in headless/batchmode so the repo root stays clean.
- Always pass `-batchmode -nographics -quit` for automated scene builds, compile checks, and exports, writing logs to `/tmp/unity-*.log` (never into the repo root).
- Local toolchains live under `~/.local/opt/unity` and `~/.local/opt/blender`, symlinked into `~/.local/bin` (`unity`, `unityhub`, `unity-editor`, `blender`).

## 4. Mandatory Production Standards (Every New Game / Upgrade)
1. **Blender-First 3D Assets (FBX + PBR):**
   - Sculpt hero vehicles, characters, props, and modular environment kits in Blender (via Blender MCP on port `9876`) instead of shipping raw primitive cubes.
   - Export FBX with exact Unity settings: `Apply Transform = True`, `Forward = -Z`, `Up = Y`, `Scale = 1.0`, `Path Mode = Copy + Embed Textures`, into `./UnityProject/Assets/Art/BlenderModels/`.
   - Keep poly counts mobile-friendly (LOD / clean topology) and extract PBR textures (`Albedo`, `Normal`, `Metallic`, `Roughness`/`Smoothness`, `Emission`).
2. **Realistic Physics & Pro Controls:**
   - Use PhysX (`Rigidbody`, `WheelCollider`, `HingeJoint`, `Anti-Roll`, `ABS`/`TCS`, air attitude control, low CoM, `ContinuousDynamic` where fast).
   - Provide responsive **multi-touch controls for mobile** (iOS & Android, Portrait & Landscape, High DPI / Retina) plus desktop keyboard controls (`WASD`/Arrows, `Shift`/`Space`).
3. **60 FPS Mobile & Memory Optimization:**
   - Enforce `Application.targetFrameRate = 60` and balanced shadow cascades/distance for mobile GPUs.
   - Compress textures smartly (`ASTC` for mobile, `DXT`/Crunch for WebGL) and enforce `Object Pooling` for particles, sparks, rain, and skid marks to eliminate GC spikes.
   - Enable `Static Batching` on non-moving track platforms and environment props.
4. **GitHub Pages WebGL Export (`docs/`):**
   - Export directly to `./docs/` with empty `./docs/.nojekyll`.
   - `PlayerSettings.WebGL.threadsSupport = false` (no COOP/COEP headers on GitHub Pages).
   - `WebGLCompressionFormat.Gzip` + `decompressionFallback = true` + `dataCaching = false`.
   - Inject Cache Busting (`?v=<version>-<epoch>`) into `docs/index.html` with a smart Arabic loading screen, progress bar, gameplay tips, and `< 95 MB` max per artifact under `docs/Build/`.
5. **Free Real-Time Multiplayer Option:**
   - Reuse `Assets/Plugins/WebGL/MultiplayerWebRTC.jslib` + `NetworkSessionManager.cs` (`PeerJS` DataChannels + public STUN + `?room=XXXX` auto-join) for zero-cost P2P multiplayer on GitHub Pages whenever requested.
6. **Token & Repo Hygiene (`.antigravityignore`):**
   - Always ignore heavy/binary artifacts (`*.wasm*`, `*.data*`, `*.unityweb`, `*.apk`, `*.aab`, `*.glb`, `*.fbx`, `*.blend`, `*.blend1`, `*.png`, `UnityProject/Library/`, `Temp/`, `Logs/`, `Obj/`).
