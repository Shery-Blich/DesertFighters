# Inventory Screen and Expedition Selection

## Goal

Let the player see every character they own, and choose who goes on an expedition (up to 9).

**Flow:** Main menu → Go → inventory in **select** mode → Confirm → GameplayScene map browse → Go → run. The **Inventory** button on the main menu opens the same screen in **view** mode (read-only). The screen is not available during a run.

**Starting point:** a new branch from `main` after the main menu work is merged.

## Decisions (agreed)

- **Tokens** are the existing `CharacterCard` prefab and component, used as a placeholder. The UI/UX pass comes later.
- **One token per copy.** Duplicates are shown separately, because merging copies to upgrade them may come later.
- **Select mode:** tap a token to highlight it, tap again to remove the highlight. Up to 9 can be selected and at least 1 is needed to Confirm. A counter shows "n / 9".
- **The selection is a queue.** Each new selection goes to the back. Tapping an unselected token while 9 are selected removes the oldest selection and adds the new one. Removing a token and selecting it again puts it at the back. The queue order only decides what drops out first. The expedition's order still comes from the party order (below).
- **The queue order is saved with the selection** and is the order used when the screen reopens. The default selection (first 9 in party order) counts the first character as the oldest.
- **Default selection:** the saved selection if there is one, otherwise the first 9 in party order. The run-end merge already puts the characters who came back first, so the default favours last expedition's survivors.
- **Lineup and bench of the expedition:** the selected characters keep their party order. The first ones (as many as the player has lineup slots) form the lineup and the rest go on the bench. The player arranges them in the first battle setup.
- **Default crew:** a serialized list of character files on the main menu. Its order is the lineup order. When the list is empty, **4** characters are picked at random from all character files (the 4 is also serialized). A new player (no party file) gets it at once.
- **Lockout:** when a run ends and the player owns nothing at all, the default crew comes back after **5 minutes** of real time (serialized). Go is disabled during the lockout and its label shows the countdown. When it reaches 0 with the menu open, the crew is given at once and Go turns on. Inventory shows an empty grid during the lockout. A Defeat with characters left in camp has no lockout.
- **The device clock is trusted.** Changing the clock to skip the lockout is out of scope.
- **Run in progress:** menu Go skips selection and goes straight to GameplayScene, which resumes the run as today.
- **The default crew list is not an asset.** `skipMap` keeps its own debug list on `ExpeditionController`.

## Step 1: folder restructure (its own commit, moves only)

Group Presentation by scene. `Shared/` holds only what both scenes use.

| Folder | Holds |
|---|---|
| `Presentation/Enums/` | unchanged (the enum rule keeps it at the layer root) |
| `Presentation/BattleScene/` | the run manager (`ExpeditionController`, `ExpeditionPopupsController`) |
| `Presentation/BattleScene/Map/` | today's `Map/` |
| `Presentation/BattleScene/Battle/` | today's `Battle/`, plus `BattleHud` (battle only, out of `Shared/UI/`) |
| `Presentation/MainMenuScene/` | `MainMenuController`, `SettingsPanel` (out of `Shared/UI/`), later `InventoryScreen`. Flat for now: subfolders come when it grows (animations) |
| `Presentation/Shared/` | what both scenes use: audio, back navigation, confirm popup, back button, press animation, team colours. Anything there that only one scene uses moves to that scene's folder |

- Move inside Unity (AssetDatabase) so GUIDs and scene/prefab references survive. No scene or prefab content should change.
- The folder-use rule stays: `BattleScene/` and `MainMenuScene/` are siblings and never use each other, only `Shared/`.
- `SettingsPanel` moves back to `Shared/` when the in-game Settings button is added.
- Update the folder rules and the file tables in `AGENTS.md` and `ARCHITECTURE.md`.

## Step 2: CharacterCard refactor

- The card no longer knows the arranger or the scroll list. It raises events: drag started, dragged, drag ended (each with the card and pointer data) and clicked. A preview card (no entry) raises nothing, as today.
- It gets a **selected** look (placeholder highlight in the prefab) set by whoever owns it.
- Its hold spring stays in the card.
- It moves to `Shared/UI/` with its prefab, since both scenes use it.
- **`InventorySidebar`** now subscribes to the cards it creates and does what the card did: vertical drags scroll the list, sideways drags go to the arranger. Battle setup behaviour must not change.
- Gotcha: a component with drag handlers swallows drags, so the parent `ScrollRect` never sees them. Every listener must forward drags to its own scroll list.

## Step 3: Data (pure, tested)

`SavedCharacters` (the party, `Characters.json`) gains:
- **selected**: positions in the party (lineup then bench), because ids alone can't tell copies apart. Stored in queue order (oldest first). Duplicate positions are discarded too. It is cleared whenever the party changes at run end. Positions out of range, or a list longer than 9, are discarded and the default is used.
- **emptiedAt**: the UTC time a run end left the party empty, absent otherwise. The menu adds the lockout length, so the length is edited in one place.

