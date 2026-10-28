# Auto-Battler Architecture

This describes what is built under `Assets/_Project/` and includes diagrams. The diagrams use [Mermaid](https://mermaid.js.org/), so they render in GitHub, GitLab, VS Code (Markdown Preview Mermaid Support), Rider and <https://mermaid.live>.

---

## 1. Layers and assemblies

Dependencies point one way: Presentation → Simulation → Data. Data and Simulation have **no Unity references**, so they run in plain C# (tests, servers, external tools).

```mermaid
flowchart LR
    subgraph Content["Content (edited by stakeholders)"]
        JSON[("Resources/Data/Characters/*.json")]
    end

    subgraph Data["DesertFighters.Data (pure C#, Newtonsoft)"]
        Loader[CharacterLoader]
        Validator[CharacterValidator]
        Repo["CharacterRepository<br/>(characters + errors)"]
        Defs["CharacterDefinition<br/>AbilityDefinition<br/>TargetDefinition<br/>EffectDefinition"]
    end

    subgraph Sim["DesertFighters.Simulation (pure C#)"]
        Simulator[BattleSimulator]
        Script[["BattleScript<br/>(commands tagged with steps)"]]
    end

    subgraph Pres["DesertFighters.Presentation (Unity)"]
        Controller["BattleController<br/>(setup + UI)"]
        Board["BattleBoard<br/>(playback + visuals)"]
        Views[UnitView]
    end

    JSON -->|"Resources.LoadAll (text)"| Controller
    Controller -->|"(file name, json) pairs"| Loader
    Loader --> Validator
    Loader --> Repo
    Repo --- Defs
    Controller -->|"repository + lineups + capacity"| Simulator
    Simulator --> Script
    Script -->|"Play(script)"| Board
    Board --> Views
```

| Assembly | Unity engine | Depends on |
|---|---|---|
| `DesertFighters.Data` | none | Newtonsoft.Json |
| `DesertFighters.Simulation` | none | Data |
| `DesertFighters.Presentation` | yes | Data, Simulation, TextMeshPro, UGUI |
| `DesertFighters.Tests.EditMode` | Editor only | Data, Simulation |

---

## 2. Runtime flow of one battle

```mermaid
sequenceDiagram
    actor User
    participant Ctrl as BattleController
    participant Data as CharacterLoader
    participant Sim as BattleSimulator
    participant Board as BattleBoard
    participant View as UnitView

    User->>Ctrl: Click Start (or press Play with Play On Start)
    Ctrl->>Data: Load(all JSON texts)
    Data-->>Ctrl: repository (or errors)
    alt data invalid
        Ctrl-->>User: error label shown, board cleared
    else data valid
        Ctrl->>Sim: Run(repository, playerLineup, enemyLineup, maxTeamSize)
        Note over Sim: whole battle simulated up front,<br/>random unless a seeded Random is passed
        Sim-->>Ctrl: BattleScript (or setup error)
        Ctrl->>Board: Play(script)
        loop every step at stepsPerSecond (unless paused)
            Board->>View: spawn / move / animate / set stats
        end
        Board-->>Ctrl: BattleEnded(result) → result label
    end
```

The presentation layer never computes damage, targets or winners. It only shows the values the commands carry, and controls playback speed and pause.

---

## 3. Data layer classes

```mermaid
classDiagram
    class CharacterDefinition {
        +string Id
        +string DisplayName
        +int Hp
        +int Atk
        +List~AbilityDefinition~ Abilities
    }
    class AbilityDefinition {
        +TriggerType Trigger
        +TargetDefinition Target
        +EffectDefinition Effect
    }
    class TargetDefinition {
        +TargetType Type
        +int Count
    }
    class EffectDefinition {
        +EffectType Type
        +int Hp
        +int Atk
        +string SummonId
        +int SummonCount
    }
    class CharacterLoader {
        +Load(sources)$ CharacterRepository
    }
    class CharacterValidator {
        <<internal>>
        +Validate(source, character, errors)$
    }
    class CharacterRepository {
        +IReadOnlyList~string~ Errors
        +bool IsValid
        +Contains(id) bool
        +Get(id) CharacterDefinition
    }

    CharacterDefinition "1" *-- "0..*" AbilityDefinition
    AbilityDefinition *-- TargetDefinition
    AbilityDefinition *-- EffectDefinition
    CharacterLoader ..> CharacterValidator : uses
    CharacterLoader --> CharacterRepository : returns
    CharacterRepository o-- CharacterDefinition
```

The enums live in `Data/Enums/`, one per file:
- `TriggerType` (OnHurt, OnAttack, OnSpawn, OnDeath) is in `TriggerTypesEnum.cs`.
- `TargetType` (Self, FrontEnemy, RandomEnemy, AllEnemies, RandomAlly, AllyAhead, AllyBehind, AllAllies) is in `TargetTypesEnum.cs`.
- `EffectType` (Damage, Buff, Summon) is in `EffectTypeEnum.cs`.

**Who checks what:**
- **Newtonsoft (`CharacterLoader`):** broken JSON, unknown fields, missing required fields, enum strings.
- **`CharacterLoader`:** sets each id from the file name, cross-file rules (file names that differ only in case, unknown summon ids), and collecting every error per file.
- **`CharacterValidator`:** single-character game rules.

### JSON shape (one file per character, e.g. `scorpion.json`)

**A character's id is its file name** without `.json` (`scorpion`). It is never written in the file, so two characters can't share one. Ids are compared ignoring case: `Snake.json` is found as `snake` in a lineup or `summonId`.

```json
{
    "displayName": "Scorpion",
    "hp": 3,
    "atk": 2,
    "abilities": [
        {
            "trigger": "OnDeath",
            "target": { "type": "RandomEnemy", "count": 1 },
            "effect": { "type": "Damage", "hp": 1, "atk": 0 }
        }
    ]
}
```

`Load` takes `(file name, json)` pairs. Every error names its file and field.

**Validation rules:**
- `displayName`, `hp` and `atk` are required, and the name must not be blank.
- Unknown fields are errors. An old `id` field gets its own message asking to remove it.
- `target` and `effect` cannot be null. `abilities: null` means the character has no abilities.
- `hp` and `atk` must be at least 1.
- Trigger, target and effect values must be real names. Numbers are errors.
- Damage and Buff need a non-zero `hp` or `atk`.
- Summon needs a `summonId` naming an existing character file, `summonCount` >= 1, `hp` >= 1, `atk` >= 1, and the `Self` target.
- Random targets need `count` >= 1.
- File names must not differ only in upper/lower case.

**Any error leaves the repository empty**, so no battle can run on partly invalid data.

---

## 4. Simulation layer classes

### 4.1 State and orchestration

```mermaid
classDiagram
    class BattleSimulator {
        +const int DEFAULT_TEAM_CAPACITY = 5
        +Run(repository, playerLineup, enemyLineup, teamCapacity, random)$ BattleScript
        ~CharacterRepository Repository
        ~Random Random
        ~int TeamCapacity
        ~GetTeam(id) / GetOpponent(id)
        ~ChangeStats(source, target, hp, atk)
        ~SpawnUnit(def, team, hp, atk, index, summonerId)
        ~RecordAbility(source, trigger)
        ~EmitReposition(team)
        -RunAttackExchange() bool
        -ResolveUntilStable() BattleResult?
        -ResolveMoment()
        -ResolveTogether(first, second, trigger)
        -RemoveFinishedDying()
    }
    class BattleTeam {
        +IReadOnlyList~BattleUnit~ Order
        +int AliveCount
        +FrontAlive() BattleUnit
        +IndexOf(unit) int
        +UnitIds() List~int~
    }
    class BattleUnit {
        +int Id
        +CharacterDefinition Definition
        +TeamTypeEnum Team
        +int Hp
        +int Atk
        +bool IsAlive
    }
    class AbilityResolver {
        <<internal static>>
        +Plan(simulator, source, ability)$ Activation
        +Apply(simulator, activation)$
    }
    class TargetSelector {
        <<internal static>>
        +Select(simulator, source, target)$ List~BattleUnit~
    }
    class BattleScript {
        +IReadOnlyList~BattleCommand~ Commands
        +int StepCount
        +BattleResult? Result
        +string Error
        +bool HasError
    }

    BattleSimulator *-- BattleTeam : player team, enemy team
    BattleSimulator --> BattleScript : records, returns
    BattleSimulator ..> AbilityResolver : runs abilities
    AbilityResolver ..> TargetSelector
    BattleTeam o-- BattleUnit
```

A `BattleSimulator` instance is one running battle. Only the static `Run` is public. The simulator is the only thing that changes the battle, so unit state, queued triggers and recorded commands always agree.

**Randomness** comes from a plain `System.Random`, used **only** by `RandomEnemy` and `RandomAlly` targets. Trigger order is never random. The Random is unseeded by default; pass a seeded one (the tests do) to replay a battle exactly. When two units act together, the player unit picks its targets first, so the picks stay repeatable.

**Fixed design rules** (private methods of `BattleSimulator`):

| Rule | Behavior |
|---|---|
| Attack exchange | Both front living units attack each other at the same time |
| Attack damage | The attacker's current atk |
| Trigger order | See §5: moments in time order; inside a moment by trigger type, then front-most slot; equal slots of both teams act together |
| Team capacity | The only setting: `Run`'s `teamCapacity` (default 3, set from `BattleController.maxTeamSize`) |

### 4.2 Target selection and effects

Each one is a `switch` in its own class. To add a target type, add one enum value plus one `case` in `TargetSelector`. `AbilityResolver` works in two phases, so units acting together see the same board: `Plan` picks targets without changing anything, then `Apply` records the activation and carries out its effect. To add an effect type, add one enum value plus one `case` in each phase. Characters are then built purely from data.

**Targeting rules:**
- Only living units are targeted.
- Random picks never repeat a unit, and a count larger than the pool takes everyone.
- `RandomAlly`, `AllAllies`, `AllyAhead` and `AllyBehind` never include the source.
- If there's no valid target, the activation is skipped and records nothing.

### 4.3 The command script (`BattleCommands.cs`)

`BattleCommands.cs` holds the `BattleCommand` base, `BattleScript` and the 7 commands. `BattleResult` and `TeamTypeEnum` are in `BattleLogic/Simulation/Enums/`.

```mermaid
classDiagram
    class BattleCommand {
        <<abstract>>
        +int Step
        +ToString()
    }
    class UnitSpawnedCommand {
        +UnitId, CharacterId, DisplayName
        +Team, Slot, Hp, Atk, SummonerId
    }
    class AbilityTriggeredCommand {
        +SourceId, Trigger
    }
    class AttackCommand {
        +AttackerId, TargetId
    }
    class StatChangedCommand {
        +TargetId, SourceId
        +HpAmount, AtkAmount
        +ResultHp, ResultAtk
    }
    class UnitDiedCommand {
        +UnitId
    }
    class TeamRepositionedCommand {
        +Team, OrderedUnitIds
    }
    class BattleEndedCommand {
        +Result
    }
    BattleCommand <|-- UnitSpawnedCommand
    BattleCommand <|-- AbilityTriggeredCommand
    BattleCommand <|-- AttackCommand
    BattleCommand <|-- StatChangedCommand
    BattleCommand <|-- UnitDiedCommand
    BattleCommand <|-- TeamRepositionedCommand
    BattleCommand <|-- BattleEndedCommand
```

Commands that share a `Step` happen at the same moment and play together.

`StatChangedCommand` amounts are signed: negative is damage, positive is a buff. Presentation uses only the **result** values (`ResultHp`, `ResultAtk`) for state, and uses the amounts only for popup numbers and colors.

The spawn command carries the display name, so Presentation never looks at character data. Commands are not serialized. To replay a battle, re-run it with the same seed and lineups.

| Event | Step |
|---|---|
| Initial spawn of both teams | One step |
| Attack exchange (attacks and their damage) | One step |
| Each ability activation (ability marker, effects, summons and their reposition). Equal-slot activations of both teams share a step. | One step |
| Death of every dying unit with nothing of its own pending (UnitDied + leaving the team + the team closing up) | One step, right after its last ability (or right after the killing step if it has none) |
| Battle end | One step |

---

## 5. Battle algorithm

```mermaid
flowchart TD
    Start([Run]) --> Validate{"Setup valid?<br/>known ids, 1..capacity per team"}
    Validate -- no --> Err([Script with Error, no commands])
    Validate -- yes --> Spawn["Spawn phase<br/>create units, queue OnSpawn"]
    Spawn --> Stable

    subgraph Stable["Resolve until stable"]
        direction TB
        Dead0["Dying units with nothing pending die"]
        Pending{"Triggers pending?"}
        Moment["Take the moment of the earliest step,<br/>sort: type, then slot"]
        Resolve["Resolve the next trigger<br/>(with its equal-slot partner from the other team):<br/>plan targets, then apply"]
        Dead["Dying units with nothing pending die:<br/>UnitDied + team closes up, one step"]
        Dead0 --> Pending
        Pending -- yes --> Moment --> Resolve --> Dead
        Dead -- "moment not done" --> Resolve
        Dead -- "moment done" --> Pending
    end

    Stable -- "nothing pending" --> End{"A team has no living units?"}
    End -- yes --> Done["Record BattleEnded<br/>Win / Draw"]
    End -- no --> Exchange["Attack exchange<br/>front units hit each other,<br/>queue OnAttack, OnHurt, OnDeath"]
    Exchange --> Stable
    Done --> Out([BattleScript])
```

Rules that matter:

- **Moments.** Every step that causes triggers starts a moment. Moments resolve in the order their steps happened, so a unit that fainted earlier dies earlier.
- **Order inside a moment:** OnSpawn, OnAttack, OnHurt, OnDeath. Within a type, front-most slot first.
- **The same trigger type from the same slot of both teams acts together** in one step. Both pick targets from the same board, then both effects apply. There is no coin flip and no randomness in ordering.
- **A unit faints the moment its hp reaches 0.** From then on it can't be targeted and ignores new events. Its own pending abilities still run: OnAttack and OnHurt from the killing exchange, then its OnDeath.
- **A fainted unit dies as soon as nothing of its own is pending.** That is the step right after its last ability, or right after the killing step if it has none. Units that finish in the same step die together. They leave the team, and the team closes up, in that same step.
- **Hurt** fires only when hp actually drops and the damage came from a different unit.
- **Triggers are only queued** for units that have an ability for them.
- **Summons** follow Super Auto Pets:
  - They take a dying source's slot, or go directly in front of a living source.
  - A dying source stays listed until its OnDeath has resolved, so its summons are inserted at its index. It dies in the next step.
  - Dying units count toward the capacity until they die. A dying source's own slot is reused. Overflow is skipped.
- **Known open issue:** there is no loop cap yet. Two units that can never damage each other (for example, both at 0 atk after debuffs) loop forever.

---

## 6. Presentation layer classes

The scene is built in the Unity Editor. Nothing is created by script at start-up. The board layout, unit views, popup labels, colors and UI are real objects that can be edited in Edit mode.

```mermaid
classDiagram
    class BattleController {
        -List~string~ playerTeam
        -List~string~ enemyTeam
        -bool playOnStart
        -int maxTeamSize
        -BattleBoard board
        -LineupArranger arranger
        -Button startButton, pauseButton
        -Slider speedSlider
        -TMP_Text startLabel, pauseLabel, speedLabel, resultLabel, errorLabel
        +StartBattle() bool
        +MovePlayerUnit(from, to)
    }
    class LineupArranger {
        -float liftOffset, liftScale, hysteresisMargin, copyAlpha
    }
    class BattleBoard {
        -float stepsPerSecond
        -Transform playerFront, enemyFront
        -float slotSpacing
        -UnitView[] playerViews, enemyViews
        +bool IsPaused
        +float StepsPerSecond
        +event BattleEnded
        +ShowSetup(script)
        +ReorderPlayerSetup(from, to)
        +ShowCopy / HideCopy
        +Play(script)
        +Stop()
        +SetPaused(paused)
        +Clear()
    }
    class UnitView {
        -PopupLabel[] popups
        +bool IsFinished
        +Initialize(id, name, color, hp, atk)
        +SetStats(hp, atk)
        +MoveTo / PlayLunge / PlayFlash
        +PlayPulse / PlaySpawn / PlayDeath
        +ShowPopup(text, color, duration)
        +Tick(deltaTime)
    }
    class PopupLabel {
        +Show(text, color, duration)
        +Tick(deltaTime)
    }
    class AnimationTimer {
        <<internal struct>>
    }
    class OrthographicWidthFitter

    BattleController --> BattleBoard
    BattleController --> LineupArranger
    LineupArranger --> BattleBoard
    LineupArranger --> BattleController
    BattleBoard o-- UnitView : pre-placed, reused
    UnitView o-- PopupLabel : pre-placed, reused
    UnitView *-- AnimationTimer
    PopupLabel *-- AnimationTimer
```

- **Loading:** `BattleController` reads every `.json` in `Resources/Data/Characters` on each start, sorted by name, and hands the text to the Data layer. Data and setup errors go to the error label and the console.
- **Playback clock:** `BattleBoard` advances `stepsPerSecond` steps per second; the Inspector slider is limited to a valid range. Each step's commands go through a `switch` on the command type. Animation durations scale with the step length (capped at 0.6 s). Pausing stops both the clock and every in-flight animation.
- **No create or destroy during a battle:**
  - `BattleBoard` reuses the pre-placed views, with a separate pool per team (`playerViews`, `enemyViews`). A view returns to its team's pool once its death animation and popups finish.
  - Each unit view has pre-placed popup labels that take turns, so a burst of hits overwrites the oldest.
  - The board logs an error if it ever runs out of views. Keep at least 2 per unit of the largest team, plus spares.
- **Slots:** each team has one front anchor and a spacing. Slot *n* sits *n* spacings behind the front (player to the left, enemy to the right), so any team size works. Gizmos preview the slots in the Scene view (`previewSlotsPerTeam`).
- **Scene objects:**
  - `BattleSystem` holds `BattleController`.
  - `Board` holds `BattleBoard`, the two front anchors (`PlayerFront`, `EnemyFront`) and the pre-placed views under `UnitViews/PlayerTeam` (`PlayerView0-6`) and `UnitViews/EnemyTeam` (`EnemyView0-6`).
  - The orthographic camera has the width fitter.
  - `DebugUI` holds the Start, Pause and speed controls, all wired into `BattleController`.
- **Lineups:** the Player Team and Enemy Team lists are used as typed. An empty list means a random team of `maxTeamSize` characters, rolled once at startup (with the controller's own `lineupRandom`, not the battle's `Random`). The controller keeps the current lineups, so the arranged order survives battles.
- **Setup phase:**
  - On startup and after `BattleEnded` (after `setupReturnDelay` seconds) the controller reloads and validates the data and lineups, then runs a dry simulation to validate them and passes its script to `BattleBoard.ShowSetup`. The board shows both lineups at their slots (the lineup spawns of the first step) and runs animations even if a battle was paused. Pause has no effect in setup; the pause button is not interactable.
  - Start disables the arranger (which cancels any drag), simulates with the current player order and plays the script. The Start button reads "Start" in setup and "Restart" while a battle runs.
  - `Play On Start` skips setup and starts the battle immediately (off in the scene).
- **`LineupArranger`:** sits on `PlayerDropArea`, a `BoxCollider2D` over the player's half. It receives EventSystem drag events (a `Physics2DRaycaster` on the camera; mouse and touch, one pointer at a time) and is enabled only during setup.
  - The unit nearest the press (within half a slot spacing) is lifted: enlarged, drawn on top via the `SortingGroup` on `UnitView`, held `liftOffset` above the pointer.
  - A semi-transparent copy (`BattleBoard.ShowCopy`, a spare pooled player view) marks the target slot, the nearest occupied slot with hysteresis (`hysteresisMargin`). The units in between slide to make room.
  - Dropping inside the area reorders (insert and shift) through `BattleController.MovePlayerUnit`, which updates the lineup and calls `BattleBoard.ReorderPlayerSetup`. Dropping outside, or an interrupted drag, snaps everything back. Enemy units are not draggable.
  - Once on enable it scales `EventSystem.pixelDragThreshold` by `Screen.dpi / 160`.
- **Editing:** the lineups, `maxTeamSize`, `Play On Start` and `setupReturnDelay` are Inspector fields on `BattleController`; lift and hysteresis tuning is on `LineupArranger`. Playback speed is on `BattleBoard`.

---

## 7. Folder map

```text
Assets/
├─ _Project/
│  ├─ Art/Square.png                       placeholder sprite
│  ├─ Prefabs/UnitView.prefab              gray-box unit
│  ├─ Resources/Data/Characters/*.json     character data (edit these)
│  ├─ Scripts/                             one folder per assembly; only an Enums/ subfolder allowed
│  │  ├─ Data/                             definitions, loader, validator, repository, link.xml
│  │  │  └─ Enums/                         TriggerType, TargetType, EffectType
│  │  └─ BattleLogic/
│  │     ├─ Simulation/                    simulator, team, unit, commands, ability resolver, target selector
│  │     │  └─ Enums/                      TeamTypeEnum, BattleResult
│  │     └─ Presentation/                  controller (+ UI), board (+ playback), unit view, popup, timer, camera fitter
│  └─ Tests/EditMode/                      data and simulation tests + TestBattle helpers
└─ Scenes/GameplayScene.unity
```

---

## 8. How to extend

| I want to… | Do this |
|---|---|
| Add a character | Add a JSON file in `Resources/Data/Characters/` (its file name is its id). With an empty lineup list, it can appear in the next random roll. |
| Change a stat or ability | Edit the character's JSON |
| Add a new target type | Add the enum value and a `case` in `TargetSelector.Select` |
| Add a new effect type | Add the enum value and a `case` in `AbilityResolver.Resolve` |
| Change who attacks or the damage formula | Edit `RunAttackExchange` in `BattleSimulator` |
| Change trigger ordering | Edit `TriggerRank` / `CompareTriggers` in `BattleSimulator` (death timing: `RemoveFinishedDying`) |
| Add a new command | Add the class in `BattleCommands.cs`, record it from the simulator, and handle it in `BattleBoard`'s command `switch` |
| Allow bigger teams | Raise `maxTeamSize` on `BattleController` and add unit views to the board (at least 2 per unit of the largest team, plus spares) |
| Replay a battle exactly | Pass `new System.Random(seed)` to `BattleSimulator.Run` |
| Change the layout | Move the front anchors or change `slotSpacing` on `Board` in the scene |
