# Auto-Battler Architecture

This describes what is built under `Assets/_Project/` and includes diagrams. The diagrams use [Mermaid](https://mermaid.js.org/), so they render in GitHub, GitLab, VS Code (Markdown Preview Mermaid Support), Rider and <https://mermaid.live>.

---

## 1. Layers and assemblies

Dependencies point one way: Editor → Presentation → Simulation → Data. Data and Simulation have **no Unity references**, so they run in plain C# (tests, servers, external tools).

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
        Writer["CharacterWriter"]
        Exp["Expedition, Roster, OwnedCharacter<br/>(lineup + bench, Win/Lose/Draw)"]
        MapData["MapDefinition, MapEnemyDefinition, MapLoader, MapValidator, MapWriter<br/>(map file, rules, writing)"]
        Saves["SavedCharacters + SavedCharactersAccessor (Characters.json)<br/>MapRun + MapRunAccessor (MapProgress.json)"]
    end

    subgraph Sim["DesertFighters.Simulation (pure C#)"]
        Simulator[BattleSimulator]
        Script[["BattleScript<br/>(commands tagged with steps)"]]
    end

    subgraph Pres["DesertFighters.Presentation (Unity)"]
        Controller["BattleController<br/>(standalone: setup + playback)"]
        Hud["BattleHud<br/>(buttons, labels)"]
        Lineups["Lineups<br/>(player lineup from the expedition, enemy roll)"]
        ExpCtrl["ExpeditionController<br/>(run manager: expedition, map run, results)"]
        MapCtrl["MapController + MapNodeView<br/>(display only)"]
        PopupsCtrl["ExpeditionPopupsController<br/>(reward and run-end popups)"]
        Setup["LineupChangeApplier + InventorySidebar<br/>(setup edits, bench cards)"]
        Board["BattleBoard<br/>(playback + visuals)"]
        ViewSet["UnitViewsController"]
        Views[UnitView]
        Catalog[["CharacterArtCatalog<br/>(character file to sprite + fit)"]]
    end

    subgraph Ed["DesertFighters.Editor (Editor only)"]
        Window["CharacterEditorWindow<br/>(Character Editor)"]
        MapWindow["MapEditorWindow + MapCanvas<br/>(Map Editor)"]
    end

    JSON -->|"Resources.LoadAll (text)"| Controller
    Controller -->|"(file name, json) pairs"| Loader
    Loader --> Validator
    Loader --> Repo
    Repo --- Defs
    Controller -->|"repository + lineups + capacity"| Simulator
    Simulator --> Script
    Script -->|"Play(script)"| Board
    Controller --> Hud
    Controller --> Lineups
    ExpCtrl -->|"EnterSetup, events"| Controller
    ExpCtrl --> MapCtrl
    ExpCtrl --> MapData
    ExpCtrl -->|"two save files"| Saves
    Controller --> Setup
    ExpCtrl --> Exp
    Setup --> Exp
    Board --> ViewSet
    ViewSet --> Views
    Catalog -->|"entry per character file"| Board
    Window -->|"characters written as JSON"| Writer
    Writer --> JSON
    Window -->|"sprite + fit"| Catalog
    MapWindow -->|"maps written as JSON"| MapData
```

| Assembly | Unity engine | Depends on |
|---|---|---|
| `DesertFighters.Data` | none | Newtonsoft.Json |
| `DesertFighters.Simulation` | none | Data |
| `DesertFighters.Presentation` | yes | Data, Simulation, TextMeshPro, UGUI |
| `DesertFighters.Editor` | Editor only | Data, Presentation |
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

    User->>Ctrl: Click Start
    Ctrl->>Data: Load(all JSON texts)
    Data-->>Ctrl: repository (or errors)
    alt data invalid
        Ctrl-->>User: error label shown, board cleared
    else data valid
        Ctrl->>Sim: Run(repository, playerLineup, enemyLineup, playerCapacity, enemyCapacity, enemyBonuses)
        Note over Sim: whole battle simulated up front,<br/>no randomness: same lineups, same battle
        Sim-->>Ctrl: BattleScript (or setup error)
        Ctrl->>Board: Play(script)
        loop every step at stepsPerSecond (unless paused)
            Board->>View: bind ids / move / animate / set stats
        end
        Board-->>Ctrl: BattleEnded(result) → result label, BattleFinished event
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
        +CharacterClass? Class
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
    }
    class EffectDefinition {
        +EffectType Type
        +int Hp
        +int Atk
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
- `TriggerType` (OnHurt, OnAttack, OnBattleStart, OnDeath) is in `TriggerTypesEnum.cs`.
- `TargetType` (Self, AllyAhead, AllyBehind, FirstAlly, LastAlly, FirstEnemy, LastEnemy, AllAllies, AllEnemies, AllCharacters) is in `TargetTypesEnum.cs`. Every type is a fixed position; nothing is random.
- `CharacterClass` (Attacker, Buffer, Healer) is in `CharacterClassEnum.cs`. It is optional and only shown in battle.
- `EffectType` (Damage, Buff, Heal, Push) is in `EffectTypeEnum.cs`. `PushPosition` (First, Second, Third, Last) is in `PushPositionEnum.cs`.

**Who checks what:**
- **Newtonsoft (`CharacterLoader`):** broken JSON, unknown fields, missing required fields, enum strings. The loader rewrites the unknown-field and unknown-name errors into plain messages that name the file, the path and the field.
- **`CharacterLoader`:** sets each id from the file name, cross-file rules (file names that differ only in case), and collecting every error per file.
- **`CharacterValidator`:** single-character game rules.

### JSON shape (one file per character, e.g. `scorpion.json`)

**A character's id is its file name** without `.json` (`scorpion`). It is never written in the file, so two characters can't share one. The definition classes are also the JSON shape: the field order, and which fields are left out when written (`class` when null, `abilities` when empty, an effect's `hp` and `atk` when 0, an ability's `description` when empty), are declared on their members. `CharacterWriter.ToJson` is one serialize call. Ids are compared ignoring case: `Snake.json` is found as `snake` in a lineup.

```json
{
    "displayName": "Scorpion",
    "class": "Attacker",
    "hp": 3,
    "atk": 2,
    "abilities": [
        {
            "trigger": "OnDeath",
            "target": { "type": "LastEnemy" },
            "effect": { "type": "Damage", "hp": 1, "atk": 0 },
            "description": "On death: deal 1 damage to the last enemy."
        }
    ]
}
```

`Load` takes `(file name, json)` pairs. Every error names its file and field.

**Validation rules:**
- `displayName`, `hp` and `atk` are required, and the name must not be blank.
- `class` is optional (Attacker, Buffer or Healer). A missing `class` means no class.
- An ability's `description` is optional free text written by the designer. It is what the ability window shows (in battle when the ability fires, and in setup when the unit is selected); an ability without one shows no window. It is presentation only: the simulation and its commands never carry it. `BattleBoard` gets the characters from `BattleController` (`ShowSetup`, `Play`) and gives each `UnitView` its abilities; when an ability fires, the window shows the unit's descriptions for that trigger (`UnitView.GetAbilityDescription`).
- Unknown fields are errors, reported in plain words with the file and the path, e.g. `a.json: abilities[0]: 'atack' is not a known field.`
- `target` and `effect` cannot be null. `abilities: null` means the character has no abilities.
- `hp` and `atk` must be at least 1.
- Trigger, target, effect and class values must be real names (`NamedEnumConverter` reports `<path>: '<value>' is not a valid <kind>.`). A number that is not a defined value is an error; a number that matches one (e.g. `"trigger": 0`) is accepted as that value. A removed target such as `RandomEnemy` or `FrontEnemy` is reported with its file and field.
- An OnDeath ability cannot target Self (`abilities[n].target.type: an OnDeath ability cannot target Self.`).
- Damage and Buff need a non-zero `hp` or `atk`.
- Heal needs `hp` >= 1 and `atk` 0. It restores hp up to the unit's max hp and uses no other field.
- Push needs `position` (First, Second, Third or Last), `hp` and `atk` 0, and a single-target target type (not AllAllies, AllEnemies or AllCharacters). `position` is not allowed on any other effect.
- File names must not differ only in upper/lower case.

**Any error leaves the repository empty**, so no battle can run on partly invalid data.

---

## 4. Simulation layer classes

### 4.1 State and orchestration

```mermaid
classDiagram
    class BattleSimulator {
        +const int MAX_TURNS = 25
        +const int MAX_STEPS = 60
        +Run(repository, playerLineup, enemyLineup, playerCapacity, enemyCapacity, enemyBonuses)$ BattleScript
        -CharacterRepository repository
        ~GetTeam(id) / GetOpponent(id)
        ~ChangeStats(source, target, hp, atk)
        ~PlaceUnit(def, team, startingUnits)
        ~RecordAbility(source, trigger)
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

**No randomness.** The simulation never rolls dice, so the same lineups always play the same way. The only random rolls in the game are outside the simulation: the starting lineup draw in `ExpeditionController` and, in `skipMap` mode only, the enemy roll in `Lineups`. When two units act together, the player unit goes first, so the order of effects is fixed.

**Fixed design rules** (private methods of `BattleSimulator`):

| Rule | Behavior |
|---|---|
| Attack exchange | Both front living units attack each other at the same time |
| Attack damage | The attacker's current atk |
| Trigger order | See §5: moments in time order; inside a moment by trigger type, then front-most slot; equal slots of both teams act together |
| Enemy bonuses | Optional `enemyBonuses`: one `MapEnemyDefinition` per enemy, matched to the enemy lineup by index (a missing one means no bonus). The bonus is added to that enemy only, hp stays at least 1 and atk at least 0 |
| Team capacity | The setting: `Run`'s `playerCapacity` and `enemyCapacity`, each the anchor count of that team on `BattleBoard` |

### 4.2 Target selection and effects

Each one is a `switch` in its own class. To add a target type, add one enum value plus one `case` in `TargetSelector`. `AbilityResolver` works in two phases, so units acting together see the same board: `Plan` picks targets without changing anything, then `Apply` records the activation and carries out its effect. To add an effect type, add one enum value plus one `case` in each phase. Characters are then built purely from data.

**Targeting rules:**
- Only living units are targeted.
- `AllyAhead`, `AllyBehind`, `FirstAlly`, `LastAlly` and `AllAllies` never include the source. `FirstAlly` and `LastAlly` pick the front-most and back-most other living ally.
- `FirstEnemy` and `LastEnemy` pick the front-most and back-most living enemy.
- `AllCharacters` picks every living unit of both teams, the source's team front to back (the source in its own slot) and then the opposing team front to back. It includes the source, except on an `OnDeath` ability, where the dying source is left out. The order matters because effects apply, and hurt and death triggers queue, in target order.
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
    class BattleStartedCommand {
        +Units: StartingUnit list
    }
    class StartingUnit {
        +UnitId, CharacterId, DisplayName, Class
        +Team, Slot, Hp, Atk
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
    BattleCommand <|-- BattleStartedCommand
    BattleCommand <|-- AbilityTriggeredCommand
    BattleCommand <|-- AttackCommand
    BattleCommand <|-- StatChangedCommand
    BattleCommand <|-- UnitDiedCommand
    BattleCommand <|-- TeamRepositionedCommand
    BattleCommand <|-- BattleEndedCommand
```

Commands that share a `Step` happen at the same moment and play together.

`StatChangedCommand` amounts are signed: negative is damage, positive is a buff or a heal. Presentation uses only the **result** values (`ResultHp`, `ResultAtk`) for state, and uses the amounts only for popup numbers and colors.

The battle-start command lists the starting units of both teams (player first, each team in slot order). It carries the display name and the optional class, so Presentation never looks at character data. Commands are not serialized. To replay a battle, re-run it with the same lineups.

| Event | Step |
|---|---|
| Battle start (both lineups, one `BattleStartedCommand`) | One step |
| Attack exchange (attacks and their damage) | One step |
| Each ability activation (ability marker and effects). One activation per step, except the equal-slot activations caused by the attack exchange, which share a step. | One step |
| Death of every dying unit with nothing of its own pending (UnitDied + leaving the team + the team closing up) | One step, right after its last ability (or right after the killing step if it has none) |
| Battle end | One step |

---

## 5. Battle algorithm

```mermaid
flowchart TD
    Start([Run]) --> Validate{"Setup valid?<br/>known ids, 1..capacity per team"}
    Validate -- no --> Err([Script with Error, no commands])
    Validate -- yes --> Spawn["Battle start<br/>create units, record lineups, queue OnBattleStart"]
    Spawn --> Stable

    subgraph Stable["Resolve until stable"]
        direction TB
        Dead0["Dying units with nothing pending die"]
        Pending{"Triggers pending?"}
        Moment["Take the moment of the earliest step,<br/>sort: type, then slot"]
        Resolve["Resolve the next trigger<br/>(only for the attack exchange: with its equal-slot partner<br/>from the other team): plan targets, then apply"]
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
- **Order inside a moment:** OnBattleStart, OnAttack, OnHurt, OnDeath. Within a type, front-most slot first, the player first on equal slots.
- **Pairs only off the attack exchange.** The same trigger type from the same slot of both teams acts together in one step only when the attack exchange caused it. Both pick targets from the same board, then both effects apply.
- **Everything else resolves one activation per step**, including the opening OnBattleStart triggers and everything caused by an ability, in the order it was caused. There is no coin flip and no randomness in ordering.
- **A unit faints the moment its hp reaches 0.** From then on it can't be targeted and ignores new events. Its pending OnHurt and OnAttack are dropped, wherever they are queued. Its OnDeath still runs.
- **A fainted unit dies as soon as nothing of its own is pending.** That is the step right after its last ability, or right after the killing step if it has none. Units that finish in the same step die together. They leave the team, and the team closes up, in that same step.
- **Atk debuffs last for one attack.** The atk a unit loses to debuffs adds up and counts only for its next attack. Right after the attack exchange, in a step of its own, each front unit gets that atk back (a normal `StatChangedCommand`, so no OnHurt); OnAttack abilities resolve after it. A debuff on a unit that is not at the front waits until that unit attacks. Atk buffs are never given back.
- **Hurt** fires only when hp actually drops and the damage came from a different unit.
- **Triggers are only queued** for units that have an ability for them.
- **Heal** restores hp up to the target's **max hp** and never lowers hp. Max hp starts as the hp the unit spawned with; every Buff that adds hp raises it by the same amount; damage never lowers it. Example: base hp 3, buffed +7 (hp 10, max 10), hit down to 3, healed 5 ends at 8. A heal on a unit at max hp changes nothing: `ChangeStats` sees a 0 change, so there is no `StatChangedCommand` and no OnHurt.
- **Push** moves its single target to a named position inside the target's own team (an enemy target reorders the enemy team). Positions count living units only, front = First; a position past the back clamps to the back. Dying units keep their place relative to the living units around them. If the target is already there, or is dead by the time the effect applies, nothing happens and nothing is recorded. A Push records `AbilityTriggeredCommand` and then a `TeamRepositionedCommand`; it fires no triggers.
- **Battle length caps** make sure every battle ends:
  - `MAX_TURNS = 25`: after 25 attack exchanges with no result, the battle ends in a Draw.
  - `MAX_STEPS = 60`: once the script reaches 60 steps, anywhere (also inside a trigger loop that needs no attacks, for example OnHurt damage that is outhealed), resolving stops, the pending triggers and the current moment are cleared, and the battle ends in a Draw. The script can end a step or two past the cap (a step already open, then the end step). `BattleEnded` is recorded as usual.

---

## 6. Presentation layer classes

The scene is built in the Unity Editor. Nothing is created by script at start-up. The board layout, the HUD and the colors are real objects that can be edited in Edit mode. The unit views are the exception: the board creates them from the unit prefab, once, on the first setup.

```mermaid
classDiagram
    class BattleController {
        -BattleBoard board
        -LineupDragInput arranger
        -BattleHud hud
        -LineupChangeApplier changes
        -InventorySidebar sidebar
        -BattleState state
        +Initialize()
        +EnterSetup(expedition, enemyLineup) bool
        +StartBattle() bool
        +StopBattle()
        +event BattleFinished
        +event ContinueClicked
    }
    class ExpeditionController {
        -List~TextAsset~ startingCharacters
        -TextAsset mapFile
        -bool skipMap
        -Expedition expedition
        -MapRun run
        +Restart()
    }
    class MapController {
        +event NodeClicked
        +Build(map)
        +Show(run) / Hide()
    }
    class ExpeditionPopupsController {
        +event ContinueClicked
        +event RestartClicked
        +ShowReward(ids)
        +ShowRunEnd(RunEnd end)
        +Hide()
    }
    class MapNodeView {
        +Initialize(definition, onClicked)
        +SetState(state)
        +ApplyVisual(prefab)
    }
    class LineupChangeApplier {
        +event Changed
        +Begin(lineups, expedition, repository)
        +Reorder / Replace / Bench / Append
        +Describe(entry) StartingUnit
    }
    class InventorySidebar {
        +Refresh(roster, repository)
        +ShowGhost / HideGhost / SetDragged
        +BeginProxy / MoveProxy / EndProxy
        +IsOver(screenPosition) bool
    }
    class CharacterCard {
        +Bind(entry, name, hp, atk)
        +BindPreview(name, hp, atk)
    }
    class BattleState {
        <<enum>>
        Setup
        Running
        Ended
    }
    class BattleHud {
        -Button startButton, pauseButton
        -Slider speedSlider
        -TMP_Text startLabel, pauseLabel, speedLabel, resultLabel, errorLabel
        +event StartClicked, PauseClicked, SpeedChanged
        +ShowState(state, paused)
        +ShowResult / ShowError
    }
    class Lineups {
        +Prepare(expedition, enemyFiles, repository, enemySize) string
        +Reset()
        +MovePlayerUnit / ReplacePlayerUnit
        +RemovePlayerUnit / AppendPlayerUnit
    }
    class LineupDragInput {
        -float liftOffset, liftScale, hysteresisMargin, copyAlpha
    }
    class BattleBoard {
        -float stepsPerSecond
        -Transform[] playerAnchors, enemyAnchors
        -UnitView unitViewPrefab
        -Transform viewsParent
        -CharacterArtCatalog artCatalog
        +bool IsPaused
        +float StepsPerSecond
        +event BattleEnded
        +CreateViews()
        +ShowSetup(startingUnits)
        +ReorderPlayerSetup(from, to)
        +ShowCopy / HideCopy
        +RefillPlayerSlot / RemovePlayerSlot / AppendPlayerSetup
        +PreviewHidden(slot, hidden)
        +Play(script)
        +Stop()
        +SetPaused(paused)
    }
    class UnitViewsController {
        +IReadOnlyList~UnitView~ PlayerViews
        +IReadOnlyList~UnitView~ EnemyViews
        +UnitView CopyView
    }
    class UnitView {
        -PopupLabel[] popups
        +UnitAnimation Animation
        +bool IsFinished
        +Initialize(id, name, class, team, color, art, unitHeight, hp, atk)
        +SetStats(hp, atk)
        +SetPreview(alpha)
        +ShowPopup(text, color, duration)
        +Tick(deltaTime)
    }
    class UnitAnimation {
        +MoveTo / SetPosition / PlayLunge / PlayFlash
        +PlayPulse / PlayDeath
        +SetLifted / SetPreview / SetSelected
        +Tick(deltaTime)
    }
    class PopupLabel {
        +Show(text, color, duration)
        +Tick(deltaTime)
    }
    class AnimationTimer {
        <<internal struct>>
    }
    class OrthographicWidthFitter {
        +float LeftInset
        +SetLeftInset(fraction)
    }

    BattleController --> BattleBoard
    BattleController --> BattleHud
    BattleController --> LineupDragInput
    BattleController *-- Lineups
    BattleController *-- BattleState
    LineupDragInput --> BattleBoard
    LineupDragInput --> LineupChangeApplier
    LineupDragInput --> InventorySidebar
    LineupDragInput --> UnitSelectionInput
    ExpeditionController --> BattleController
    ExpeditionController --> MapController
    ExpeditionController --> ExpeditionPopupsController
    MapController *-- MapNodeView
    BattleController --> LineupChangeApplier
    LineupChangeApplier --> BattleBoard
    LineupChangeApplier --> InventorySidebar
    InventorySidebar *-- CharacterCard
    InventorySidebar --> OrthographicWidthFitter
    BattleBoard *-- UnitViewsController
    UnitViewsController o-- UnitView : created once from the prefab, fixed
    UnitView o-- PopupLabel : pre-placed, reused
    UnitView --> UnitAnimation
    UnitAnimation *-- AnimationTimer
    UnitAnimation *-- UnitClashAnimation
    UnitAnimation *-- UnitDragSwayAnimation
    UnitAnimation *-- UnitSelectedAnimation
    PopupLabel *-- AnimationTimer
```

- **Loading:** `BattleController` reads every `.json` in `Resources/Data/Characters` on each start, sorted by name, and hands the text to the Data layer. Data and setup errors go to the error label and the console.
- **Playback clock:** `BattleBoard` advances `stepsPerSecond` steps per second. Playback and the unit animation ticks are UniTask methods (`PlayAsync`, `AnimateAsync`) with a `CancellationToken`, cancelled on stop, on a new setup or play, and on destroy; the board has no `Update`. The Inspector slider is limited to a valid range. Each step's commands go through a `switch` on the command type. Animation durations scale with the step length (capped at 0.6 s). A step starts only once the effects of the last one are done (`BattleFeedbackController.IsBusy`). Pause only stops the board from starting the next step: whatever the current step started (a clash, a lunge, a popup) plays to its end, then the battle waits until Pause is pressed again. The board's DOTween tweens (clash, lunges, deaths, popups, ability windows) run on DOTween's normal update and each one targets the class that started it (`SetTarget`), so `DOTween.Kill(owner)` drops them when a battle stops. The killing-blow freeze (`FreezeFrameOnImpact`) holds them, and every delayed call, through `Time.timeScale`; it is separate from Pause.
- **No create or destroy during a battle:**
  - The scene holds no unit views. `BattleBoard` holds the `UnitView` prefab, and `BattleController` calls `CreateViews()` once in its `Start`, before the first setup (`ExpeditionController` runs later, see its execution order). `UnitViewsController` then creates one view per anchor on each side plus one more (the setup drag copy, `CopyView`), all disabled, and never creates another, not on Start, Restart or Continue. Showing a unit is one path in the board: hide every view, then fill the view of the unit's team with the unit's slot number (`PlayerViews[slot]`, `EnemyViews[slot]`). The setup and the battle start both use it, so the battle start redraws the setup as it stands. Views a lineup does not use stay disabled.
  - During a battle a unit's view is found by unit id, not by slot, because deaths move units to other slots. A view is hidden (disabled) once its death animation and popups finish.
  - Each unit view has pre-placed popup labels that take turns, so a burst of hits overwrites the oldest.
- **Slots:** each team has an array of position anchors on `BattleBoard` (`playerAnchors`, `enemyAnchors`, under the `Layout` header). Slot *n* is at `anchors[n].position`, so the layout can be any shape. Gizmos draw a marker at each anchor. The anchor count is the team size: it is the limit passed to `BattleSimulator.Run` for that team, the size of a rolled random team and the number of unit views created. A lineup with more characters than its team has anchors is reported by the simulation (for example `Player team has 4 characters but the limit is 3.`), and an empty anchor by `BattleBoard.ValidateLayout`; either way `BattleController` stays in setup and logs an error. The board also refuses (and logs) a unit or copy for a slot with no anchor.
- **Scene objects:**
  - `BattleSystem` holds `BattleController`, `ExpeditionController` (starting list, map file, `skipMap`, references to `MapController` and `ExpeditionPopupsController`) and `LineupChangeApplier`.
  - `MapOverlay` (instance of `Prefabs/Map/MapOverlay.prefab`) holds `MapController`, the node and line containers, on its own canvas.
  - `ExpeditionPopups` (instance of `Prefabs/ExpeditionPopups.prefab`) holds `ExpeditionPopupsController`, the dimmer and the reward and run-end panels, on its own canvas that sorts above the map overlay and the HUD.
  - On the HUD canvas: `InventorySidebar` (panel with a scroll view of cards, plus the hide/show button). `CharacterCard.prefab` is the card. The Defeated run end is a popup on `ExpeditionPopups`; the HUD has no restart button.
  - `Board` holds `BattleBoard`, the `PositionAnchors` object (`Player` and `Enemy`, each with `Slot0` to `Slot2`) and the empty `UnitViews` object where the board parents the views it creates.
  - The orthographic camera has the width fitter.
  - `DebugUI` holds `BattleHud` (the Start, Pause and speed controls and the result and error labels), which `BattleController` listens to.
- **Lineups:** the player lineup is the `Expedition`'s saved lineup, loaded into `Lineups` as owned entries at every setup (`Lineups` is a working copy; every setup edit is written back). The enemy ids come from the caller of `EnterSetup` (a map node's `enemyLineup`); an unknown id fails the usual unknown-id check. An empty list means a random team with one character per enemy anchor, **rolled again at every new setup** (with the `Lineups` class's own random; the simulation has no randomness). Only `skipMap` mode passes an empty list. A lineup that is already loaded keeps its arranged order until the next setup (`Lineups.Reset`). An empty player lineup is allowed in setup; Start stays clickable, and clicking it with an empty lineup shows `Player team has no characters.` without starting. The message clears on the next setup edit or when a battle starts.
- **Expedition and bench:**
  - `Expedition` (Data, no Unity) is the saved player state: a saved lineup of `OwnedCharacter` entries (instance id + character id) and a `Roster` (the bench, sorted by character id then instance id, plus the instance id counter). Duplicates are allowed, so edits always identify entries by instance id. `Win(ids)` adds new instances to the bench, `Lose()` empties the lineup (a draw changes nothing), and `IsOver` means the lineup and the bench are both empty.
  - `ExpeditionController` (the run manager, see 6.2) holds the instance. With no saved characters it creates it from its starting list (all owned; as many as the player has anchors are drawn at random into the lineup, the rest go on the bench); otherwise it restores it from `Characters.json`. It also maps a battle result to Win or Lose (a draw changes nothing) and reloads the scene on Restart.
  - A battle changes the expedition only when playback reaches the result (`BattleEnded`): `BattleController` raises `BattleFinished` with the result and the battle's enemy lineup, and `ExpeditionController` applies it. Restarting mid-battle changes nothing. After a loss that leaves the lineup and bench empty, the Defeated run-end popup shows with a Restart button.
  - `LineupChangeApplier` applies one setup edit (reorder, replace, bench, append) to `Lineups`, the roster, the board and the sidebar, then writes the lineup back to the expedition and raises `Changed` (the controller clears the error label).
  - `InventorySidebar` (uGUI, left edge) shows the bench as `CharacterCard`s in a scroll view, with a hide/show button. In setup it tells `OrthographicWidthFitter` to leave room on the left (the camera viewport animates into the area right of it and the board is refitted); hidden or during a battle the camera uses the full width. A vertical drag on a card scrolls the list; a sideways drag starts a card drag.
- **Setup phase:**
  - Every time `EnterSetup` is called (by the run manager) the controller reloads and validates the data and lineups, then checks each lineup with `BattleSimulator.ValidateLineup` (no battle is simulated), builds the starting units with `BattleSimulator.BuildStartingUnits` (the same call `Run` uses, with the same unit ids) and passes them to `BattleBoard.ShowSetup`. Starting a battle takes the same load and lineups, then simulates, and any failure shows the error and returns to setup. The board shows both lineups at their slots (the starting units) and runs animations even if a battle was paused. Pause has no effect in setup; the pause button is not interactable.
  - Start disables the arranger (which cancels any drag), simulates with the current player order and plays the script. The battle-start command does not create or animate anything: each unit is matched by team and slot to the setup view already standing there, which takes the unit id and stats (a mismatch is logged as an error). The controller keeps one `BattleState` (Setup, Running, Ended) and tells `BattleHud` to show it. The Start button reads "Start" in setup and "Restart" while a battle runs. When the battle ends the board stays on the final state with the result showing, the pause button is not interactable and the button reads "Continue"; pressing it raises `ContinueClicked`, and the run manager decides what comes next (the map, the victory panel, or in `skipMap` mode a new setup). Nothing returns to setup automatically.
- **`LineupDragInput`:** sits on `PlayerDropArea`, a `BoxCollider2D` over the player's half. It is the single owner of every setup drag. It receives EventSystem drag events for units (a `Physics2DRaycaster` on the camera; mouse and touch, one pointer at a time), and sidebar cards forward theirs to it. It is enabled only during setup. It keeps only the drag flow; three helpers do the rest: `PointerSlotFinder` (which unit or slot is under the pointer, shared with `UnitSelectionInput`), `LineupDragPreview` (the copy, the sliding units and the ghost card) and `CardDragVisual` (what follows the pointer in a card drag).
  - The unit nearest the press, by 2D distance (within half the smallest distance between neighbouring player anchors), is lifted: enlarged, drawn on top via the `SortingGroup` on `UnitView`, held `liftOffset` above the pointer.
  - A semi-transparent copy (`BattleBoard.ShowCopy`, the `CopyView`) marks the target slot, the nearest occupied slot with hysteresis (`hysteresisMargin`). The units in between slide to make room.
  - Unit to another slot: reorders (insert and shift) through `LineupChangeApplier.Reorder`, which updates the lineup and calls `BattleBoard.ReorderPlayerSetup`. Unit to the sidebar: benches it (`LineupChangeApplier.Bench`); the preview shows a transparent card at its sorted place in the list and the units behind it slide forward. Card to a slot: replaces (`LineupChangeApplier.Replace`); the preview shows the incoming character as the copy, the displaced unit is hidden (`BattleBoard.PreviewHidden`) while the card hovers its slot and reappears if the target changes or the drag is cancelled, and a transparent card marks where it lands on the bench. Card past the last unit (while under capacity): appends. Dropping elsewhere, or an interrupted drag, snaps everything back and removes the previews. Enemy units are not draggable.
  - Card drag (`CardDragVisual`): inside the sidebar a lifted copy of the card follows the pointer (`BeginProxy`); the list is never reordered, and dropping there changes nothing. Once the pointer leaves the sidebar the copy is replaced by the character (`BattleBoard.ShowLifted`, the `LiftView`), lifted and swaying like a dragged unit, kept right of the sidebar edge (`sidebarEdgeMargin`). Sideways drags pick a card up; vertical ones scroll the list.
- **`UnitSelectionInput`:** a separate component on `PlayerDropArea`, turned on and off by `LineupDragInput` with the setup. A press and release without a drag on any setup unit, player or enemy, selects it (`UnitAnimation.SetSelected`: a scale and wobble spring to the selected scale) and opens its ability window with the unit's own ability descriptions (`UnitView.AbilityDescriptions`), held until closed (`UnitView.ShowAbilities` / `HideAbilities`). A press anywhere else, or on the UI, closes it; so does clicking it again or starting a drag. Presses come from the project-wide input actions (`InputSystem_Actions`: `UI/Click` for press and release, `UI/Point` for the position); it only subscribes, defines no input of its own and has no `Update`, so enemy units need no collider.
  - Once on enable it scales `EventSystem.pixelDragThreshold` by `Screen.dpi / 160`.
- **Editing:** the starting characters, the map file and `skipMap` are Inspector fields on `ExpeditionController`; the node visuals are on `MapController`; lift and hysteresis tuning is on `LineupDragInput`. Playback speed is on `BattleBoard`.

### 6.1 Sprite as data and the unit prefab layout

**Sprite as data.** `CharacterArtCatalog` (a ScriptableObject at `Art/CharacterArtCatalog.asset`) maps a character, by a reference to its JSON file, to a sprite plus fit settings. Lookup is by the referenced file name (the id), ignoring case, and the reference follows the file when it is renamed. auto fit on or off, a scale and an offset. It also holds the standard `unitHeight`. `BattleBoard` holds the catalog. When it fills a view it looks up the entry for the command's `CharacterId` and passes it to `UnitView.Initialize` with the team. No catalog, no entry, or no sprite means the tinted placeholder square, so the game stays playable with missing art.

`UnitView` works like a form (labels, stats, sprite and fit, popups); `UnitAnimation` on `Visual` owns everything that moves or recolours the unit. Every fill resets everything of the previous unit (the views are reused):
- **With a sprite:** it goes on `Body`, fitted to `unitHeight` (when auto fit is on), times the entry's scale. `Body` sits at the bottom centre of the unit frame plus the entry's offset, so sprites should have their pivot at the bottom centre. Body is not tinted (colour white) and is flipped for enemies, so sprites are drawn facing right.
- **Without a sprite:** the placeholder sprite, position, scale and tint of the prefab, no flip.
- Name and class labels use the team colour in both cases. The team colours are constants in `TeamColors` (`PLAYER`, `ENEMY`, `Get(team)`), the one place any Presentation code reads them from. Hit flash, death fade and the drag copy's transparency act on `Body` as before.

**Unit prefab layout** (who owns what):

| Object | Owner | Notes |
|---|---|---|
| `UnitView` (root) | code | `UnitView` and `SortingGroup` |
| `Visual` | code | Holds `UnitAnimation`: the code animations (slide, lunge, pop-in, pulse, death shrink, drag lift, select spring, copy transparency). The lunge, the drag sway and the select spring are parts of their own (`UnitClashAnimation`, `UnitDragSwayAnimation`, `UnitSelectedAnimation`); the sway and select settings show nested under `UnitAnimation` in the prefab. Artists never change its transform. |
| `GFX` | **art** | Root of everything a unit looks like. Code never writes it, so artists may move, scale or add to it (shadow, background, frame, Animator). Currently only `Body`. |
| `Body` | code for its sprite, colour, flip and transform | Artists may change its material and sorting order only. |
| Name, class, HP, ATK labels and popups | code | Code-owned UI, outside `GFX`. Big art may overlap them. |
| `AbilityWindow` | code | The unit's ability window (`UnitAbilityWindow`): a world-space canvas under the root, so it does not sway with `Visual`, placed above the unit. Its own `SortingGroup` sorts at the root (`sortAtRoot`), so it draws above every unit. When it opens it is pushed back inside the camera's view. It also holds the reading time the fight waits per word. Inactive until shown. |

`UnitView` points at `UnitAnimation` and `Body`; `UnitAnimation` points at the root `SortingGroup` and `Body`. Flip is on `Body` only, so asymmetric decoration in `GFX` does not mirror for enemies.

### 6.2 Map and run

The run is map → battle → map, repeated. It ends in one of two ways:

- **Success:** the player beats a Boss node, or clicks an Extraction node. Both behave the same: the player keeps everything gained, the map progress is deleted, the characters are kept, and the run-end popup (Extracted or BossDefeated) shows with a Restart button.
- **Failure:** every character is lost (`Expedition.IsOver`). Both saves are deleted and the Defeated run-end popup shows with Restart.

A win on any other node clears it and makes it the player's position, so its next nodes become available. A draw, or a loss that leaves characters on the bench, goes back to the map with nothing cleared.

**Who controls what**

- `ExpeditionController` is the run manager and the only class that connects the map to the battle. It owns the `Expedition`, the `MapRun` and the two saves, loads and validates the map (the enemy limit is the map's own `maxEnemies`; the character repository comes from `BattleController.LoadCharacters()`), listens to `MapController.NodeClicked`, to `ExpeditionPopupsController.ContinueClicked` and `RestartClicked` and to `BattleController.BattleFinished` and `ContinueClicked`, and is the only class that changes the expedition and the run after a battle. It owns the save paths (`Application.persistentDataPath/Characters.json` and `MapProgress.json`), because Presentation is the only layer that may use Unity, and hands each to its accessor, the only class that touches that file.
- `BattleController` is standalone: it knows neither the map nor the run manager. `Initialize()` creates the unit views and must run once before anything else (`EnterSetup` and `StartBattle` throw otherwise); the run manager calls it first in its `Start`. `EnterSetup(expedition, enemyLineup)` takes the node's `MapEnemyDefinition` list (an empty list rolls a random team) and starts a battle setup; the events `BattleFinished(result, enemyIds)` and `ContinueClicked` report back. Each enemy gets its own bonus stats on top of its character stats (`BattleSimulator` takes them as the optional `enemyBonuses`).
- `MapController` only displays: `Build(map)` creates the node views and lines, `Show(run)` shows the map (nodes, lines, states) and `Hide` hides it. It raises `NodeClicked` and holds no rules, no saving and no popups.
- `ExpeditionPopupsController` only displays the popups: `ShowReward(ids)`, `ShowRunEnd(RunEnd)` and `Hide`, and raises `ContinueClicked` (reward) and `RestartClicked` (run end). The three run-end messages (`RunEnd` enum in `Presentation/Enums/RunEndEnum.cs`: Extracted, BossDefeated, Defeated) are serialized text fields on `ExpeditionPopups.prefab`, so a designer edits them there. It knows nothing of the map or the battle. Its canvas sorts above the map overlay and the battle HUD, with a click-blocking dimmer, so nothing under a popup can be used while it is open. The run manager hides it when the map shows and when a run restarts. The map is laid out for landscape on the 1920x1080 Canvas Scaler (match 0.5), which keeps it on screen from 4:3 to 21:9, so there is no extra fitting code.
- **After a battle:** a win on a normal node shows the reward popup ("Recruited: ...") over the battle at once; its Continue is the only way back to the map (the popup `ContinueClicked` and the HUD `ContinueClicked` both end in the run manager's `ReturnToMap`, which stops the battle and shows the map). A Boss win shows the run-end popup over the battle instead, with Restart. A loss that empties the lineup and the bench shows the Defeated run-end popup with Restart. A draw, or a loss that leaves characters on the bench, shows only the HUD result and its Continue. Extraction shows the run-end popup over the map.
- **Saves:** two files, so the characters outlive the map (see `SavedCharacters` and `MapRun` below).

| Moment | `Characters.json` | `MapProgress.json` |
|---|---|---|
| Start, characters saved | loaded; deleted if both lineup and bench are empty | loaded and used only when it matches the map (else deleted); otherwise a fresh `MapRun` at Start |
| Start, no saved characters | new expedition from the starting list (not written yet) | not read: a fresh run |
| After a battle (win, draw, or loss that leaves characters) | written | written |
| Defeat (lineup and bench empty) | deleted | deleted |
| Boss win, Extraction | written (kept for the next map) | deleted |
| Restart | deleted | deleted |
| `skipMap` | not touched | not touched |

- **Orientation:** the game is landscape only (`PlayerSettings`: AutoRotation with LandscapeLeft and LandscapeRight allowed).

**`SavedCharacters`** (Data, no Unity, data only) is the lineup and bench character ids, in arranged order. It is also the shape of `Characters.json`. `From(expedition)` captures it; the run manager restores it with `Expedition.Restore`. It is kept across maps and runs, so a Boss win or Extraction keeps what the player gained for the next map. **`SavedCharactersAccessor`** owns the file with `Save`, `TryLoad(out characters)` and `Delete()`; a missing, unreadable or incomplete (null `lineup` or `bench`) file counts as no saved characters.

**`MapRun`** (Data, no Unity, data only) is where the player stands on one map: `mapId`, the current node id and the cleared node ids. It is also the shape of `MapProgress.json`, but it never touches the disk. `GetState(map, nodeId)` gives Current (the position), Cleared, Available (listed in the current node's `nextNodeIds`) or Locked. `Start(map)` puts the run on the Start node, which counts as cleared. `Clear(nodeId)` marks a node cleared and moves the position to it. `Matches(map)` checks the saved map id and nodes against the map.

**`MapRunAccessor`** (Data, no Unity) owns the progress file, like a repository between the run manager and the disk. It is a plain class created with the file path, with `Save(run)`, `TryLoad(out run)` and `Delete()`. `TryLoad` treats a missing, unreadable or incomplete file (null `mapId`, `currentNodeId` or `clearedNodeIds`) as no progress to resume. Progress is used only when characters were loaded from `Characters.json`; progress for another map, or naming a node the map does not have, is deleted and the run starts fresh.

**Node types**

| Type | Rules |
|---|---|
| Start | The player's entry point and a visual marker. It never has a battle and is never clickable. On a fresh run it is Current and its next nodes are Available. No enemies |
| Battle, HardBattle, Boss | Click starts the battle setup with the node's `enemyLineup` (each enemy with its own bonuses). A Boss win ends the run with success |
| Extraction | Click ends the run with success at once. It never starts a battle. No enemies |

**Map JSON** (`Resources/Data/Maps/<id>.json`, the id is the file name): `displayName`, `maxEnemies` (optional, default 3: the most enemies a node may have) and `nodes`; each node has `id`, `type`, `x`, `y` (position on the map canvas), `nextNodeIds`, and for combat nodes `enemyLineup`: a list of enemies, each `character` plus optional `bonusAtk` and `bonusHp` (`MapEnemyDefinition`; default 0, left out when written). `MapLoader` parses it with plain unknown-field messages; `MapValidator` checks the rules, and each message names its field (`nodes[2].enemyLineup: ...`). `MapWriter` writes a `MapDefinition` back as JSON (indented, fixed field order, empty lists and zero bonuses left out):

- `displayName` and `nodes` are not empty (`'displayName' must not be empty.`, `'nodes' must not be empty.`), `maxEnemies` is at least 1 (`'maxEnemies' must be at least 1.`), node ids are not empty and unique (`nodes[1].id: duplicate node id 'x'.`).
- Exactly one node has type Start (`nodes: the map must have exactly one node of type 'Start' (found 0).`).
- Links point to existing nodes and not to the node itself (`nodes[0].nextNodeIds[0]: target node 'x' was not found in nodes.`, `nodes[0].nextNodeIds[0]: node 'a' cannot link to itself.`).
- Battle, HardBattle and Boss have 1 to `maxEnemies` enemies (`nodes[1].enemyLineup: enemy lineup has 4 characters, but the limit is 3.`), all known characters (`nodes[1].enemyLineup[0].character: unknown character id 'x'.`). The limit is the map's own `maxEnemies`, not the board's anchor count.
- Start and Extraction have no enemies (`nodes[0].enemyLineup: node of type 'Start' must have no enemies.`).
- A Boss or Extraction node is reachable from the Start node (`nodes: no Boss or Extraction node is reachable from the Start node 'x' (unreachable boss).`).

**Node prefab layout.** `MapNodeView.prefab` is the base shell (button, canvas group, badges for Current and Cleared, the Available highlight, a `GFX` container that holds the `PlayerVisual` prefab instance, and the state overlays: the cleared check, the Available glow that pulses, and the locked dimming). Each node type has its own prefab variant of it in `Prefabs/Map/` (`StartMapNodeView`, `BattleMapNodeView`, `HardBattleMapNodeView`, `BossMapNodeView`, `ExtractionMapNodeView`), which adds only that type's look prefab (`StartVisual` and so on) under `GFX`. `MapNodeView` has serialized `typeVisual` and `playerVisual` references set in the prefabs and only toggles them: the type look shows, and the player look shows instead while the node is Current, with a short pop-in when it becomes Current after a win. Nothing is created or destroyed at runtime. `MapController` has one list of `{ type, MapNodeView prefab }` entries on `MapOverlay.prefab` and `Build` instantiates the variant for each node once; a type with no entry logs an error. The pop-in and the glow pulse are UniTask methods with a `CancellationToken` (cancelled when the state changes and when the node is destroyed), not an `Update` loop. There is no hover: press feedback is the Button's own color transition, so touch screens get the same pulse, glow and press feedback. `MapConnectionLine` stretches a line between two anchors and takes a state from `MapController.Show`: Highlighted when it leads from the player's node to a node the player can pick next, Traveled when the player has visited both ends, Locked otherwise (asked of the `MapRun` directly). Placeholder sprites are in `Art/Map/`.

**`skipMap`** (Inspector toggle on `ExpeditionController`, a debug option): the map is hidden and battles loop against a random enemy team, rolled again at every setup. Continue goes straight back to setup. Neither save is read or written. Use it to work on the battle without the map.

---

## 7. The Character Editor

`DesertFighters → Character Editor` (assembly `DesertFighters.Editor`, `Scripts/Editor/`) is for designers who work without touching JSON.

- **List and form:** every file in `Resources/Data/Characters` with search, New and Delete. The form has the name (file name, checked as typed: not empty, legal in a file name, no duplicate ignoring case), display name, class, HP, ATK, abilities (add, remove, reorder) and art. Dropdowns come from the enums, so a new trigger, target or effect type appears by itself. The form repeats one validator rule: which fields apply (a Heal shows "HP heal" and no ATK field; its atk stays 0).
- **Editing and writer:** the window edits a `CharacterDefinition` parsed from the file (`CharacterLoader.TryParse`, which also opens a file that is invalid but readable), and `CharacterWriter` turns it into JSON in the shape the loader reads (indented, fixed field order, default and unused fields left out). Saving an existing file reformats it. `CharacterForm` draws the form (fields, ability rows, art fields, preview) and never touches files.
- **Dirty:** the window keeps this as a field, recomputed on a form change and on load, new, save, revert and clear. The character counts as changed when the name box differs from the file name, the JSON the form would write differs from the saved JSON, or the art differs from the saved art. A new character has no saved JSON, so it already counts as changed.
- **Validation:** there are no extra rules. The window checks only the open character, through `CharacterLoader.ValidateJson` (the same parse and validator as `Load`, without the duplicate-name check, which the name box covers), and shows the messages without a file name. Other files are not checked in the tool and give no warnings; the game reports them at Play, with the file name. Save is disabled while the draft has errors. A file with an unknown field fails to open in the form and shows its error.
- **Leaving with errors:** switching character, New or closing the window with unsaved changes and no errors asks Save / Discard / Cancel. With errors there is no Save: the dialog offers Keep editing or Discard changes (Discard restores the last saved file, or drops a new character). Play with errors in the draft offers to play the last saved version or cancel. Closing the window uses Unity's own unsaved-changes dialog; its message says when the draft has errors, and Save there does not save an invalid file. A file that was already invalid on disk and opened without changes is not dirty, so leaving is allowed.
- **Art:** sprite, auto fit, scale and offset, with a preview on a standard-height frame facing right and left. Save writes the JSON and then links the catalog entry to the imported JSON asset; a character without a sprite has no entry. A catalog entry whose character file is missing is shown as a warning.
- **Rename** goes through the AssetDatabase (keeps the `.meta` GUID; all checks run first and files are only touched at the end; a change of case only is done in two steps for Windows, and a failed second step is undone). No other file changes. The catalog entry and the starting list on `ExpeditionController` refer to the file itself, so they follow the rename with no update, and the tool never touches or checks the scene.
- **Delete** asks for confirmation, removes the catalog entry and then the file, and keeps the sprite. Lineups are not checked; a lineup that held the file shows Missing and setup reports an empty slot.
- **Lineups:** the expedition's starting list takes character JSON files by drag and drop or the object picker. `ExpeditionControllerEditor` shows a hint under an empty list and a warning for an entry that is not a file in `Resources/Data/Characters`.
- **Play** opens `GameplayScene` if needed (asking to save first) and enters Play Mode.

| File (`Scripts/Editor/`) | Purpose |
|---|---|
| `CharacterEditorWindow.cs` | The window: list, selection, dirty, save, rename, delete, play |
| `CharacterForm.cs` | Draws the form and the art preview |
| `CharacterStore.cs` | Files on disk, name checks, validating the edited character |
| `CharacterArtStore.cs` | Catalog entries through serialized properties |
| `ExpeditionControllerEditor.cs` | Empty-list hint and the warning for non-character entries (starting list) |

---

## 8. The Map Editor

`DesertFighters → Map Editor` (assembly `DesertFighters.Editor`, `Scripts/Editor/`) edits map JSON files without touching JSON. It works like the Character Editor (draft, dirty, validate, save, rename, delete) and never touches the scene except for Play.

- **Window layout:** the map list on the left (with New and a `*` for unsaved), the canvas in the center, and the map pane on the right: the map's file name, `displayName` and `maxEnemies`, the device dropdown and the validation messages. The toolbar has Save, Revert, Delete and Play.
- **Draft and writer:** the window edits a `MapDefinition` parsed from the file (`MapLoader.TryParse`) and `MapWriter` turns it into JSON. It is dirty when the written JSON differs from the saved JSON or the name differs from the file name.
- **Validation:** `MapStore.Validate` runs the same `MapValidator` as the game, against the character files on disk (messages without a file name). Nodes with errors, or outside the safe area, get a marker on the canvas. Save is disabled while the draft has errors; leaving with unsaved changes asks Save / Discard / Cancel, and Ctrl+S saves.
- **Canvas** (`MapCanvas`): canvas units equal the JSON `x` and `y`, (0,0) at the center and y up. Each node is drawn as a diamond (ring, outline, fill, icon) using the colors, icon sprite and visible size of its type's `MapNodeView` prefab variant. `MapStore` reads them from the prefabs and the overlay's Canvas Scaler once per editor session (without instantiating anything), so the editor shows what the game shows. Nodes drag; links are drawn as lines with arrows.
- **Node editing:** right-click a node → Edit node opens `MapNodePopup`, a small window next to the node that draws `MapNodeForm` (id, type, position, enemy lineup with base + bonus = total stats per enemy). Renaming a node id updates the links that pointed to it. The map fields use the same form in the right pane.
- **Right-click menus:** on empty canvas, Add node of a type; on a node, Edit node, Copy, Delete (also removes the links to it), Create next node (a new node of a type, placed to the right and linked) and Select next node (toggles a link to an existing node; the node's ancestors and Start are not offered, so a link cannot make a cycle).
- **Devices and placement** (`MapDevices`, pure math): a device dropdown (Tablet, Old phone (2018-), Modern phone (2018+)) draws that device's frame on the canvas, from its aspect ratio, its notch and the overlay's Canvas Scaler. The safe area is what every device shows once the notch strips are removed, minus half the largest node; node positions (drag, paste, new nodes) are clamped to it, and a node already outside it is marked. Adding a device is one row in `MapDevices.ALL`. The chosen device is remembered in `EditorPrefs`.
- **Shortcuts:** Ctrl+S saves (also inside the node popup); Ctrl+C and Ctrl+V copy and paste the selected node (type and enemy lineup with bonuses, no links, offset so copies do not stack); Delete removes it.
- **Play** (after the usual unsaved-changes checks) asks for confirmation, sets `mapFile` on the scene's `ExpeditionController` to the map and saves the scene, deletes `MapProgress.json` so the run starts at the Start node (`Characters.json` is kept), and enters Play Mode.

| File (`Scripts/Editor/`) | Purpose |
|---|---|
| `MapEditorWindow.cs` | The window: list, selection, dirty, save, rename, delete, Play, shortcuts |
| `MapCanvas.cs` | Draws the map, selection, drag, context menus, copy/paste, device frame |
| `MapNodeForm.cs` | Draws the map fields and the node fields (enemy lineup) |
| `MapNodePopup.cs` | The popup window that edits one node |
| `MapStore.cs` | Files on disk, name checks, validation, node looks and canvas scaler read from the prefabs |
| `MapDevices.cs` | Device list, visible area, safe area, clamping |

---

## 9. Folder map

```text
Assets/
├─ _Project/
│  ├─ Art/                                 Square.png (placeholder), CharacterArtCatalog.asset, Characters/ (sprites)
│  ├─ Prefabs/                             UnitView.prefab (gray-box unit), CharacterCard.prefab (sidebar card), ExpeditionPopups.prefab (reward and run-end popups), Map/ (MapOverlay, MapNodeView, MapConnectionLine, one visual per node type)
│  ├─ Resources/Data/Characters/*.json     character data (edit these)
│  ├─ Resources/Data/Maps/*.json           map data (nodes, links, enemies)
│  ├─ Scripts/                             one folder per assembly; feature subfolders (e.g. Map/) and an Enums/ subfolder allowed
│  │  ├─ Data/                             validators, enum converter, link.xml
│  │  │  ├─ Entities/                      data classes: definitions, expedition, roster, owned character, SavedCharacters
│  │  │  │  └─ Map/                         map definition, node definition, enemy definition (MapEnemyDefinition), progress (MapRun)
│  │  │  ├─ Accessors/                     loading, parsing, writing, saving: character loader, writer, repository, SavedCharactersAccessor
│  │  │  │  └─ Map/                         map loader, map writer, progress file (MapRunAccessor)
│  │  │  └─ Enums/                         TriggerType, TargetType, EffectType, CharacterClass, MapNodeType, MapNodeState
│  │  ├─ Editor/                           Character Editor and Map Editor windows, stores, canvas, popup, devices, drawers (Editor only)
│  │  └─ BattleLogic/
│  │     ├─ Simulation/                    simulator, team, unit, commands, ability resolver, target selector
│  │     │  └─ Enums/                      TeamTypeEnum, BattleResult
│  │     └─ Presentation/                  battle controller, expedition controller (run manager), expedition popups controller, setup changes, sidebar, card, HUD, lineups, board (+ playback), unit view, unit animation, unit views controller, art catalog, popup, timer, camera fitter
│  │        └─ Map/                          map controller, map node view, map connection line
│  └─ Tests/EditMode/                      data and simulation tests + TestBattle helpers
└─ Scenes/GameplayScene.unity
```

---

## 10. How to extend

| I want to… | Do this |
|---|---|
| Add a character | Use `DesertFighters → Character Editor` (New), or add a JSON file in `Resources/Data/Characters/` (its file name is its id). It can appear in the next enemy roll; to own it, add it to the starting list on `ExpeditionController`. |
| Give a character art | Put the sprite (pivot bottom centre) in `Art/Characters/` and pick it in the Character Editor. It is stored in `CharacterArtCatalog.asset`. |
| Change a stat or ability | Edit the character's JSON |
| Add a new target type | Add the enum value and a `case` in `TargetSelector.Select` |
| Add a new effect type | Add the enum value and a `case` in `AbilityResolver.Resolve` |
| Change who attacks or the damage formula | Edit `RunAttackExchange` in `BattleSimulator` |
| Change trigger ordering | Edit `TriggerRank` / `CompareTriggers` in `BattleSimulator` (death timing: `RemoveFinishedDying`) |
| Add a new command | Add the class in `BattleCommands.cs`, record it from the simulator, and handle it in `BattleBoard`'s command `switch` |
| Add a map or change one | Use `DesertFighters → Map Editor`, or edit or add a JSON file in `Resources/Data/Maps/` (the file name is the map id) and assign it to `ExpeditionController` (the Map Editor's Play does this). Errors are logged at start; see 6.2 for the rules. |
| Give a node type another look | Change its entry in the node visuals list on `MapController` (type to prefab) |
| Allow bigger teams | Add anchors to the team on `BattleBoard`; the team size and the unit views follow the anchor count |
| Replay a battle exactly | Run it again with the same lineups; the simulation has no randomness |
| Change the layout | Move the slot anchors under `PositionAnchors` in the scene (add anchors to allow bigger teams) |
