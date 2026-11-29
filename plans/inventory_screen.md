# Inventory Screen and Expedition Selection

## Goal

Let the player see every character they own, and choose who goes on an expedition (up to 9) by dragging them into expedition slots.

**Flow:** Main menu → Go → inventory in **select** mode → Go → GameplayScene map browse → Go → run. The **Inventory** button on the main menu opens the same screen in **view** mode (read-only). The screen is not available during a run.

**Layout mockup (agreed sizes):** `plans/inventory_screen_mockup.html` (open in a browser; device and mode tabs at the top, sizes in canvas units in the readout), also at https://claude.ai/artifact/SrUxv4EDgdiUr81qV4pCLJ. Compare the built screen against it on all three devices.

**Starting point:** a new branch from `main` after the main menu work is merged.

## Decisions (agreed)

- **Owned = in the party save.** Single player: a character is owned when it is in `Characters.json`. No other ownership check or data.
- **One card per copy.** Duplicates are shown separately (merging copies to upgrade may come later).
- **The cards** are the existing `CharacterCard` prefab and component, used as a placeholder. The UI/UX pass comes later.
- **Default crew:** a serialized list of character files on `MainMenuController`. When the list is empty, **4** characters are picked at random from all character files (the 4 is also serialized). The whole crew goes into the party lineup list. A new player (no party file) gets it at once.
- **Lockout:** when a run end leaves the player owning nothing at all, the default crew comes back after **5 minutes** of real time (serialized on `MainMenuController`). The menu Go is disabled and its label shows the countdown; Inventory and Settings stay enabled (Inventory shows an empty sidebar and empty slots). At 0, with the menu open, the crew is given, Go's original label is restored and Go turns on. A Defeat with characters left in camp has no lockout.
- **The device clock is trusted.** Changing the clock to skip the lockout is out of scope.
- **Run in progress:** menu Go skips selection and loads GameplayScene, which resumes the run as today.
- **`skipMap`** keeps its own debug list (`startingCharacters`) on `ExpeditionController`.

## The screen

Canvas units at the 1920x1080 reference (scaler match 0.5, landscape). Check tablet 4:3, old phone 16:9 and modern phone 20:9.

| Area | Content |
|---|---|
| **Left sidebar** (360 wide, like the battle sidebar) | Every owned character that is not in an expedition slot, as 320x100 cards in party order (lineup, then bench), vertical scroll |
| **Center** (the rest of the width) | Top: the counter "n / 9". Then **slots 1–3**: three big boxes showing the character fully rendered (its sprite), name, HP and ATK. Slot 1 is the front. Order runs right to left, like the battle board: big slots read 3 2 1 from left to right, the row of six reads 9 8 7 6 5 4 (slots 4 and 5 under slot 1, 6 and 7 under slot 2, 8 and 9 under slot 3). Dragging a character back over the sidebar shows a ghost card at the spot it will land, the same feedback as dragging into a slot; the battle sidebar does the same when a unit is dragged from the board to the bench. Vertical layout is Unity's own layout, no per-device numbers: the center column is a Vertical Layout Group (bottom padding 40, spacing 16); the counter is fixed (preferred 100); below it a group (flexible height, middle aligned, spacing 40) holds the big row (flexible height, capped at 700, so it absorbs the free height) and the row of six (fixed preferred 150). When the cap is hit the group is centered in the leftover. Go's bottom lines up with the bottom of the row of six. Then **slots 4–9**: one row of six card slots (150 tall), two under each big box with their edges lined up, each holding a card in a stacked layout (face above name and stats) |
| **Right column** (400 wide) | **Back** at the top, attached to the right edge of the screen (a small secondary button, its middle level with the counter bar), the **ability box** centered (about 340 wide), **Go** at the bottom (the primary button, its bottom level with the bench row) |

