# Presentation Reference for AI Agents

Read this before any animation, VFX, SFX, UI, art or scene task. Read `AGENTS.md` first; if the two disagree, `AGENTS.md` wins. For battle rules and class diagrams, see `ARCHITECTURE.md`.

The user on presentation tasks is the project's tech artist and game designer. They build animation mostly in code, plus particle VFX, SFX, UI and art. **The project does not use FEEL.** Don't install it or suggest it.

## Who owns what

Presentation can read Simulation, but Simulation can never see Unity or Presentation code.

| Area | Path | Owner | Agent rule |
|---|---|---|---|
| Data (JSON, loader, validator) | `Scripts/Data/` | Programmer | Read only. Character stats are edited through the Character Editor, not by hand. |
| Simulation (battle rules, commands) | `Scripts/BattleLogic/Simulation/` | Programmer | Read only. If a command lacks needed information, ask the user to request a new field from the programmer. |
| Character Editor tool | `Scripts/Editor/` | Programmer | Use it; don't edit it. |
| Tests | `Tests/EditMode/` | Programmer | Run them; don't edit them. |
| Unit animation, popups, unit view | `Presentation/UnitAnimation.cs`, `PopupLabel.cs`, `UnitView.cs` | Tech artist | Free to edit: code animation and juice. |
| How commands are shown | `Presentation/BattleBoard.cs` (the `Show*` methods and colors) | Tech artist | Add calls for VFX, SFX, shake and hit-stop here. Leave the playback clock and the view lookup alone. |
| HUD | `Presentation/BattleHud.cs` and the `DebugUI` objects | Tech artist | Restyle and replace the UI; keep the events the controller listens to. |
| Flow and lineups | `BattleController.cs`, `Lineups.cs`, `LineupArranger.cs` | Shared | Ask the user before changing; these hold game flow, not visuals. |
| Scene, prefab `GFX`, art, materials, VFX, audio assets | `Scenes/`, `Prefabs/`, `Art/`, new folders | Tech artist | Free to edit. |

Presentation only displays the values commands carry. Never compute damage, targets or winners there.

## How a battle reaches the screen

`BattleSimulator` computes the whole battle first. `BattleBoard` then replays the resulting `BattleScript` one step at a time. `PlayStep` passes each command to `Apply`, which calls a `Show*` method.

| Command | Fields | Use for |
|---|---|---|
| `AttackCommand` | `AttackerId`, `TargetId` | Wind-up, lunge, impact VFX, swing SFX |
| `StatChangedCommand` | `TargetId`, `SourceId`, `HpAmount`, `AtkAmount` (signed), `ResultHp`, `ResultAtk` | Hit sparks, buff sparkles, damage numbers, shake scaled by amount, a beam from source to target |
| `AbilityTriggeredCommand` | `SourceId`, `Trigger` (OnHurt, OnAttack, OnBattleStart, OnDeath) | A different charge-up per trigger type |
| `UnitDiedCommand` | `UnitId` | Death burst, dust, fade |
| `TeamRepositionedCommand` | `Team`, `OrderedUnitIds` | Footstep dust while units slide forward |
| `BattleStartedCommand` / `BattleEndedCommand` | `Units` / `Result` | Intro, victory and defeat stingers |

Timing rules:

- **Speed:** `Apply` passes a `duration` of 0.8 × the step length, capped at 0.6 s. Use it for anything that must follow the speed slider.
- **Pause:** `BattleBoard.Update` returns early while paused, so only what the board ticks stops. Particles and audio run on Unity's clock and must be paused explicitly.
- **Same step:** commands sharing a `Step` play together. Layer their effects; don't queue them.

## Feedback architecture

**Status: planned. `BattleFeedback` doesn't exist yet; check before creating it.**

Put VFX, SFX, shake and hit-stop in one new MonoBehaviour, `BattleFeedback`, in `Scripts/BattleLogic/Presentation/`. `BattleBoard` gets one serialized reference and one call per `Show*` method.

```csharp
[Header("Feedback")]
[SerializeField] private BattleFeedback feedback;

private void ShowAttack(AttackCommand command, float duration)
{
    if (TryFindView(command.AttackerId, out var attacker) && TryFindView(command.TargetId, out var target))
    {
        attacker.Animation.PlayLunge(target.transform.position, duration);
        feedback.PlayAttack(attacker, target, duration);
    }
}
```

`BattleFeedback` has one method per moment (`PlayAttack`, `PlayHit`, `PlayBuff`, `PlayAbility`, `PlayDeath`, `PlayBattleEnd`). It also has `SetPaused(bool)`, called from `BattleBoard.SetPaused`, and `Tick(float)`, called from `BattleBoard.Tick` so its timers stop with the battle.

## Code animation

