# Main Menu, Map Selection and Sound

## Goal

Add a front door to the game and let the player pick a map before a run.

**Flow:** MainMenu scene → Go → GameplayScene opens in **browse** mode on the first map → ◀ / ▶ move between maps, Go commits → the expedition runs as today → Extraction or Boss win keeps the characters, Defeat loses them all → the run-end popup's button goes back to the MainMenu.

**Later (not in this plan, but the design must allow it):** a character selection step between the menu and the map (up to 9 of the owned characters); an in-game Settings button.

## Decisions (agreed)

- **Lose rule unchanged:** the run ends only when the expedition's lineup and bench are both empty (`Expedition.IsOver`). The expedition party is lost for good. When the party is left empty, the next Go draws a fresh random crew from `startingCharacters`.
- **Three saves** (see Saves): the party (everything owned), the expedition party (this run's crew as it changes) and the map progress.
- **Resume:** if a run is in progress, Go on the main menu skips browse and puts the player straight back on that map.
- **Settings:** only on the main menu for now, built so an in-game button can open the same panel later.
- **Map selection lives in GameplayScene** and reuses the existing map overlay.
- **Mobile Back works like every mobile game** (see Back navigation): it closes the top popup or panel, otherwise it goes back one screen. Leaving a run in progress asks for confirmation.
- **Leaving a run:** characters recruited this run are removed, characters lost this run stay lost, and the map progress is deleted.
- **iOS has no system Back,** so every Back action also has an on-screen button. Android Back and the button do the same thing.
- **Back on the main menu** with nothing open asks "Quit the game?". This applies on Android only.

## Decisions I made (please confirm)

- **Go commits the run.** Pressing Go in browse mode creates the expedition and writes the expedition and map saves right away (and the party save, when the crew was just drawn). Quitting before the first battle still resumes that map, and the player can no longer switch maps.
- **Map order = a serialized list of map files** on `ExpeditionController`, replacing the single `mapFile`. The first entry is the default. An arrow shows only when there is a map that way (no wrap-around). With one map, neither arrow shows.
- **Invalid maps** (failed parse or validation) are logged and left out of the browse list. If none are valid, show the error and stay in browse with Go disabled.
- **SoundManager is a singleton placed only in the MainMenu scene.** It survives every scene load (`DontDestroyOnLoad`) and is destroyed only when the game closes. Returning to the MainMenu does not create a second copy: a later copy destroys itself on wake. Other classes reach it through its static instance from `Start` onward, never in `Awake`. Playing GameplayScene directly in the Editor (Map Editor Play, `skipMap`) has no SoundManager, so there's no sound, and every caller must accept a missing instance silently.
- **Music by situation:** callers ask for a `MusicTrack` (Menu, Expedition, Boss), never a clip. Asking for the situation that is already playing changes nothing, so map ↔ battle never switches music.
- **Several clips per situation:** a sound designer can give each situation many clips. One is picked at random. Music randomness is presentation only, so `AGENTS.md`'s determinism rule gets a line saying so.

## Design

### Scenes and build order
- New `Assets/Scenes/MainMenu.unity`, build index 0. `GameplayScene` is index 1. `WIP.unity` stays out of the build.
- Scenes are switched by name with plain `SceneManager.LoadScene`, using constants on the class that loads them.

### Main menu (new, Presentation root)
- `MainMenuController`: a big Go button (loads GameplayScene) and a Settings button (opens the Settings panel). It asks the SoundManager for `MusicTrack.Menu`. It holds no run logic: GameplayScene decides between resume and browse.
- The menu UI is a Canvas with the same 1920x1080 scaler (match 0.5) as the map overlay, landscape. The EventSystem uses the Input System UI module.
- Go uses `UIPressAnimation` like the battle Start button. The same Go look is reused at the bottom of the map.

### Run manager changes (`ExpeditionController`)
- New phases: **Browse** (choosing a map) and **Run** (today's behaviour).
- On `Start`, after `battleController.Initialize()`:
  - `skipMap` → unchanged.
  - A run in progress (see Saves, "Resume") → Run phase on that map.
  - Otherwise → enter Browse on the first valid map.
- **Browse:** shows the selected map as a preview with every node locked, unclickable and no player marker, shows the selection bar, and responds to Previous, Next, Go and Back. Node clicks are ignored.
- **Go:** hide the selection bar, form the expedition party from the party (see Saves), run `MapRun.Start(map)`, save, and show the map as a normal run.
- **After each battle:** only the expedition and map saves are written. The party save is never touched during a run.
- **Run end:** `Restart` is replaced by **Main Menu**. The expedition is merged back into the party (see Saves), then MainMenu loads.
- The starting crew draw moves from scene start to Go and happens only when the party is empty. The draw itself doesn't change.
- **Music requests:** Expedition when browse or a run is shown, and on returning to the map. Boss when a Boss node's battle setup opens, not when the fight starts, so the switch hides behind the screen change. A Boss win ends the run, so the boss music never switches back mid-run. The run-end popup keeps the current track until Main Menu is pressed. `skipMap` asks for Expedition.

### Map display (`Presentation/Map/`)
- `MapController` **builds every map once** (each under its own parent); switching maps toggles them. Nothing is destroyed after the build.
- Add a **preview** show: all nodes Locked and not clickable, lines Locked, no Current/player visual. It may reuse `Show` with a preview flag, or a separate method. Either way the map view decides nothing.
- New `MapSelectionBar` (MonoBehaviour on `MapOverlay.prefab`, bottom area): ◀, Go and ▶ buttons (Back is the shared Back button), the map's `displayName`, `SetArrows(canPrevious, canNext)`, `Show`/`Hide`, and events PreviousClicked, NextClicked and GoClicked. The ◀ and ▶ buttons sit at the middle-left and middle-right screen edges. It displays only; the run manager owns the index.

### Back navigation (new)
- **The key:** Unity's Input System reports Android Back as the Escape key, which also makes Escape work on PC and in the Editor for testing. `BackNavigation` (in `Presentation/Shared/`, one per scene) listens to an Input System action bound to Escape and reacts to the event, with no `Update` polling.
- **A stack of handlers, no hidden order:** whatever opens a screen or popup pushes its handler onto `BackNavigation`, and pops it when it closes. A Back press goes only to the top handler. Each scene's root screen (the main menu, browse, the map during a run) is the bottom handler. Presses are ignored while a scene is loading.
- **One shared on-screen Back button:** a single red Back button (`BackButton`, in `Presentation/Shared/UI/`, on its own overlay canvas above the map overlay and the battle HUD but below the popups, Settings and ConfirmPopup) calls `BackNavigation.Press()`, exactly what an Escape press does. Each handler is pushed with a flag saying whether the button shows while it is on top, and `BackNavigation` raises a change event (no polling) that the button listens to. The flag is on for browse, the map during a run and battle setup, and off for everything else (popups, ConfirmPopup, Settings, battle running or ended, `skipMap` setup). The main menu scene has no Back button.

| Where | Back does | Shared Back button |
|---|---|---|
| Confirm popup open | Cancel (closes it, no action) | hidden (No button) |
| Settings panel open | Close it | hidden (Close) |
| Main menu, nothing open | "Quit the game?" confirm → Yes quits | no button (Android only) |
| Map browse | Back to the main menu | shown |
| Map during a run | "Leaving the map will make you lose your progress and the characters you earned. Are you sure?" → Yes leaves the run (see below) | shown |
| Battle setup (any node) | Back to the map without fighting. Nothing changes and the music goes back to Expedition after a Boss setup | shown (Setup only) |
| Battle running | Ignored | hidden |
| Battle ended (draw or loss, HUD result) | Same as Continue | hidden (HUD Continue) |
| Reward popup | Same as Continue | hidden (Continue) |
| Run-end popup | Same as Main Menu | hidden (Main Menu) |
| `skipMap` battle setup | Ignored (there is no map to return to) | hidden |

- **`ConfirmPopup`** (new, `Presentation/Shared/UI/`): a generic yes/no popup with its own canvas above everything (including the run popups and Settings) and a click-blocking dimmer. The opener passes the message and button labels, and the answer comes back as an awaitable result. It pushes and pops its own Back handler, where Back means No. The message texts are serialized on the class that opens it (`MainMenuController` for quit, `ExpeditionController` for leaving), so a designer can edit them.
- **`BattleController`** gets a `LeaveClicked`-style event raised by its Back handler in Setup (the shared Back button or the key). It stays standalone: the run manager decides to stop the setup and show the map. The battle keeps one handler pushed for the whole battle (ignoring Back while running) and turns the button flag on in Setup only.

### Saves (three files)

| # | File | Holds | Written | Deleted |
|---|---|---|---|---|
| 1 | `Characters.json` (the **party**, today's file and shape: lineup + bench ids, arranged) | Everything the player owns, as it was when the run started. This includes the characters on the expedition | Created at the first Go (drawn crew). Rewritten **only at run end** (the merge) | Never by the game; Defeat leaves it empty, which counts as no party |
| 2 | `Expedition.json` (**new**, the **expedition party**) | `departed`: the crew ids at Go. `lineup` + `bench`: the crew now, arranged | At Go and after every battle | At run end |
| 3 | `MapProgress.json` (the **map progress**, unchanged `MapRun`) | Map id, current node, cleared nodes | At Go and after every battle | At run end |

- **Go:** the expedition party is the whole party for now (no selection yet), in the party's arranged order. `departed` is set to those ids. Later, character selection only changes **who** departs (up to 9). The rest of the design stays the same, and characters who didn't depart wait in the party.
- **Run end, one merge rule:** new party = (party − `departed`) + what comes back. What comes back:

| End | What comes back |
|---|---|
| Extraction, Boss win | The whole expedition party now (recruits included, losses gone) |
| Defeat | Nothing |
| Leave (confirmed) | Only expedition characters that were in `departed`: recruits drop, losses stay lost |

- Removal and matching are **by id, counted per id**, so duplicates work. A recruit with the same id as a departed character counts as the departed one, and only the extra copy drops. What comes back keeps its current lineup-then-bench order and goes first, so the next expedition starts as it was arranged. Characters that stayed in camp follow it.
- **Order of writes at run end:** write the party first, then delete the expedition and map files. A crash between those steps must not merge twice, so the party save records the id of the last finished run. The expedition save carries its run id, and on load an expedition whose run already finished is discarded. (A run id is a simple counter, kept in the party file.)
- **Resume:** both files 2 and 3 load, are complete, and the map is in the list and `Matches` → Run phase. If only one of them loads, or they don't match, both are discarded and the party stays as it was before the run (corrupted saves fall back safely).
- **Pure Data:** `ExpeditionSave` (entity) + `ExpeditionSaveAccessor` (file), following the `SavedCharacters` / `SavedCharactersAccessor` pattern. The merge rule is a pure Data method covered by EditMode tests. `MapRun` doesn't change.
- **Old saves:** an existing `Characters.json` stays valid as the party. An old `MapProgress.json` without an `Expedition.json` is discarded (see Resume).

### Popups (`ExpeditionPopupsController`)
- `RestartClicked` and the Restart button become **MainMenuClicked** and a "Main Menu" button. The prefab's button label and serialized texts are updated in Unity.

### Sound (new, `Presentation/Shared/Audio/`)
- **Why Presentation:** Data and Simulation are engine-free, and audio needs `UnityEngine`. Presentation is the only runtime assembly that can hold it, and new assemblies are not allowed. Sound is output, like visuals: it reacts to what happened and decides nothing about the game, which is exactly the Presentation rule.
- **Why `Shared/Audio/`:** any folder may use `Shared/` (the map, the battle and the menu all play sounds, and battle SFX will later). The subfolder holds the sound classes; the click is played by `UIButton` in `Shared/UI/`.
- `SoundManager` (persistent, see bootstrap above): an AudioMixer with **Music** and **SFX** groups and exposed volume parameters, plus a small pool of SFX sources routed to SFX. API: play music (`MusicTrack`), play SFX (`SfxCue`), get/set music volume, get/set SFX volume.
- **SFX by cue, like music:** an `SfxCue` enum in `Presentation/Enums/SfxCueEnum.cs`, with **ButtonClick** only for now. A second serialized list on the `SoundManager` prefab has one entry per cue, each with an **array of clips**. Each play picks one clip at random (repeats are fine). A cue with no clips logs an error once and plays nothing. Adding a sound later is one enum value, one table entry and one call where it happens.
- **Button click:** `UIButton` (in `Presentation/Shared/UI/`), a `Button` subclass that plays `SfxCue.ButtonClick` when its click fires. Every button is a `UIButton`: main menu (Go, Settings), Settings panel (Close), map selection bar (◀, Go, ▶, Back), popups (Continue, Main Menu) and the battle HUD buttons.  Clicks while the SoundManager is missing are ignored silently.
- **Volumes** are stored 0–1 in PlayerPrefs and converted to decibels for the mixer, with 0 meaning silent (about −80 dB).
- **`MusicTrack` enum** in `Presentation/Enums/MusicTrackEnum.cs`: Menu, Expedition, Boss.
- **Music table:** one serialized list on the `SoundManager` prefab, one entry per `MusicTrack`, each holding an **array of clips**. A track with no entry or no clips logs an error and keeps the current music.
- **Crossfade:** two music sources routed to Music. A change fades the new one in while the old one fades out over a serialized duration (**1.75 s** for now). The fade is a **UniTask** method (no coroutine, no `Update`, no tween library) with a CancellationToken that is cancelled on a new request and on destroy. It uses unscaled time so it isn't affected by battle speed or freeze frames. A new request during a fade cancels it and fades from the current volumes, so rapid changes never stack or pop.
- **Picking a clip:** a random clip is picked when the situation starts and loops; songs change only when the situation changes. Asking for the track already playing changes nothing (no re-roll); each new entry into a situation rolls again.
- **Gotcha:** AudioMixer parameters set in `Awake` are ignored by Unity. Apply the saved volumes in `Start`.
- **Later (no work now):** layered music, where an extra intensity layer fades in during battles over a synced map track. It fits the same `MusicTrack` requests with no API change.
- New assets: `Assets/_Project/Audio/` with the mixer, a `Music/` folder and an empty `Sfx/` folder for later.
- **Placeholder music** (copy from `C:\Users\Shery\Downloads\` into `Audio/Music/`, then fill the music table):

| `MusicTrack` | Clips |
|---|---|
| Menu | `The_Iron_Meridian_Main_Menu.mp3`, `Clockwork_Basin_Main_Menu.mp3` |
| Expedition (map + battle) | `The_Clockwork_Oasis_MapOrMenuMusic.mp3`, `Copper_Sands_MapMusic.mp3` |
| Boss | `Teeth_of_the_Machine_BossBattle.mp3` |

- **Music import settings** (mobile memory): Load Type Streaming and Vorbis compression. Each track is about 4 MB as MP3, so loading them all fully would waste memory on phones.
- **Button click clip:** copy `C:\Users\Shery\Github\Unity\ColorUp\Assets\Sounds\SFX\Ui\default_click.mp3` (from the MixUp project) into `Audio/Sfx/` and make it the only clip of the ButtonClick cue. Import it as Decompress On Load, because it is short and plays often. Copy only the .mp3, not its .meta, so Unity gives it a new GUID.
- The button click is the only SFX in this plan. Battle and other sounds come later.

### Settings panel (new, `Presentation/Shared/UI/`)
- `SettingsPanel`: its own prefab with its own canvas, sorted above everything, with a click-blocking dimmer. It has a Music slider, an SFX slider and a Close button. Sliders read from and write to the `SoundManager` live.
- Any scene opens it through `Open()`, so an in-game gear button later only needs a button in the HUD.

### Editor
- **Map Editor Play** (`MapEditorWindow.Play`): today it sets `mapFile` in the scene and deletes the progress. Now it sets a debug **start map** on `ExpeditionController`, an optional map file that browse opens on instead of the first entry, and still deletes the progress so the game opens in browse. The dialog text is updated to match.
- `ExpeditionControllerEditor`: the "not a character file" warning pattern extends to the maps list (entries that are not map files).

## Files

| File | Change |
|---|---|
| `Presentation/ExpeditionController.cs` | maps list + debug start map, Browse/Run phases, Go commits, Main Menu on run end |
| `Presentation/MainMenuController.cs` | **new**, menu buttons and menu music |
| `Presentation/ExpeditionPopupsController.cs` | Restart → MainMenu |
| `Presentation/Map/MapController.cs` | builds every map once, switching toggles them, preview show |
| `Presentation/Map/MapSelectionBar.cs` | **new**, ◀ Go ▶ Back with events |
| `Presentation/Shared/Audio/SoundManager.cs` | **new**, persistent singleton (MainMenu only), volumes, delegates to `MusicPlayer.cs` (music table, two sources, UniTask crossfade, clip pick) and `SfxPlayer.cs` (cue table, source pool) |
| `Presentation/Enums/MusicTrackEnum.cs` | **new**, Menu / Expedition / Boss |
| `Presentation/Enums/SfxCueEnum.cs` | **new**, ButtonClick |
| `Presentation/Shared/UI/UIButton.cs` | **new**, Button subclass that plays ButtonClick on click; used by every button |
| `Presentation/Shared/UI/SettingsPanel.cs` | **new**; it reads and writes volumes through the SoundManager and shows its sliders disabled when the SoundManager is missing |
| `Presentation/Shared/BackNavigation.cs` | **new**, Back key (Escape) → top handler of the stack |
| `Presentation/Shared/UI/ConfirmPopup.cs` + prefab | **new**, generic yes/no popup |
| `Presentation/Battle/BattleController.cs`, `Shared/UI/BattleHud.cs` | setup Back handler and its event |
| `Presentation/Map/` (overlay) | ◀ ▶ arrows at the screen edges |
| `Data/Entities/ExpeditionSave.cs`, `Data/Accessors/ExpeditionSaveAccessor.cs` | **new**, expedition party save (departed, lineup, bench, run id) |
| `Data/Entities/SavedCharacters.cs` | the party; gains the last-finished run id; the run-end merge rule |
| `Tests/EditMode/` | tests for the merge (Extraction, Defeat, Leave, duplicates, camp characters kept) and the expedition save load (missing or incomplete) |
| `Editor/MapEditorWindow.cs` | Play sets the debug start map |
| `Editor/ExpeditionControllerEditor.cs` | maps list hint and warning |
| `Assets/Scenes/MainMenu.unity`, build settings | **new** scene, index 0 |
| `Prefabs/Map/MapOverlay.prefab` | add the selection bar |
| `Prefabs/` popups prefab, new `SettingsPanel.prefab`, `SoundManager.prefab` (placed in MainMenu only) | as above |
| `Assets/_Project/Audio/` | **new** mixer and the five placeholder tracks |
| `AGENTS.md`, `ARCHITECTURE.md` (§6.2 Map and run, save table, folder map) | document the menu, browse phase, sound and settings, and new save moments |

## Edge cases

- A run whose map is no longer in the list → delete files 2 and 3 and go to browse. The party is as it was before that run.
- A party that holds nobody → Go draws a fresh crew.
- Rebuilding the map must cancel the node pulse and pop-in tasks (they already cancel on destroy).
- Double clicks on Go and scene loads: disable the buttons once a load starts.
- Back pressed while the confirm popup is opening or a fade is running still reaches only the top handler. Two quick presses must never open two popups.
- Leaving right after Go (no battles fought) gives back the whole crew unchanged.
- `skipMap` ignores browse, the saves and the menu entirely, as today. It runs silently unless entered from the MainMenu.
- The save table in `ARCHITECTURE.md` §6.2 is rewritten for the three files and their moments (Go, after a battle, each run end, resume).

## Verification

1. Compile clean; EditMode tests pass, including the new merge and expedition save tests.
2. Play from MainMenu: Go → browse shows Desert Outpost with no arrows shown → Go → run → Extraction → popup → Main Menu → Go resumes nothing and browse opens, and the same characters are used.
3. Quit mid-run, play again: Go goes straight back onto the map in progress, with the expedition party as it was. `Characters.json` hasn't changed since Go.
4. Lose every character → Defeated → Main Menu → Go → browse → Go draws a new random crew.
5. Settings: the sliders change the music volume live and survive a restart of Play Mode.
6. Music: menu → map crossfades in about 1.75 s. Map ↔ normal battle never changes the track. Opening a Boss setup crossfades to boss music. Each entry into a situation picks a random clip of its track, and it loops without ever changing on its own.
   Every listed button plays a click (random from its clips), and the SFX slider changes its volume.
7. Back (Escape in the Editor) follows every row of the Back table, and the shared Back button does the same thing and shows only where the table says. Leave a run after one win and one loss: the recruit is gone, the lost lineup is still gone, and Go opens browse.
8. Map Editor Play opens GameplayScene in browse on the chosen map, silent (no SoundManager) and with no errors.
9. MainMenu → run → Main Menu → run again: there is still exactly one SoundManager, and the music never restarts on its own.
