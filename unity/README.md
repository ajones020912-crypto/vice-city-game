# Vice City 3D — Unity version (work in progress)

This folder is a **Unity 6** project for the Unity version of the game. It sits next to the current browser game
(`index.html` at the repo root), which keeps running on Render exactly as before.

It loads the browser game's real world (exported by `tools/unity-export/` into `Assets/StreamingAssets/World/`)
and already has driving, traffic, pedestrians, drivable expressways, realistic characters with motion-capture
animation, realistic cars and palms, a day/night cycle, weapons, police and wanted levels, car damage, interiors,
shops, missions, saving, the browser game's HUD, a minimap and a full-screen map (**M**). It is still a work in
progress and does not yet have everything the browser game has.

## How it fits together

```
unity/  (C# scripts, scenes, assets)
   │  push to main
   ▼
GitHub Actions: .github/workflows/unity-webgl-build.yml
   │  builds the WebGL version with Unity (GameCI), 10–30 min
   ▼
branch `unity-webgl`  (the finished web build)
   │
   ▼
Render static site  (serves it at its own URL)
```

The multiplayer server (`server.js`) is unchanged and can serve both versions later.

## One-time setup (only you can do these)

### 1. Unity account and license (free Personal license)
1. Install **Unity Hub** and sign in (create a free Unity ID if needed). Activate a **Personal** license in Hub
   (Preferences → Licenses → Add → Get a free personal license).
2. Find the license file Unity Hub created:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`
3. In GitHub: **repo → Settings → Secrets and variables → Actions → New repository secret**, add:
   - `UNITY_LICENSE` — the **entire contents** of `Unity_lic.ulf`
   - `UNITY_EMAIL` — your Unity account email
   - `UNITY_PASSWORD` — your Unity account password

Until these three exist, the workflow skips the build (you will see a note in the Actions tab instead of a failure).

### 2. First build
GitHub → **Actions → Unity WebGL build → Run workflow**. The first build takes the longest (it downloads the Unity
build image and imports the project). When it finishes, a branch called `unity-webgl` contains the web build.

### 3. Render site for the Unity build
In Render: **New → Static Site**, pick this repository, set
- **Branch:** `unity-webgl`
- **Build command:** *(leave empty)*
- **Publish directory:** `.`

Render then redeploys automatically every time a new Unity build is published.
The build uses gzip with a decompression fallback, so no special Render headers are needed.

### 4. Opening the project in the Unity Editor (optional, for working on it yourself)
Unity Hub → **Add project from disk** → choose this `unity` folder. Use Unity **6000.0.23f1** (or the closest Unity 6
LTS you have; Hub will offer to upgrade the project). The editor menu **Vice City → Build WebGL** makes the same build
locally.

## Notes
- Big binary files (models, textures, audio) are stored with **Git LFS** (see `.gitattributes`); install it with
  `git lfs install` before committing large assets.
- Unity regenerates `Library/`, `Temp/`, `Logs/` and similar folders; they are ignored by git.
- If you change the Unity version, update `ProjectSettings/ProjectVersion.txt` so the automatic build uses the same one.
