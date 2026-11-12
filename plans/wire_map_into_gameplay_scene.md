# Wire the map into GameplayScene

The map and run code is committed, but `Assets/Scenes/GameplayScene.unity` doesn't reference it yet. A tech artist was working in that scene, so the scene wiring was left out on purpose. Until it's wired, Play throws a NullReferenceException in `ExpeditionController.Start`.

Run this only after the user confirms the tech artist's scene work is merged.

## Rules
- Read `AGENTS.md` first. Never open `ONBOARDING.md`.
- Make every scene change through Unity MCP (`ai-game-developer`). Never hand-edit the `.unity` file. If MCP is unavailable, stop and tell the user.
- Change only what is listed below. Leave the tech artist's objects and values alone.

## Steps
1. **Add the overlay.** Open `GameplayScene`. Instantiate `Assets/_Project/Prefabs/Map/MapOverlay.prefab` as a prefab instance at the scene root, with no parent. Don't override anything inside it: all `MapController` references are already set in the prefab.
2. **Add the popups.** Instantiate `Assets/_Project/Prefabs/ExpeditionPopups.prefab` as a prefab instance at the scene root, with no parent, and don't override anything inside it.
3. **Wire `ExpeditionController`.** It's on an existing scene object, the same one that has `SetupChanges`. Set:
   - `mapFile` = `Assets/_Project/Resources/Data/Maps/desert_outpost.json`
   - `battleController` = the scene's `BattleController`
   - `mapController` = the `MapController` on the new `MapOverlay` instance
   - `popups` = the `ExpeditionPopupsController` on the new `ExpeditionPopups` instance
   - `skipMap` = false
   - Leave `hud` and `startingCharacters` as they are.
4. **Check draw order.** The `MapOverlay` canvas must draw above the battle HUD canvas, and the `ExpeditionPopups` canvas above both. If it doesn't, raise the canvas sort order.
5. **Save the scene.**

## Merge the failure panel into the popups
The failure ending ("Expedition over" after every character is lost) moves into `ExpeditionPopupsController`'s run-end popup. This is code plus scene, done in the same pass as the wiring.
- **Show it as a run-end popup:** `ExpeditionController` shows the failure ending through `ExpeditionPopupsController.ShowRunEnd(RunEnd.Defeated)` (its message is a serialized field on the popups prefab, like the Extraction and Boss messages), and the run end's Restart restarts the run.
- **Stop using the old panel:** `BattleController` no longer calls `hud.ShowExpeditionOver` (in `EnterSetup` and in `OnBattleEnded`).
- **Remove from `BattleHud`:** `ShowExpeditionOver`, `expeditionOverPanel`, `restartButton` and `RestartClicked`.
- **Remove from `ExpeditionController`:** the `hud.RestartClicked` subscription (and unsubscription).
- **Scene:** delete the old `ExpeditionOverPanel` object from the HUD canvas.

## Move battle animations off Update
Follow the `AGENTS.md` rule on Update vs UniTask (UniTask is already in the project after the map cleanup).
- **Change:** `BattleBoard.Update` drives battle playback (`AdvanceSteps`) and ticks the unit animations (`Tick`, which reaches `UnitAnimation`). Move both to UniTask methods with a CancellationToken that start and stop with playback.
- **Keep the same:** pause, the speed slider, Continue, and what a battle cut short by StopBattle or Restart does. Cancel cleanly on stop, restart and destroy, with no errors.
- **Don't change:**
  - `LineupArranger`'s Update: it follows the player's finger while dragging.
  - `OrthographicWidthFitter`.
- **Commit:** this goes in its own commit, separate from the scene commit.

## Verify (per AGENTS.md)
1. The console shows no compile errors.
2. All EditMode tests pass.
3. Delete any `ActiveRun.json` in `Application.persistentDataPath`, then enter Play Mode in `GameplayScene` and check:
   - The map shows. The Start node has the player look, and its next nodes glow.
   - Clicking a glowing node opens battle setup with that node's enemies.
   - Win → a reward popup appears over the battle → Continue → back to the map, with the won node now showing the player look.
   - Losing every character shows the run-end popup with a failure message and Restart, and Restart starts a new run.
   - No console errors.
4. Exit Play Mode and delete the test `ActiveRun.json`.

## Finish
Report the result to the user. Commit the scene together with the failure-panel code changes (`BattleController`, `BattleHud`, `ExpeditionController`) as a single commit, and only if the user asks. The battle animation change is a separate commit.
