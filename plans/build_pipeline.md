# Build Pipeline (WebGL for itch.io + Android)

## Goal
One manual GitHub Actions workflow that makes **development builds only**, tuned for build speed:
- **WebGL**: zip artifact, uploaded to itch.io by hand.
- **Android**: signed dev APK as a zip artifact, sideloaded by testers.

It copies ColorUp's `.github/workflows/build.yml` (`C:\Users\Shery\Github\Unity\ColorUp`), minus everything to do with release builds and obfuscation.

## Decisions (agreed)
| Topic | Decision |
|---|---|
| Trigger | Manual only (`workflow_dispatch`). Inputs: branch (built in) and target: `WebGL`, `Android`, `Both`. |
| Build type | Always `-Development`. No release option, no dev/release toggle. |
| itch.io | Artifact only. No butler. |
| Android output | APK (not AAB), ARM64 only, delivered as a GitHub artifact zip. |
| Android signing | One fixed dev keystore kept in repo secrets, so each build installs over the last one and saves survive. |
| Android backend | Stays IL2CPP. Mono on Android is ARMv7 only (32-bit), and 64-bit-only phones can't run it. Speed comes from IL2CPP dev settings plus the Library cache. |
| Android app id | `com.sheryblich.desertfighters` |

## Files to create or modify
| File | Purpose |
|---|---|
| `.github/workflows/build.yml` (new) | The workflow. Header comment lists the one-time secrets setup, as ColorUp's does. |
| `Assets/Settings/Build Profiles/WebGL Dev.asset` (new, made in Unity through MCP) | WebGL dev profile: Code Optimization set to shorter build time, compression **Gzip** with **Decompression Fallback** on (see Gotchas). Passed to GameCI through `buildProfile`. |
| `Assets/Settings/Build Profiles/Android Dev.asset` (new, made in Unity through MCP) | Android dev profile: IL2CPP, ARM64, IL2CPP code generation "Faster (smaller) builds", C++ compiler configuration Debug, APK output. |
| `ProjectSettings/ProjectSettings.asset` (through MCP, see the PlayerSettings save memory) | Set the Android `applicationIdentifier`. Check that the scene list (MainMenu index 0, GameplayScene index 1) is what the profiles use. |
| `Assets/WebGLTemplates/DesertFighters/` (new) | Project WebGL template: a copy of Unity 6.3's `Base/Default` template with one change, `config.autoSyncPersistentDataPath = true` turned on. Set PlayerSettings WebGL template to `PROJECT:DesertFighters` (currently `APPLICATION:Default`). See "Web saves" below. |
| New save-folder helper in `BattleLogic/Presentation/Shared/` | Returns the save folder: `persistentDataPath` everywhere, and a fixed `/idbfs/DesertFighters` on WebGL. Both `new RunSaves(...)` call sites use it: `BattleScene/ExpeditionController.cs` and `MainMenuScene/MainMenuController.cs`. So does the Editor's `MapEditorWindow` progress delete, for consistency. `RunSaves` and the Data layer don't change. |
| `AGENTS.md` | Add "Where things are" rows for the workflow, build profiles and WebGL template, and a "Which file to open" row for the save-folder helper. |

## Workflow shape (per matrix target)
1. Free disk space and add 16 GB swap. IL2CPP needs it on both targets.
2. Checkout.
3. Cache key built from Assets/Packages/ProjectSettings, **per target** (no dev/release split). Restore the newest matching Library cache.
4. Strip the `com.ivanmurzak` MCP packages from `manifest.json` and `packages-lock.json` (same jq step as ColorUp; this project has two entries).
5. Build with `game-ci/unity-builder` using the target's profile and `-Development`.
   - Android only: pass the keystore inputs (`androidKeystoreBase64`, `androidKeystorePass`, `androidKeyaliasName`, `androidKeyaliasPass`) and `androidExportType: androidPackage`.
   - Versioning: `versionName` stays `bundleVersion`. Use the run number as the Android `versionCode`, so each new APK always installs as an update.
6. Save the Library cache if it changed, then delete older caches for that target on that branch. Housekeeping must never fail the job.
7. Upload the artifact `DesertFighters-<target>-dev-<short sha>`, kept for 3 days. Fail if the build folder is empty.