- **Sidebar width follows the screen shape:** 280 on a 4:3 tablet, 360 from 16:9 up, in between for shapes in between. Sidebar cards scale with it and keep the 320:100 shape (about 240x75 on a tablet). The freed width goes to the center, and the card slot contents scale with the slot width (capped so they never clip in the 150-tall slot).
- **Full render in the big slots:** relative, not fixed. It is the largest area with the sprite's own aspect ratio that fits the space above the name and stats in that slot (Preserve Aspect inside a stretching area), centred and standing on the baseline above the name. The render, name and stats form one group centred in the slot, with the same padding above and below (the top padding also clears the slot number badge). The render area hugs the art (its size comes from the art's aspect ratio and the room left), so when the slot is narrow and tall, as on a tablet, the extra height splits evenly above and below the group instead of collecting above the art. It scales with the slot on every device but is never stretched or squashed; leftover space is empty margin.
- **Stats on cards:** a heart chip (HP) and a sword chip (ATK) instead of "HP x / ATK y", the same on sidebar cards, card slots and big slots, so the narrow tablet card slots (about 130 wide) still fit. Long names end with an ellipsis.
- **Slot numbers:** a large dim number in an empty slot, a small round badge in the corner of a filled one.
- **Ability box:** looks like a hint card. It shows the tapped character's name, HP, ATK and every ability description (one paragraph each), or "No ability". Empty state: "Tap a character to see its abilities". It has a minimum height and scrolls when the text is longer than the box, so no description is ever cut off.
- **Select mode:**
  - Drag a card from the sidebar onto a slot to add it. Dropping on a taken slot sends that character back to the sidebar.
  - Drag between slots to move it; onto a taken slot the two swap.
  - Drag a character from a slot onto the sidebar to remove it.
  - The slot under the finger is highlighted while dragging, and a floating card follows the finger.
  - Tap (no drag) any character, in the sidebar or a slot, to show it in the ability box.
  - Go needs at least one character in slots 1–3, so the first battle always has a lineup.
- **View mode:** the expedition area (counter and slots 1–9) and Go are gone. The sidebar expands to fill everything left of the right column and shows **every** owned character as a centred grid of sidebar-size cards (the same size as the sidebar cards on that device), party order, row by row, vertical scroll. That gives 4 columns on a tablet and an old phone, 5 on a modern phone. No drags. Tapping a card shows it in the ability box, and Back stays at the top of the right column. It is the same screen with a mode switch, not a second screen.
- **Who goes where:** slots 1–3 are the expedition lineup (filled slots in order, slot 1 front), slots 4–9 its bench (filled slots in order). The player's order wins over the roster's own bench sort: the bench keeps slot order. When the player leaves the map overlay into the first battle, slots 1–3 already stand in their battle positions (slot 1 front) and the bench sidebar lists slots 4–9 in order. The player can still rearrange in the battle setup.
- **Default selection:** the saved slots if there are any. Otherwise the party's first characters fill the slots in party order: slots 1–3 first, then 4–9.

## Step 1: folder restructure (its own commit, moves only)

Group Presentation by scene. Folders only: same assembly, same namespace, no new asmdef. `Shared/` holds only what both scenes use.

| Folder | Holds |
|---|---|
| `Presentation/Enums/` | unchanged (the enum rule keeps it at the layer root) |
| `Presentation/BattleScene/` | the run manager (`ExpeditionController`, `ExpeditionPopupsController`) |
| `Presentation/BattleScene/Map/` | today's `Map/` |
| `Presentation/BattleScene/Battle/` | today's `Battle/`, plus `BattleHud` and `TeamColors` (both battle only) |
| `Presentation/MainMenuScene/` | `MainMenuController`, `SettingsPanel`, later `InventoryScreen` and its slot view. Flat until it grows (animations) |
| `Presentation/Shared/` | `Audio/` (sound manager, music, SFX), `BackNavigation`, and in `UI/`: `ConfirmPopup`, `UIButton`, `UIPressAnimation`, later `CharacterCard` |

- `OrthographicWidthFitter` and `BackButton`: check which scenes use them. Used by GameplayScene only → `BattleScene/`, otherwise they stay in `Shared/`.
- `CharacterArtCatalog` moves to `Shared/`: the big slots show the character sprites. The asset stays in `Art/`.
- Move inside Unity (AssetDatabase) so GUIDs and scene/prefab references survive. No scene or prefab content should change. Prefabs stay in `Prefabs/`.
- The folder-use rule stays: `BattleScene/` and `MainMenuScene/` are siblings and never use each other, only `Shared/`.
- `SettingsPanel` moves back to `Shared/` when the in-game Settings button is added.
- `MapEditorWindow` reads the progress file name from `RunSaves` instead of the `ExpeditionController` alias, and the alias goes.
- Update the folder rules and file tables in `AGENTS.md` and `ARCHITECTURE.md`.

