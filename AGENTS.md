# AGENTS.md

DesertFighters is a 2D auto-battler in the style of Super Auto Pets, built in Unity (URP, PC + mobile). Two teams of up to 3 units each (the default capacity) fight, and only the front units attack. Everything else happens through ability triggers defined in JSON.

This file tells you where things are so you don't need to read the whole repo. For the details (diagrams, algorithm, step rules), see `ARCHITECTURE.md`. Read only the section you need.

## Where things are

| What | Where |
|---|---|
| Character data (JSON, one file per character) | `Assets/_Project/Resources/Data/Characters/` |
| Data definitions, enums, JSON loading and validation | `Assets/_Project/Scripts/Data/` |
| Battle simulation (pure C#) | `Assets/_Project/Scripts/BattleLogic/Simulation/` |
| Visuals, playback, UI (MonoBehaviours) | `Assets/_Project/Scripts/BattleLogic/Presentation/` |
| EditMode tests and test helpers (`TestBattle`) | `Assets/_Project/Tests/EditMode/` |
| The only scene | `Assets/Scenes/GameplayScene.unity` |
| Unit prefab | `Assets/_Project/Prefabs/UnitView.prefab` |
| Newtonsoft DLL | `Assets/Plugins/NuGet/` |

## Which file to open

| Task | File |
|---|---|
| JSON fields of a character, ability, target or effect | `Data/CharacterDefinition.cs`, `AbilityDefinition.cs`, `TargetDefinition.cs`, `EffectDefinition.cs` |
| Enums (trigger, target, effect types) | `Data/Enums/` |
| Enums (team, battle result) | `BattleLogic/Simulation/Enums/` |
| Parsing, id from file name, summon references | `Data/CharacterLoader.cs` |
| Per-character validation rules and messages | `Data/CharacterValidator.cs` |
| Battle loop, attacks, damage, trigger order, stat changes, spawning | `BattleLogic/Simulation/BattleSimulator.cs` |
| What an effect does (Damage, Buff, Summon) | `BattleLogic/Simulation/AbilityResolver.cs` |
| Who an ability targets | `BattleLogic/Simulation/TargetSelector.cs` |
| Command types, `BattleScript` | `BattleLogic/Simulation/BattleCommands.cs` |
| Team order and slots | `BattleLogic/Simulation/BattleTeam.cs` |
| How commands are shown, playback speed and pause | `BattleLogic/Presentation/BattleBoard.cs` |
| Lineups (typed or random), loading, setup phase, start, the UI buttons and labels | `BattleLogic/Presentation/BattleController.cs` |
| Drag-and-drop reordering of the player lineup in setup | `BattleLogic/Presentation/LineupArranger.cs` |
| Unit animations and stat labels | `BattleLogic/Presentation/UnitView.cs` |

## Rules

**Architecture**
- **Four assemblies, dependencies one way:** Presentation → Simulation → Data, and Tests → Data + Simulation. Don't merge, split or add assemblies.
- **Data and Simulation are engine-free** (`noEngineReferences`). Never use `UnityEngine` there.
- **Presentation has no game logic.** It only displays the values the commands carry. Damage, targets and winners are decided in Simulation.
- **One unit type, behavior from data.** No per-character classes. A new target or effect is one enum value plus one `case` (in `TargetSelector` or `AbilityResolver`).
- **Determinism:** randomness is only the `System.Random` passed into `BattleSimulator.Run`. Never iterate a dictionary or hash set in a way that affects gameplay order. Don't add or reorder `Random` calls casually, because that changes seeded battles.
- **Commands are typed classes in `BattleCommands.cs`.** Don't turn them into a generic or flat event shape.

**Folders**
- **Folder rule (`Scripts/`):** `Data/` plus `BattleLogic/` (holding `Simulation/` and `Presentation/`). One folder per assembly, each with an optional `Enums/` subfolder and no other subfolders. No folder may hold a single script.
- **Enums go in their layer's `Enums/` folder, one enum per file** (`*Enum.cs`), inside the layer's namespace. Commands stay grouped in `BattleCommands.cs`.

**Data and validation**
- **Validation messages are a stakeholder contract.** Each one names its file and field, and `DataLayerTests` asserts on the exact text. Update both together.
- **No C# records or init-only properties.** Unity's BCL lacks `IsExternalInit`.

**Code style**
- Match the surrounding code:
  - Braces on new lines and `var`.
  - `UPPER_SNAKE` constants.
  - `[SerializeField] private` fields with `[Header]` groups.

## Working with Unity

- **Use Unity MCP (`ai-game-developer`) for anything in the Editor:** scene and prefab edits, moving or renaming assets, running tests, reading the console.
- **If MCP is disconnected, stop and ask the user.** Don't edit `.unity` or `.prefab` files by hand.
- **Move or rename scripts and assets inside Unity** (AssetDatabase), not on disk, so `.meta` GUIDs survive. Scene and prefab references bind by GUID.
- **Before deleting or renaming a MonoBehaviour,** move its serialized values and references onto the replacement in the scene first, then remove the component, then delete the script.
- **Input System only.** Any EventSystem uses the Input System UI module.

## Verifying a change

1. **Compile:** the Unity console has no compile errors.
2. **Tests:** run the EditMode tests through MCP (`tests-run`). All must pass. Open scenes must be saved first.
3. **Play:** for presentation or scene changes, enter Play Mode in `GameplayScene`. Setup shows both lineups; the battle starts when Start is pressed (unless `playOnStart` is on) and plays to a result with no console errors, then setup returns.