## One-time setup (user)
- Repo secrets: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` (same values as ColorUp, but each repo needs its own copy).
- Dev keystore: create one keystore (Unity Keystore Manager or `keytool`) and keep the file somewhere safe outside the repo. Secrets: `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`.
- itch.io: an HTML project; the uploaded zip has `index.html` at its root, marked "played in the browser". Set a landscape viewport size and turn on the fullscreen button.

## Web saves (itch.io fix-ups)
How it works today, checked against the installed Unity 6000.3.21f1 WebGL support files:
- Unity mounts a virtual folder at `/idbfs` backed by the browser's IndexedDB. At startup it loads **the whole mount** from IndexedDB before the game runs (`prejs/IdbFs.js`).
- **Writes are not saved to IndexedDB by default.** The shipped Default template has `config.autoSyncPersistentDataPath = true` commented out. Unity's note says it stays opt-in "to avoid regressing existing user projects" and will become the default "in a future Unity version". Without it, a save lives only in memory and is lost on reload.
- With the option on, Unity saves the **whole `/idbfs` mount** to IndexedDB after every file close, delete, mkdir or rename. It batches these to the end of the frame. No custom JS plugin needed. The old manual `JS_FileSystem_Sync()` route is deprecated and is not used.
- `persistentDataPath` on WebGL is a hashed subfolder of `/idbfs` derived from the page URL. itch.io puts the upload number in the game's URL, so a new upload can land in a new folder and start testers over.

The two fixes, together:
1. **Project WebGL template with auto-sync on**, so every write in `/idbfs` persists.
2. **Fixed save folder `/idbfs/DesertFighters` on WebGL**, so the folder doesn't move between itch uploads. It sits inside the auto-synced mount, so fix 1 covers it. itch.io serves every game from one shared address, so the unique folder name keeps our files apart from other games'.

## Gotchas
- **Never commit the keystore** or put its passwords in project settings. The workflow only gets them from secrets. Locally, `androidUseCustomKeystore` stays off.
- **WebGL compression is Gzip + Decompression Fallback, not Brotli.** With the fallback on, the build loads whatever compression headers the host sends, so itch.io can't break it. Gzip also compresses much faster than Brotli at build time. The cost is a slightly larger download and a little decompression in JS on load, which is fine for dev builds. Don't switch to Brotli or turn the fallback off. Gzip was chosen over no compression to keep artifacts small, because GitHub artifact storage is limited. The short 3-day retention also keeps old artifacts from piling up.
- **Don't raise managed code stripping to shrink the build.** Newtonsoft reads the JSON definitions through reflection, so heavier stripping can break loading at runtime. Keep the project's current stripping level.
- **Web saves stay in one browser:** each browser and device keeps its own, and private windows or clearing site data wipe them. Expected; nothing to fix.
- **The WebGL template is a copy of Unity's Default.** When upgrading Unity, compare it against the new Default template. When auto-sync becomes the default, the override can go.
- **Only change the auto-sync line in the template.** Keep the rest (mobile viewport, loader) as Unity ships it.
- **Back/quit** is already limited to Android and the Editor (`MainMenuController.OnBack`), so the web build needs no change.
- **Changing the app id** (template value → real one) is a fresh install for anyone who has an old local APK.
- **Cache per target:** WebGL and Android Library folders differ, so their caches must never share keys.
- **Memory:** WebGL memory is set to 32 MB initial size, which grows on demand. Only revisit it if the itch build runs out of memory.

## Verify
1. Run the workflow with `Both` on this branch. Both jobs go green and each uploads a non-empty artifact.
2. **WebGL:** upload the zip to an itch.io draft page. It loads, the main menu shows, and a battle plays to a result. Saves survive a page reload, and they still load after uploading a second build as a new upload. Dev tools → Application → IndexedDB shows the files under `/idbfs/DesertFighters`.
3. **Android:** install the APK on a 64-bit device. Then run the workflow again, and the second APK installs over the first and keeps the save.
4. Run it a second time with no changes: the Library cache hits and the build is clearly faster.
