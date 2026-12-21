# Character sound effects (death, entry, battle result)

## Goal

Every character has its own **entry** and **death** sound. The battle has **victory**, **defeat** and **draw** sounds. All audio moves into its own assembly. Presentation only asks for sounds; Audio never knows about battles, teams or units.

## Decisions (agreed with the user)

- A **new `DesertFighters.Audio` assembly**, which only uses UnityEngine. Presentation and Editor reference it. It does not reference Data, Simulation or Presentation. AGENTS.md changes from five assemblies to six.
- **`CharacterSoundCatalog`** is a ScriptableObject built the same way as `CharacterArtCatalog`. Each entry has a character file (TextAsset; the id is the file name) and two sections, **Entry** and **Death**, each with a clip and a volume (0–2, default 1).
- **The Character Editor** gets a Sound area with Entry and Death sections. Each section has a clip field, a volume slider and a ▶ preview that plays the clip at that volume.
- **Entry sound** plays when a unit is dropped into a lineup slot during setup.
- **Death sound** plays when the board shows one unit dying: each fallen character plays its own death sound. It has nothing to do with losing the battle, which has its own defeat sound below.
- **Victory, defeat and draw** each get their own `SfxCue`. The user supplies the clips. Draw may later reuse the defeat clip, which is a wiring choice only.
- **The overlap test:** a setting on the voice player, `Simultaneous` or `Staggered`.
  - In Staggered mode, voices asked for in the same frame play in order: player characters first, then enemies, with an adjustable gap (seconds, real time).
  - The user listens to both modes. If deaths still clash, death sounds may later become entry-only. Don't build that now.
- **Import settings for the voice clips:** Force To Mono, Decompress On Load, Preload Audio Data on, Vorbis.
- **Music keeps Streaming.**

## Step 1: Prepare the audio files (one time, ffmpeg)

- **Source:** the `*Death*` files in the user's Downloads. Some are mislabelled:
  - `FennecFoxDeath.mp3.mp4` is actually an MP3.
  - `SnakeDeathSound1.mp4` is a video file with an AAC audio track.
  - Read only the audio stream of each.
- **Name mapping:** Carkal → Karakal. "Strikes" is the Owl (`OwlDeath.ogg`). The Owl's character file doesn't exist yet: keep the sound in the project anyway, and leave it out of the catalog. Sounds for characters still to come get added later through the Character Editor.
- **Conversion:** turn each file into a mono OGG Vorbis file, normalized to about **−16 LUFS integrated, true peak no higher than −1 dBTP**.
  - These clips are short (1–1.8 s), so after normalizing, check the result with a measurement: every output should be within about 1 LU of the target.
  - Report any file that misses the target.
- **Output:** `Assets/_Project/Audio/Sfx/Characters/<CharacterId>Death.ogg`. Victory, defeat and draw go in `Assets/_Project/Audio/Sfx/Battle/` when the user delivers them.
- **Hand the user a short table:** file, loudness before and after, and peak, so they can judge by ear.

## Step 2: The Audio assembly

- **Create the asmdef** at `Assets/_Project/Scripts/Audio/`, named `DesertFighters.Audio`, with namespace `DesertFighters.Audio`.
- **Move into it, inside Unity so the GUIDs survive:** `SoundManager`, `SfxPlayer`, `MusicPlayer` (from `Presentation/Shared/Audio/`) and `SfxCueEnum`, `MusicTrackEnum` (from `Presentation/Enums/`). Enums go in `Audio/Enums/`.
- **Changing the namespace** on MonoBehaviours already in scenes keeps the script GUID, so scene references survive. After the move, check that the SoundManager object in `MainMenu.unity` still has its components and values.
- **Add a `DesertFighters.Audio` reference** to the Presentation and Editor asmdefs. Fix the `using` lines in `UIButton`, `SettingsPanel`, `MainMenuController` and `ExpeditionController`.
- **Folder rule:** no folder with a single script. The planned files fit:
  - `Audio/` holds the manager, the players and the catalog.
  - `Audio/Enums/` holds the two enums.

## Step 3: Character voices

- **`CharacterSoundCatalog`** (Audio):
  - Holds the entries described above.
  - Looks up an entry by character id.
  - A missing entry or clip is silent, not an error, because not every character has sounds yet.
  - Create the asset at `Assets/_Project/Audio/CharacterSoundCatalog.asset` and fill in the death clips from Step 1.