## Step 2: CharacterCard refactor

- The card no longer knows the arranger or the scroll list. It raises events: drag started, dragged, drag ended (each with the card and pointer data) and clicked.
- Whether a card takes input is set explicitly by its owner (a preview card takes none), not inferred from a missing `OwnedCharacter` entry. The inventory binds cards with display data only (name, HP, ATK) and keeps each card's party position itself.
- It supports the stacked layout used in the card slots (a layout switch or a prefab variant; the developer picks the simpler). Its hold spring stays in the card.
- It moves to `Shared/UI/`. The prefab stays in `Prefabs/`.
- **`InventorySidebar`** subscribes to the cards in its list and does what the card did: vertical drags scroll the list, sideways drags go to the arranger. It does not subscribe to the floating proxy card. Battle setup behaviour must not change.
- Gotcha: a component with drag handlers swallows drags, so the parent `ScrollRect` never sees them. Every listener forwards drags to its own scroll list.

## Step 3: Data (pure, tested)

**`SavedCharacters`** (the party, `Characters.json`) gains:
- **selected**: nine entries, one per slot, each a party position (lineup then bench) or empty. Positions, because ids alone can't tell copies apart. A saved selection with out-of-range or repeated positions, or not nine entries, is invalid and the default is used.
- **emptiedAt**: the UTC time a run end left the party empty, absent otherwise. The lockout length lives on the menu, so it is edited in one place.
- Missing fields in an existing file mean no selection and no lockout. Never treat them as a broken file.

New pure operations (the current time is always passed in):
- the default or saved slots
- slot edits: place a position in a slot (the previous occupant goes back), move or swap between slots, remove from a slot, and whether Go is allowed (something in slots 1–3)
- whether the lockout is over, and how long remains. An empty party without emptiedAt (old save) means no lockout
- giving the default crew: replaces the party, clears emptiedAt and the selection, and keeps `LastFinishedRunId`. Resetting the id would make a later run look already finished to `TryResume`

