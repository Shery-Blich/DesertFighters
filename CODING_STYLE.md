# DesertFighters Coding Style & Guidelines

All agents implementing code in this repository must strictly adhere to these standards.

---

## 1. Assemblies & Architecture

- **Five Assemblies Only**:
  - `DesertFighters.Data` (pure C#, no Unity engine references)
  - `DesertFighters.Simulation` (pure C#, no Unity engine references)
  - `DesertFighters.Presentation` (MonoBehaviours, uGUI, presentation only)
  - `DesertFighters.Editor` (Editor-only tools and inspectors)
  - `DesertFighters.Tests.EditMode` (Tests for Data and Simulation)
- **Dependency Flow**: Editor → Presentation → Simulation → Data. Tests → Data + Simulation.
- **Pure C# Layers**: `Data` and `Simulation` must NEVER reference `UnityEngine`.
- **Presentation Layer**: Contains NO game logic. It only displays values carried by commands and handles UI/drag inputs.
- **Folder Structure**: Under `Assets/_Project/Scripts/`, exactly one folder per assembly (`Data/`, `BattleLogic/Simulation/`, `BattleLogic/Presentation/`, `Editor/`), each with an optional `Enums/` subfolder, and a layer folder may group a feature into its own subfolder (e.g. `Data/Entities/Map/`, `BattleLogic/Presentation/BattleScene/Map/`). No folder may hold a single script.

---

## 2. Language & Compiler Constraints

- **No C# Records or `init`-only properties**: Unity's standard BCL lacks `IsExternalInit`. Use standard classes with `{ get; set; }` or `{ get; private set; }`.
- **Prefer `sealed class`** for non-abstract classes unless inheritance is explicitly intended.

---

## 3. Formatting, Spacing & Syntax

- **Bracing**: Allman style everywhere (opening `{` on its own line).
- **Braces Required**: Always wrap blocks (e.g. `if`, `foreach`, `while`) in braces `{ }`, even for single-line statements.
- **Type Inference (`var`)**: Always use `var` on the left-hand side when the type is obvious from the right-hand side.
- **Spacing**:
  - Exactly one blank line between methods.
  - Exactly one blank line between distinct logical blocks inside a method.
  - No trailing whitespace.

---

## 4. Naming & Declaration Conventions

- **Constants**: `UPPER_SNAKE_CASE` (e.g., `MAX_TURNS`, `RESOURCES_PATH`).
- **Private Fields**: `camelCase` (e.g., `currentNodeId`, `clearedNodeIds`).
- **Public Properties**: `PascalCase` with `{ get; set; }` or `{ get; private set; }`.
- **Internal/Serialized Fields**:
  - `[SerializeField] private Type fieldName;` with `[Header("...")]` for internal inspector fields.
  - `[field: SerializeField] public Type PropName { get; private set; }` for publicly exposed inspector properties.
  - No field + pass-through getter pairs.
- **Collections**:
  - Mutable internal lists exposed externally: `private readonly List<T> items = new List<T>();` paired with `public IReadOnlyList<T> Items => items;`.
- **Function Names**: Say what the function does to what, verb first, in game words (character, slot, party, lineup, bench, sidebar). Reading the name with its parameters should explain the call without the body or a comment; a name that reads like a short sentence is fine (e.g. `SwapCharactersPosition(slots, fromSlotIndex, toSlotIndex)`).
  - When the result depends on a condition, the name says so (`GetSavedSlotsOrDefault`).
  - A gate the UI asks is named for the action it allows (`CanStartExpedition`), so more conditions can join later.
  - If a name needs "and"/"or", it does two things: split it, or name the one thing it really does.
- **Enums**:
  - Suffix file with `Enum.cs` (e.g., `MapNodeTypeEnum.cs`, `MapNodeStateEnum.cs`).
  - Exactly one enum per file, located in the assembly's `Enums/` subfolder.

---

## 5. JSON Serialization & Validation

- Use `Newtonsoft.Json`.
- Always specify property names and explicit ordering: `[JsonProperty("fieldName", Order = n, Required = ...)]`.
- Use `NamedEnumConverter` for string enum serialization.
- Implement `public bool ShouldSerialize<PropertyName>()` for optional collections/fields to keep exported JSON clean.
- **Validation Messages**: Error strings are contractually asserted by EditMode tests. Match the exact pattern: `"<file/context>: <path/field>: <error message>"`. Any validation failure must prevent data consumption.

---

## 6. Prefabs & Scene Hierarchy

- **Shell + GFX Decoupling**:
  - The root GameObject and view script (`MapNodeView`, `UnitView`) own layout, sizing, line anchors, buttons, and badges.
  - Art-owned decorative elements live inside a `GFX` child container.
  - Code must never modify transforms or hierarchy inside `GFX`.
- **UI & Input**:
  - Exclusively use Unity's New Input System UI module (`InputSystemUIInputModule`).
