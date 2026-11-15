# Map Configuration Tool Plan

## 1. Overview

Authoring tool for creating and editing branching DAG maps directly inside Unity on a Canvas (in `WIP.unity` or Prefab Mode on `MapOverlay.prefab`) without entering Play Mode. Exports to `Assets/_Project/Resources/Data/Maps/<MapId>.json`.

---

## 2. Component Structure

- **`MapConnectionLine.cs`** (`BattleLogic/Presentation/Map/`):
  Rotated uGUI `Image` connecting two `RectTransform` node anchors.
- **`MapNodeView.cs` & `MapNodeView.prefab`** (`BattleLogic/Presentation/Map/`):
  Code-owned shell holding persistent `RectTransform`, line anchors (`lineAnchor`), connections, button, and child `gfxContainer`.
  Exposes `ApplyVisual(GameObject visualPrefab)` to mount visual prefabs under `gfxContainer`.
- **Visual GFX Prefabs** (Art-owned, under `_Project/Prefabs/Map/`):
  `BattleVisual.prefab`, `HardBattleVisual.prefab`, `BossVisual.prefab`, `ExtractionVisual.prefab`. Instantiated under `gfxContainer`. Tech artists can freely skin, re-rig, or animate these prefabs.
- **`MapAuthoringTool.cs`** (`BattleLogic/Presentation/`):
  Root canvas manager holding node containers, line containers, map metadata, and serialized references to the 4 visual prefabs (`battleVisualPrefab`, `hardBattleVisualPrefab`, `bossVisualPrefab`, `extractionVisualPrefab`).
- **`MapAuthoringToolEditor.cs`** (`Scripts/Editor/`):
  Custom Inspector in `DesertFighters.Editor`. Implements authoring workflows (`+ Add Node`, `Rebuild Lines`, `Save Map`, `Load Map`) and safely swaps Edit-mode child GFX prefabs using `PrefabUtility.InstantiatePrefab` and `Undo.DestroyObjectImmediate`.

---

## 3. Inspector Layouts & Fields

### Root Tool (`MapAuthoringTool`)
- `Map ID` (string): Output JSON filename.
- `Display Name` (string): In-game map title.
- `Visual Prefabs`: Serialized references to the 4 GFX prefabs.
- `[+ Add Node]` button:
  - Spawns `MapNodeView` shell prefab under node container at canvas center.
  - Instantiates default `BattleVisual.prefab` under `gfxContainer` using `PrefabUtility`.
  - Assigns unique default ID (e.g. `node_1`).
  - Auto-selects the new node in Hierarchy.
- `[Rebuild Lines]` button:
  - Redraws all `MapConnectionLine` instances between connected nodes.
- `[Save Map to JSON]` button:
  - Validates and saves to `Assets/_Project/Resources/Data/Maps/<MapId>.json`.
- `[Load Map from JSON]` button:
  - Reconstructs canvas nodes, connections, and enemy team assignments from selected JSON file.

### Per-Node Component (`MapNodeView`)
- `Node ID` (string): Unique identifier.
- `Node Type` (`MapNodeTypeEnum`): `Battle`, `HardBattle`, `Boss`, `Extraction`.
  - In Edit Mode, changing this dropdown triggers `MapAuthoringToolEditor` / custom inspector to safely swap the child GFX prefab under `gfxContainer` via `PrefabUtility` (leaving node references, positions, and line anchors intact).
- `Preview State` (`MapNodeStateEnum`): `Locked`, `Available`, `Current`, `Cleared`.
  - Edit-mode preview selector allowing designers and artists to inspect visual states in the Scene View (`MapNodeView.SetState`).
- `Outgoing Connections` (`List<MapNodeView>`):
  - Drag target node GameObjects directly into this list.
- `Enemy Team` (`List<TextAsset>`):
  - Drag character JSON files from `Resources/Data/Characters/` directly into this list.
- `Bonus HP` (int): Enemy HP bonus.
- `Bonus ATK` (int): Enemy ATK bonus.

---

## 4. Visual Connections (`MapConnectionLine`)

- Uses standard rotated uGUI `Image` (`Assets/_Project/Art/Square.png`).
- Anchored at source node anchor position:
  - Pivot strictly set to `(0f, 0.5f)` (left-center).
  - Position: `sourceNode.Anchor.anchoredPosition`.
  - Width (`sizeDelta.x`): Euclidean distance between source and target anchors.
  - Height (`sizeDelta.y`): Line thickness (e.g. 4px).
  - Rotation (Z): `Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg)`.

---

## 5. Save & Load Pipelines

### Save Pipeline
1. Scan all child `MapNodeView` components.
2. Convert `RectTransform.anchoredPosition` to `MapPosition (X, Y)`.
3. Resolve references to IDs:
   - Target `MapNodeView` references -> `NodeId` strings.
   - Character `TextAsset` references -> Character ID strings (`asset.name`).
   - Stat bonuses -> `StatModifierDefinition` (or null if zero).
4. Run `MapValidator.Validate()`. Report errors to Unity console if validation fails.
5. Serialize to JSON via `MapWriter` and save to `Assets/_Project/Resources/Data/Maps/<MapId>.json`.
6. Refresh AssetDatabase.

### Load Pipeline
1. Read JSON file via `MapLoader.Load()`.
2. Clear existing node views and connection lines.
3. Instantiate `MapNodeView` prefabs at saved coordinates.
4. Resolve character IDs to `TextAsset` references from `Resources/Data/Characters/`.
5. Link outgoing `MapNodeView` references by matching target IDs.
6. Rebuild connection lines.

---

## 6. Implementation Checklist

1. [ ] Implement `BattleLogic/Presentation/Map/MapConnectionLine.cs`.
2. [ ] Create placeholder visual prefabs (`BattleVisual.prefab`, `HardBattleVisual.prefab`, `BossVisual.prefab`, `ExtractionVisual.prefab`).
3. [ ] Implement `BattleLogic/Presentation/Map/MapNodeView.cs` and create `MapNodeView.prefab` (logic shell with GFX container and visual state preview).
4. [ ] Implement `BattleLogic/Presentation/MapAuthoringTool.cs` (hierarchy containers and line rebuilding).
5. [ ] Implement `Scripts/Editor/MapAuthoringToolEditor.cs` (`[+ Add Node]`, `[Rebuild Lines]`, `[Save]`, `[Load]`).
6. [ ] Create `MapOverlay.prefab` (root canvas, containers, referencing `MapNodeView.prefab`).
7. [ ] Author initial map layout matching `MapExample.png` and export `desert_outpost.json`.