- **The voice player** (Audio; a new component on the SoundManager object, or part of `SfxPlayer` if that stays small):
  - Takes requests in the form "play this character's Entry/Death sound, high priority (player) or low priority (enemy)".
  - Simultaneous mode plays each request at once.
  - Staggered mode collects the requests made in a frame and plays them in priority order, spaced by the gap, as a UniTask with a cancellation token (no Update). Cancel it on destroy.
  - Uses its own source pool so voices don't steal the click sound's sources.
  - Goes through the existing SFX mixer group, so the SFX volume slider applies.
- **`SoundManager`** gets a static try-play method for character voices, like `TryPlaySfx`. It does nothing when the manager is missing, for example when GameplayScene is opened directly in the Editor.
- **Inspector values:** catalog reference, mode, gap (default about 0.12 s), and the source pool.

## Step 4: Presentation calls

- **Death (one unit dying, not losing the battle):** the board shows each unit's death in `BattleBoard.ShowRepositioned`, through `feedback.PlayDeath`. Each team's reposition is its own command, so player and enemy deaths from one clash can arrive in the same frame.
  - Ask for the Death voice there. High priority is the player team.
  - The character id comes from the same place the art lookup gets it.
  - Presentation turns the team into the priority flag, so Audio never sees `TeamTypeEnum`.
- **Entry:** ask for the Entry voice, with player priority, when a setup drop puts a unit into a slot. That covers replacing from a card, appending, and swapping in from the bench.
  - A reorder inside the lineup does **not** play it.
  - Hook it where the drop is confirmed (`LineupChangeApplier` or `LineupDragInput`).
  - Don't play it when the lineup is first loaded.
- **Battle result:** when the battle ends (`BattleController.OnBattleEnded` / `BattleBoard.BattleEnded`), map `PlayerWins` / `EnemyWins` / `Draw` to the new cues `BattleWon` / `BattleLost` / `BattleDraw`.
  - A cue without clips currently logs an error in `SfxPlayer`. Leave the three result cues unwired until the user's clips arrive, and in the meantime make an unwired result cue silent.
  - Don't change the click cue's error behaviour.

## Step 5: Character Editor

- **`CharacterForm`** gets a Sound area under the art section, with Entry and Death: a clip, a volume, and a ▶ preview.
  - Preview plays in the Editor without Play Mode.
  - A new editing helper, the sound equivalent of `CharacterArtStore` (for example `CharacterSoundStore` in `Editor/`), edits catalog entries the same way.
- **Rename and delete** in `CharacterEditorWindow` update the sound catalog entry the same way they update the art entry.
- **Saving** marks the catalog dirty and saves it with the character.

## Step 6: Docs

- **AGENTS.md:**
  - The architecture rule now says six assemblies, with dependencies: Editor → Presentation → Audio; Presentation → Simulation → Data; Editor → Audio.
  - Add rows to the Where/Which tables for the Audio folder, the sound catalog, the voice player and the sound files.
  - Remove the old `Presentation/Shared/Audio` and enum references.
- **ARCHITECTURE.md:** if it has an assembly diagram, add Audio to it.

## Gotchas

- **Never touch the build watermark** or its rule while editing AGENTS.md.
- **Unity MCP is needed** for Steps 2–5: moving scripts, import settings, the catalog asset, tests. If it's disconnected, stop and ask the user. The user is currently using Unity for another project.
- **WebGL ignores load type and uses browser audio decoding.** Short OGG clips are fine there. Check a death sound in a WebGL build once.
- **Volume above 1 on a clip** can clip once added to the mixer. Volumes are for small adjustments, and the main levelling happens in Step 1.
- **The Staggered gap is real time.** Don't scale it with battle playback speed. At high speed, voices may lag a little behind the visuals, which is acceptable for the test.

## Verify

1. No compile errors.
2. EditMode tests pass.
3. Play GameplayScene from MainMenu:
   - dropping units into slots plays their entry sound (once audio exists for them)
   - deaths play voices in both modes
   - player voices come first in Staggered mode
   - the result cue plays when its clips are wired
   - the SFX slider affects voices
4. In the Character Editor, preview plays for both sections, and rename and delete keep the catalog in step.