- Keep core unit moves in `UnitAnimation`. Each move is an `AnimationTimer` with a 0–1 `Progress`, and `Apply()` combines all moves into one position, scale and colour per frame.
- Add a move with one `AnimationTimer`, one `Play…` method and one term in `Apply()`. Moves add or multiply so they can overlap.
- For tuning, replace hard-coded shapes such as `LUNGE_DISTANCE`, `PULSE_SCALE` and `Mathf.Sin` with `[SerializeField] private AnimationCurve` fields under a `[Header]`.
- Never animate `Visual` or `Body` from outside `UnitAnimation`; `Apply()` overwrites them every frame.
- Put idle loops and authored animation on `GFX` or a child of it. Code never writes `GFX`.
- Shake a parent rig of the camera, not the camera itself, so it can't fight `OrthographicWidthFitter`.
- Hit-stop sets `Time.timeScale` near 0, which also freezes the board because it uses `Time.deltaTime`. Time the stop with `Time.unscaledDeltaTime` and keep it short at high speeds.

## Particles and VFX

Build each effect as a prefab, pool a few copies at setup and play them from `BattleFeedback`. Don't instantiate or destroy during a battle.

| Decision | Rule | Why |
|---|---|---|
| One-shot effects | Parent to a world-space `VfxRoot` | Unit views are disabled after their death animation, which would kill a child effect |
| Effects that follow a unit | Child of the unit's `GFX` | Moves with lunges and slides |
| Spawning | Pool 3–4 per effect and reuse the oldest, like `PopupLabel` | No garbage or hitches in battle |
| Pause | `SetPaused` calls `Pause()` / `Play()` on active systems | Particles ignore the board's pause |
| Speed | Set `main.simulationSpeed` to `BattleBoard.StepsPerSecond` ÷ 1.5 (the default speed) | Effects keep pace at high speed |
| Draw order | A sorting layer above units for impacts; inside the unit's `SortingGroup` for auras | Each unit sorts as one group; a dragged unit is raised to order 10 |
| Materials | URP particle or sprite shaders, small textures | Mobile is a target, so keep overdraw and particle counts low |

## Audio

Use Unity's built-in audio, driven from `BattleFeedback`.

- Pool `AudioSource` components and play one-shots from them. Don't create sources during a battle.
- Vary pitch and volume slightly on repeated sounds.
- Route audio through an `AudioMixer` with Music, SFX and UI groups.
- Pause battle sources in `SetPaused`. Don't use `AudioListener.pause`, which would also silence UI sounds.

## UI and character art

Character art:

1. Sprites face right with the pivot at bottom centre, in `_Project/Art/Characters/`.
2. Assign the sprite, fit, scale and offset in `DesertFighters → Character Editor`. It saves them to `CharacterArtCatalog.asset`, which also holds `unitHeight`. Enemies are flipped automatically.
3. Anything beyond one sprite goes under `GFX` in `UnitView.prefab`. Flip is on `Body` only, so `GFX` decoration doesn't mirror.

HUD:

- `BattleHud` raises `StartClicked`, `PauseClicked` and `SpeedChanged`, and writes the button, result and error text.
- A replacement must keep every `[SerializeField]` reference valid and keep those events firing, because `BattleController` depends on them.
- Any EventSystem uses the Input System UI module.
- Unit labels and popups are code-owned: code writes their text, color and alpha. Restyling fonts, sizes and materials is fine. Ask the user before moving or replacing them.

## Files and scene

| Kind | Location |
|---|---|
| Presentation scripts | `_Project/Scripts/BattleLogic/Presentation/` (no new subfolders) |
| Presentation enums | `Presentation/Enums/`, one per file |
| VFX prefabs, materials, textures | `_Project/Art/VFX/` |
| Audio clips and mixers | `_Project/Audio/` |
| UI sprites and fonts | `_Project/Art/UI/` |

`GameplayScene.unity` is the only scene and the likeliest merge conflict. Prefer prefabs, with one instance in the scene. Keep the changes to `BattleBoard.cs` small. Tell the user when a new script means `AGENTS.md` or `ARCHITECTURE.md` needs updating.

## Tooling troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `unity-mcp-cli` or `npm` not recognized | The shell has an old PATH | Add `C:\Program Files\nodejs` and `%APPDATA%\npm` to PATH for that shell |
| Status says the local MCP server is unavailable | Server isn't running | Ask the user to start it from `Window/AI Game Developer`. Don't edit scenes or prefabs by hand |
| Hundreds of missing-reference errors from the MCP package | DLLs are Git LFS pointer files of about 130 bytes | `git lfs install --local`, then `git lfs pull` |
| A package folder is missing and Unity reports "Restoring resolved packages state from cache" | Stale package state | With Unity open, touch `Packages/manifest.json` so it re-resolves |

## Before finishing a change

- The Unity console has no compile errors.
- All EditMode tests pass through MCP (`tests-run`), with open scenes saved first.
- For presentation changes, Play Mode in `GameplayScene`: both lineups show in setup, Start plays to a result with no console errors, and Continue returns to setup.
- Pause mid-battle: animations, particles and sounds all stop and resume together.
- At 10 steps/s, effects keep up.
- The diff touches only presentation-owned files, plus small hooks in `BattleBoard.cs`.