**`RunSaves`** (owns the three saves):
- **Run in progress check without the map list**, for the menu: the same rule as the first part of `TryResume` (both files load, run id newer than the party's last finished run).
- **Store the selection** and **give the default crew**, saving the party.
- **`BeginRun`** forms the expedition from the selection: filled slots 1–3 in order are the lineup, filled slots 4–9 in order the bench, departed = their ids. It no longer draws.
- **`FinishRun`** takes the current UTC time, clears the selection and records emptiedAt when the merged party is empty.
- **`NeedsCrew`** now means the party has nobody and no lockout is running (used by the menu and the Editor fallback).

Tests go in `RunSavesTests.cs` and the party tests: default slots (fewer than 9, more than 9, party order), saved slots, invalid saved selection, slot edits (place on a taken slot, swap, remove), Go needs slots 1–3, duplicates (two copies, one selected), expedition forming order, lockout (new player, empty after a run, elapsed, old save), giving the crew keeps the run id, selection cleared at run end.

## Step 4: Main menu scene

- **Character loading** (today `BattleController.LoadCharacters`) moves to `Shared/`, because the inventory needs names, HP, ATK and ability descriptions. Battle and the run manager call it from there.
- **`MainMenuController`** uses `RunSaves` (Data) for everything saved. It gains the default crew list and random count, the lockout length, the Inventory button and a reference to the Go label.
  - On start it loads the party. If `NeedsCrew` (none, or the lockout is over), it gives the default crew.
  - During the lockout: a UniTask countdown (cancelled on destroy) on the Go label, as described in Decisions.
  - Go: resume when a run is in progress, otherwise open the inventory in select mode.
  - On the inventory's Go: store the selection through `RunSaves`, disable its buttons, block `BackNavigation` and load GameplayScene, like the menu Go does today.
- **`InventoryScreen`** (new, with its own prefab and canvas like the other panels): the layout in "The screen", both modes, the drags, the counter and the ability box. Following the finger during a drag is the only per-frame work; everything else reacts to events. It pushes its Back handler on open and pops it on close (Back closes it, same as the on-screen button). It applies slot edits through the Data operations, only displays, and reports Go with the selection.
- **The slot view** (new, beside `InventoryScreen`): one expedition slot, big or card size, empty or filled, highlighted while a drag is over it.
- **Default crew list warning:** `MainMenuController` gets an editor hint and a "not a character file" warning like `ExpeditionControllerEditor` gives the starting list.
- New buttons use `UIButton`.
- `AGENTS.md` determinism rule: add the random default crew pick in the menu.

## Step 5: GameplayScene

- **Go on the map** calls `BeginRun`. No draw.
- **Run end** passes the current time to `FinishRun`.
- **Editor fallback** (direct Editor play only, e.g. Map Editor Play): if `NeedsCrew` at Go, the drawn `startingCharacters` crew becomes the party as drawn, then `BeginRun` uses the default slots. The `startingCharacters` tooltip is rewritten to say it is the `skipMap` and direct-play crew.

## Files

| File | Change |
|---|---|
| `Presentation/*` | Step 1 moves, `CharacterArtCatalog` to `Shared/` |
| `Shared/UI/CharacterCard.cs`, `Prefabs/CharacterCard.prefab` | events, explicit input flag, stacked layout, moved |
| `BattleScene/Battle/Input/Lineup/Sidebar/InventorySidebar.cs` | listens to card events and routes drags |
| `Data/Entities/SavedCharacters.cs` | selected slots, emptiedAt, slot edits, lockout, default crew |
| `Data/Accessors/RunSaves.cs` | run-in-progress check, store selection, give crew, `BeginRun` from slots, `FinishRun` with time, `NeedsCrew` |
| `Shared/` | character loading (moved from `BattleController`) |
| `MainMenuScene/MainMenuController.cs` | default crew, lockout countdown, Inventory button, resume or select, inventory Go |
| `MainMenuScene/InventoryScreen.cs`, its slot view, `Prefabs/InventoryScreen.prefab` | **new** |
| `BattleScene/ExpeditionController.cs` | `BeginRun`, `FinishRun` with time, Editor fallback, tooltip |
| `Editor/` | default crew list warning, `MapEditorWindow` file name from `RunSaves` |
| `Scenes/MainMenu.unity` | Inventory button, inventory screen, Go label reference |
| `Tests/EditMode/` | see Step 3 |
| `AGENTS.md`, `ARCHITECTURE.md` | folder layout, inventory, lockout, new save fields, determinism rule |

## Edge cases

- Back from map browse to the menu keeps the saved selection.
- Double taps on Go: buttons are disabled once a scene load starts.
- A drag released outside every slot and the sidebar puts the character back where it came from.
- The menu sees a run in progress but `TryResume` then discards it (map removed or changed): GameplayScene opens in browse and map Go uses the saved or default slots. Accepted.

## Verification

1. Compile clean. EditMode tests pass, including the new ones.
2. After Steps 1 and 2: battle setup drags (reorder, bench, from a sidebar card, append) and sidebar scrolling work exactly as before.
3. Delete all saves → menu → Inventory shows the default crew in slots 1–4 (random 4 with an empty list) → Go → select mode → drag the slot 4 character to the sidebar → Go → map Go → the run has 3 characters, the 4th stays in camp and is back after Extraction.
4. Own more than 9: the first 9 fill the slots. Dropping on a taken slot sends its character to the sidebar, slot-to-slot swaps, and the slots are the same after Go, map browse Back and reopening. Go is disabled when slots 1–3 are empty.
5. Tap a character with several abilities: every description is readable in the ability box (it scrolls if needed).
6. Lose everything → Main Menu → Go shows the countdown and is disabled, Inventory and Settings still open → at 0 (shorten the field to test) the crew appears and Go turns on with its label back. Also after restarting Play Mode mid-countdown.
7. A run in progress: menu Go goes straight back to the map.
8. Map Editor Play with no party still starts a run.
9. Inventory button: the grid shows every owned card (duplicates too), tapping shows abilities, nothing can be dragged, Back returns to the menu.
10. Check both modes at tablet, old phone and modern phone in landscape.
