# Inventory Screen and Expedition Selection

## Goal

Let the player see every character they own, and choose who goes on an expedition (up to 9).

**Flow:** Main menu → Go → inventory in **select** mode → Confirm → GameplayScene map browse → Go → run. The **Inventory** button on the main menu opens the same screen in **view** mode (read-only). The screen is not available during a run.

**Starting point:** a new branch from `main` after the main menu work is merged.

## Decisions (agreed)

- **Owned = in the party save.** Single player: a character is owned when it is in `Characters.json`. No other ownership check or data.
- **Tokens** are the existing `CharacterCard` prefab and component, used as a placeholder. The UI/UX pass comes later.
- **One token per copy.** Duplicates are shown separately (merging copies to upgrade may come later). Tokens are shown in party order (lineup, then bench).
- **Select mode:** tap a token to highlight it, tap again to remove the highlight. Up to 9 can be selected and at least 1 is needed to Confirm. A counter shows "n / 9".
- **The selection is a queue.** Each new selection goes to the back. Tapping an unselected token while 9 are selected removes the oldest selection and adds the new one. Removing a token and selecting it again puts it at the back. The queue order only decides what drops out first.
- **Default selection:** the saved selection (in its saved queue order) if there is one, otherwise the first 9 in party order, the first one counting as the oldest.
- **Lineup and bench of the expedition:** the selected characters keep their party order. The first ones (as many as the player has lineup slots) form the lineup and the rest go on the bench.
- **Default crew:** a serialized list of character files on `MainMenuController`. When the list is empty, **4** characters are picked at random from all character files (the 4 is also serialized). The whole crew goes into the party lineup list; map Go splits it by slot count. A new player (no party file) gets it at once.
- **Lockout:** when a run end leaves the player owning nothing at all, the default crew comes back after **5 minutes** of real time (serialized on `MainMenuController`). Go is disabled and its label shows the countdown; Inventory and Settings stay enabled (Inventory shows an empty grid). At 0, with the menu open, the crew is given, Go's original label is restored and Go turns on. A Defeat with characters left in camp has no lockout.
- **The device clock is trusted.** Changing the clock to skip the lockout is out of scope.
- **Run in progress:** menu Go skips selection and loads GameplayScene, which resumes the run as today.
- **`skipMap`** keeps its own debug list (`startingCharacters`) on `ExpeditionController`.

## Step 1: folder restructure (its own commit, moves only)

Group Presentation by scene. Folders only: same assembly, same namespace, no new asmdef. `Shared/` holds only what both scenes use.

| Folder | Holds |
|---|---|
| `Presentation/Enums/` | unchanged (the enum rule keeps it at the layer root) |
| `Presentation/BattleScene/` | the run manager (`ExpeditionController`, `ExpeditionPopupsController`) |
| `Presentation/BattleScene/Map/` | today's `Map/` |
| `Presentation/BattleScene/Battle/` | today's `Battle/`, plus `BattleHud` and `TeamColors` (both battle only) |
| `Presentation/MainMenuScene/` | `MainMenuController`, `SettingsPanel`, later `InventoryScreen`. Flat until it grows (animations) |
| `Presentation/Shared/` | `Audio/` (sound manager, music, SFX), `BackNavigation`, and in `UI/`: `ConfirmPopup`, `UIButton`, `UIPressAnimation`, later `CharacterCard` |

- `OrthographicWidthFitter` and `BackButton`: check which scenes use them. Used by GameplayScene only → `BattleScene/`, otherwise they stay in `Shared/`.
- Move inside Unity (AssetDatabase) so GUIDs and scene/prefab references survive. No scene or prefab content should change. Prefabs stay in `Prefabs/`.
- The folder-use rule stays: `BattleScene/` and `MainMenuScene/` are siblings and never use each other, only `Shared/`.
- `SettingsPanel` moves back to `Shared/` when the in-game Settings button is added.
- `MapEditorWindow` reads the progress file name from `RunSaves` instead of the `ExpeditionController` alias, and the alias goes.
- Update the folder rules and file tables in `AGENTS.md` and `ARCHITECTURE.md`.

## Step 2: CharacterCard refactor

- The card no longer knows the arranger or the scroll list. It raises events: drag started, dragged, drag ended (each with the card and pointer data) and clicked.
- Whether a card takes input is set explicitly by its owner (a preview card takes none), not inferred from a missing `OwnedCharacter` entry. The inventory binds cards with display data only (name, HP, ATK) and keeps each card's party position itself.
- It gets a **selected** look (placeholder highlight in the prefab) set by its owner. Its hold spring stays in the card.
- It moves to `Shared/UI/`. The prefab stays in `Prefabs/`.
- **`InventorySidebar`** subscribes to the cards in its list and does what the card did: vertical drags scroll the list, sideways drags go to the arranger. It does not subscribe to the floating proxy card. Battle setup behaviour must not change.
- Gotcha: a component with drag handlers swallows drags, so the parent `ScrollRect` never sees them. Every listener forwards drags to its own scroll list.

## Step 3: Data (pure, tested)

**`SavedCharacters`** (the party, `Characters.json`) gains:
- **selected**: positions in the party (lineup then bench), because ids alone can't tell copies apart. Stored in queue order (oldest first). Out-of-range or duplicate positions, or more than 9, make the saved selection invalid and the default is used.
- **emptiedAt**: the UTC time a run end left the party empty, absent otherwise. The lockout length lives on the menu, so it is edited in one place.
- Missing fields in an existing file mean no selection and no lockout. Never treat them as a broken file.

New pure operations (the current time is always passed in):
- the default or saved selection, and the selection queue (toggle a position, dropping the oldest at 9)
- whether the lockout is over, and how long remains. An empty party without emptiedAt (old save) means no lockout
- giving the default crew: replaces the party, clears emptiedAt and the selection, and keeps `LastFinishedRunId`. Resetting the id would make a later run look already finished to `TryResume`

