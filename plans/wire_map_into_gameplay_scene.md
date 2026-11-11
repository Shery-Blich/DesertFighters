# Wire the map into GameplayScene

The map and run code is committed, but `Assets/Scenes/GameplayScene.unity` doesn't reference it yet. A tech artist was working in that scene, so the scene wiring was left out on purpose. Until it's wired, Play throws a NullReferenceException in `ExpeditionController.Start`.

Run this only after the user confirms the tech artist's scene work is merged.

## Rules
- Read `AGENTS.md` first. Never open `ONBOARDING.md`.
- Make every scene change through Unity MCP (`ai-game-developer`). Never hand-edit the `.unity` file. If MCP is unavailable, stop and tell the user.
- Change only what is listed below. Leave the tech artist's objects and values alone.

## Steps
1. **Add the overlay.** Open `GameplayScene`. Instantiate `Assets/_Project/Prefabs/Map/MapOverlay.prefab` as a prefab instance at the scene root, with no parent. Don't override anything inside it: all `MapController` references are already set in the prefab.
2. **Wire `ExpeditionController`.** It's on an existing scene object, the same one that has `SetupChanges`. Set:
   - `mapFile` = `Assets/_Project/Resources/Data/Maps/desert_outpost.json`
   - `battleController` = the scene's `BattleController`
   - `mapController` = the `MapController` on the new `MapOverlay` instance
   - `skipMap` = false
   - Leave `hud` and `startingCharacters` as they are.
3. **Check draw order.** The `MapOverlay` canvas must draw above the battle HUD canvas. If it doesn't, raise the overlay canvas sort order.
4. **Save the scene.**

## Verify (per AGENTS.md)
1. The console shows no compile errors.
2. All EditMode tests pass.
3. Delete any `ActiveRun.json` in `Application.persistentDataPath`, then enter Play Mode in `GameplayScene` and check:
   - The map shows. The Start node has the player look, and its next nodes glow.
   - Clicking a glowing node opens battle setup with that node's enemies.
   - Win → a reward popup appears over the battle → Continue → back to the map, with the won node now showing the player look.
   - No console errors.
4. Exit Play Mode and delete the test `ActiveRun.json`.

## Finish
Report the result to the user. Commit only the scene, as a single commit, and only if the user asks.