New pure operations on the party (the current time is passed in, never read inside):
- the default or saved selection
- the selection queue (toggle a position, removing the oldest at 9), so `InventoryScreen` only displays it
- forming the expedition from a selection (party order kept, front ones form the lineup, the departed list is the selected ids)
- whether the lockout is over, and how long remains
- giving the default crew (replaces the empty party and clears emptiedAt)

Old saves: an empty party without emptiedAt (left by a defeat before this feature) means no lockout. The crew is given at once.

## Step 4: Main menu scene

- **Character loading** (today `BattleController.LoadCharacters`) moves to `Shared/`, because the inventory needs names, HP and ATK. Battle and the run manager call it from there.
- **The save file names and paths** (today constants on `ExpeditionController`) move to `Shared/`, so the menu can read the party and check whether a run is in progress (expedition and progress files load and the run id is newer than the party's last finished run).
- **`MainMenuController`**: the default crew list and random count, the lockout length, and the Inventory button. On start it loads the party. If there is no party, or the lockout is over, it gives the default crew and saves. During the lockout it runs a UniTask countdown (cancelled on destroy) that updates the Go label and gives the crew at 0. Go means resume when a run is in progress, otherwise it opens the inventory in select mode.
- **`InventoryScreen`** (new): its own canvas like the other panels, a scrolling grid of cards (one per owned copy), view and select modes, counter, Confirm and Back buttons. It pushes and pops its Back handler (Back closes it, same as the on-screen button). Confirm saves the selection into the party file and loads GameplayScene. It only displays and reports. The menu decides what Confirm does.
- New buttons use `UIButton`.

## Step 5: GameplayScene

- **Go on the map** forms the expedition from the party's selection instead of the whole party. It no longer draws a crew.
- **Run end** records emptiedAt when the merged party is empty, and clears the selection.
- **Fallback for direct Editor play** (Map Editor Play opens GameplayScene without the menu): an empty or missing party at Go gets the `skipMap` debug list, so testing still works without the menu.
- The starting crew draw that is still needed by `skipMap` stays in `ExpeditionController`.

## Files

| File | Change |
|---|---|
| `Presentation/*` | step 1 moves |
| `Shared/UI/CharacterCard.cs` + prefab | events, selected look, moved |
| `BattleScene/Battle/Input/Lineup/Sidebar/InventorySidebar.cs` | listens to card events and routes drags |
| `Data/Entities/SavedCharacters.cs` | selected, emptiedAt, selection, lockout and default crew operations |
| `Shared/` | character loading, save file paths (new or moved) |
| `MainMenuScene/MainMenuController.cs` | default crew, lockout countdown on Go, Inventory button, resume or select |
| `MainMenuScene/InventoryScreen.cs` + prefab | **new** |
| `BattleScene/ExpeditionController.cs` | Go uses the selection, run end records emptiedAt, editor fallback |
| `Scenes/MainMenu.unity` | Inventory button, inventory screen |
| `Tests/EditMode/` | selection default and saved, queue (10th removes the oldest, select again moves to the back), bad positions, duplicates, expedition forming order, lockout (new player, empty after a run, elapsed, old save), selection cleared on merge |
| `AGENTS.md`, `ARCHITECTURE.md` | folder layout, inventory, lockout, new save fields |

## Edge cases

- Fewer than 9 owned: all of them are selected by default.
- The selection must never be applied to a party that changed since it was saved (run end clears it, so stale positions can't happen).
- Leaving from map browse back to the menu keeps the saved selection.
- Double taps on Confirm and Go: disable buttons once a scene load starts, as the menu does today.
- The countdown keeps running correctly after the app is paused or closed, because it is computed from emptiedAt, not counted.
- Two copies of the same character: tapping one highlights only that one.

## Verification

1. Compile clean. EditMode tests pass, including the new ones.
2. After step 1 and step 2: battle setup drags (reorder, bench, from the sidebar card, append) and sidebar scrolling work exactly as before.
3. Delete all saves → menu → Inventory shows the default crew (random 4 with an empty list) → Go → select mode with all 4 highlighted → remove one → Confirm → map Go → the run has 3 characters, the 4th stays in camp and is back after Extraction.
4. Own more than 9: only the first 9 are preselected. A 10th tap removes the oldest selection and highlights the new one. A token removed and selected again becomes the newest. The queue order is the same after Confirm, map browse Back and reopening. 0 selected disables Confirm.
5. Lose everything → Main Menu → Go shows the countdown and is disabled → after 5 minutes (shorten the field to test) the crew appears and Go turns on, also after restarting Play Mode mid-countdown.
6. A run in progress: menu Go goes straight back to the map.
7. Map Editor Play with no party still starts a run.
8. Check the inventory screen at tablet, old phone and modern phone in landscape.