**`RunSaves`** (owns the three saves):
- **Run in progress check without the map list**, for the menu: the same rule as the first part of `TryResume` (both files load, run id newer than the party's last finished run).
- **Store the selection** and **give the default crew**, saving the party.
- **`BeginRun`** forms the expedition from the selection: selected characters in party order, the first ones (lineup capacity, passed in) form the lineup, departed = the selected ids. It no longer draws.
- **`FinishRun`** takes the current UTC time, clears the selection and records emptiedAt when the merged party is empty.
- **`NeedsCrew`** now means the party has nobody and no lockout is running (used by the menu and the Editor fallback).

Tests go in `RunSavesTests.cs` and the party tests: queue (10th drops the oldest, reselect moves to the back), default and saved selection, invalid saved positions, duplicates (two copies, one selected), expedition forming order, lockout (new player, empty after a run, elapsed, old save), giving the crew keeps the run id, selection cleared at run end.

## Step 4: Main menu scene

- **Character loading** (today `BattleController.LoadCharacters`) moves to `Shared/`, because the inventory needs names, HP and ATK. Battle and the run manager call it from there.
- **`MainMenuController`** uses `RunSaves` (Data) for everything saved. It gains the default crew list and random count, the lockout length, the Inventory button and a reference to the Go label.
  - On start it loads the party. If `NeedsCrew` (none, or the lockout is over), it gives the default crew.
  - During the lockout: a UniTask countdown (cancelled on destroy) on the Go label, as described in Decisions.
  - Go: resume when a run is in progress, otherwise open the inventory in select mode.
  - On Confirm: store the selection through `RunSaves`, disable its buttons, block `BackNavigation` and load GameplayScene, like Go does today.
- **`InventoryScreen`** (new, with its own prefab and canvas like the other panels): a scrolling grid of cards, view and select modes, counter, Confirm (select mode only) and Back. It pushes its Back handler on open and pops it on close (Back closes it, same as the on-screen button). It only displays and reports Confirm with the selection.
- **Default crew list warning:** `MainMenuController` gets an editor hint and a "not a character file" warning like `ExpeditionControllerEditor` gives the starting list.
- New buttons use `UIButton`.
- `AGENTS.md` determinism rule: add the random default crew pick in the menu.

## Step 5: GameplayScene

- **Go on the map** calls `BeginRun` with the lineup capacity. No draw.
- **Run end** passes the current time to `FinishRun`.
- **Editor fallback** (direct Editor play only, e.g. Map Editor Play): if `NeedsCrew` at Go, the drawn `startingCharacters` crew becomes the party as drawn, then `BeginRun` uses the default selection. The `startingCharacters` tooltip is rewritten to say it is the `skipMap` and direct-play crew.

## Files

| File | Change |
|---|---|
| `Presentation/*` | Step 1 moves |
| `Shared/UI/CharacterCard.cs`, `Prefabs/CharacterCard.prefab` | events, explicit input flag, selected look, moved |
| `BattleScene/Battle/Input/Lineup/Sidebar/InventorySidebar.cs` | listens to card events and routes drags |
| `Data/Entities/SavedCharacters.cs` | selected, emptiedAt, selection queue, lockout, default crew |
| `Data/Accessors/RunSaves.cs` | run-in-progress check, store selection, give crew, `BeginRun` from selection, `FinishRun` with time, `NeedsCrew` |
| `Shared/` | character loading (moved from `BattleController`) |
| `MainMenuScene/MainMenuController.cs` | default crew, lockout countdown, Inventory button, resume or select, Confirm |
| `MainMenuScene/InventoryScreen.cs`, `Prefabs/InventoryScreen.prefab` | **new** |
| `BattleScene/ExpeditionController.cs` | `BeginRun` with capacity, `FinishRun` with time, Editor fallback, tooltip |
| `Editor/` | default crew list warning, `MapEditorWindow` file name from `RunSaves` |
| `Scenes/MainMenu.unity` | Inventory button, inventory screen, Go label reference |
| `Tests/EditMode/` | see Step 3 |
| `AGENTS.md`, `ARCHITECTURE.md` | folder layout, inventory, lockout, new save fields, determinism rule |

## Edge cases

- Fewer than 9 owned: all of them are selected by default.
- Back from map browse to the menu keeps the saved selection.
- Double taps on Confirm and Go: buttons are disabled once a scene load starts.
- The menu sees a run in progress but `TryResume` then discards it (map removed or changed): GameplayScene opens in browse and map Go uses the saved or default selection. Accepted.

## Verification

1. Compile clean. EditMode tests pass, including the new ones.
2. After Steps 1 and 2: battle setup drags (reorder, bench, from a sidebar card, append) and sidebar scrolling work exactly as before.
3. Delete all saves → menu → Inventory shows the default crew (random 4 with an empty list) → Go → select mode with all 4 highlighted → remove one → Confirm → map Go → the run has 3 characters, the 4th stays in camp and is back after Extraction.
4. Own more than 9: only the first 9 are preselected. A 10th tap drops the oldest. A token removed and selected again becomes the newest. The queue order is the same after Confirm, map browse Back and reopening. 0 selected disables Confirm.
5. Lose everything → Main Menu → Go shows the countdown and is disabled, Inventory and Settings still open → at 0 (shorten the field to test) the crew appears and Go turns on with its label back. Also after restarting Play Mode mid-countdown.
6. A run in progress: menu Go goes straight back to the map.
7. Map Editor Play with no party still starts a run.
8. Check the inventory screen at tablet, old phone and modern phone in landscape.
