using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using UnityEditor;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    /// <summary>Draws one map and handles the mouse and keys on it. Canvas units equal the JSON x and y, with (0,0) at the center and y up. It edits the map it is given and tells the window through Changed.</summary>
    internal sealed class MapCanvas
    {
        private const float SELECTION_GROW = 4f;
        private const float ID_LABEL_GAP = 2f;
        private const float MARGIN = 12f;
        private const float MIN_SCALE = 0.05f;
        private const int PASTE_OFFSET = 40;
        private const float NEXT_NODE_GAP = 40f;
        private const float ARROW_SIZE = 9f;
        private const float ERROR_MARKER_SIZE = 16f;
        private const string DEVICE_PREF_KEY = "DesertFighters.MapEditor.DeviceKey";

        private static readonly Color BACKGROUND_COLOR = new Color(0.14f, 0.14f, 0.14f);
        private static readonly Color FRAME_FILL_COLOR = new Color(0.2f, 0.2f, 0.2f);
        private static readonly Color FRAME_LINE_COLOR = new Color(0.5f, 0.5f, 0.5f);
        private static readonly Color LINK_COLOR = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color SELECTED_COLOR = new Color(1f, 0.9f, 0.2f);
        private static readonly Color ERROR_COLOR = new Color(0.9f, 0.15f, 0.15f);
        private static readonly Color OUTLINE_DARKEN = new Color(0.4f, 0.4f, 0.4f, 1f);
        private static readonly Color RING_COLOR = new Color(0.66f, 0.57f, 0.46f);
        private static readonly Color ID_BACK_COLOR = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color DIM_COLOR = new Color(0f, 0f, 0f, 0.55f);

        private static MapNodeDefinition clipboard;

        private MapDefinition map;
        private MapNodeDefinition dragged;
        private Vector2 dragOffset;
        private GUIStyle labelStyle;
        private GUIStyle idStyle;
        private Vector2 referenceResolution;
        private Vector2 frameArea;
        private Vector2 safeHalfArea;
        private string[] deviceNames;
        private int deviceIndex = -1;
        private float scale;
        private Vector2 origin;
        private Vector2 canvasPosition;

        public MapNodeDefinition Selected { get; private set; }

        public event Action Changed;

        /// <summary>Raised when the node should open its popup (the Edit node menu item or button). The rect is the node's, in the window's GUI coordinates.</summary>
        public event Action<MapNodeDefinition, Rect> NodeOpened;

        public void Select(MapNodeDefinition node)
        {
            Selected = node;
        }

        /// <summary>errorNodeIndices are the indices (in the map's node list) of the nodes that have validation errors.</summary>
        public void Draw(Rect rect, MapDefinition map, HashSet<int> errorNodeIndices)
        {
            this.map = map;
            canvasPosition = rect.position;

            if (Selected != null && !map.Nodes.Contains(Selected))
            {
                Selected = null;
            }

            referenceResolution = MapStore.ReferenceResolution();
            var match = MapStore.MatchWidthOrHeight();
            safeHalfArea = MapDevices.SafeHalfArea(referenceResolution, match, MapStore.LargestVisibleSize());
            LoadDevice();
            frameArea = MapDevices.VisibleArea(MapDevices.ALL[deviceIndex], referenceResolution, match);

            var widest = Vector2.zero;

            foreach (var device in MapDevices.ALL)
            {
                widest = Vector2.Max(widest, MapDevices.VisibleArea(device, referenceResolution, match));
            }

            scale = Mathf.Max(MIN_SCALE, Mathf.Min((rect.width - 2f * MARGIN) / widest.x, (rect.height - 2f * MARGIN) / widest.y));
            origin = rect.size * 0.5f;

            var controlId = GUIUtility.GetControlID(FocusType.Passive);
            var current = Event.current;

            GUI.BeginClip(rect);

            try
            {
                if (current.type == EventType.Repaint)
                {
                    DrawBackground(rect.size);
                    DrawLinks();
                    DrawNodes(errorNodeIndices);
                    DrawDimming(rect.size);
                }
                else
                {
                    HandleMouse(current, controlId, rect.size);
                }
            }
            finally
            {
                GUI.EndClip();
            }

            HandleCommands(current);
        }

        /// <summary>Selects the node and asks for its popup.</summary>
        public void Open(MapNodeDefinition node)
        {
            if (map == null || node == null || !map.Nodes.Contains(node))
            {
                return;
            }

            Selected = node;
            var rect = NodeRect(node);
            NodeOpened?.Invoke(node, new Rect(canvasPosition + rect.position, rect.size));
        }

        private void LoadDevice()
        {
            if (deviceIndex >= 0)
            {
                return;
            }

            deviceNames = new string[MapDevices.ALL.Length];

            for (var i = 0; i < deviceNames.Length; i++)
            {
                deviceNames[i] = MapDevices.ALL[i].Name;
            }

            deviceIndex = MapDevices.IndexOfKey(EditorPrefs.GetString(DEVICE_PREF_KEY, ""));
        }

        /// <summary>The device picker, drawn by the window in its right pane.</summary>
        public void DrawDeviceDropdown()
        {
            LoadDevice();
            var picked = EditorGUILayout.Popup("Device", deviceIndex, deviceNames);

            if (picked != deviceIndex)
            {
                deviceIndex = picked;
                EditorPrefs.SetString(DEVICE_PREF_KEY, MapDevices.ALL[picked].Key);
            }
        }

        private bool IsOutside(MapNodeDefinition node)
        {
            return !MapDevices.IsInside(safeHalfArea, node.X, node.Y);
        }

        private Vector2 ToScreen(float x, float y)
        {
            return new Vector2(origin.x + x * scale, origin.y - y * scale);
        }

        private Vector2 ToCanvas(Vector2 screen)
        {
            return new Vector2((screen.x - origin.x) / scale, -(screen.y - origin.y) / scale);
        }

        private Rect NodeRect(MapNodeDefinition node)
        {
            var size = MapStore.LookOf(node.Type).VisibleSize * scale;
            return new Rect(ToScreen(node.X, node.Y) - size * 0.5f, size);
        }

        private void DrawBackground(Vector2 size)
        {
            EditorGUI.DrawRect(new Rect(Vector2.zero, size), BACKGROUND_COLOR);

            var frameSize = frameArea * scale;
            var frame = new Rect(origin - frameSize * 0.5f, frameSize);
            EditorGUI.DrawRect(frame, FRAME_FILL_COLOR);
            EditorGUI.DrawRect(new Rect(frame.xMin, frame.yMin, frame.width, 1f), FRAME_LINE_COLOR);
            EditorGUI.DrawRect(new Rect(frame.xMin, frame.yMax - 1f, frame.width, 1f), FRAME_LINE_COLOR);
            EditorGUI.DrawRect(new Rect(frame.xMin, frame.yMin, 1f, frame.height), FRAME_LINE_COLOR);
            EditorGUI.DrawRect(new Rect(frame.xMax - 1f, frame.yMin, 1f, frame.height), FRAME_LINE_COLOR);
        }

        private void DrawDimming(Vector2 size)
        {
            var frameSize = frameArea * scale;
            var frame = new Rect(origin - frameSize * 0.5f, frameSize);
            EditorGUI.DrawRect(new Rect(0f, 0f, size.x, Mathf.Max(0f, frame.yMin)), DIM_COLOR);
            EditorGUI.DrawRect(new Rect(0f, frame.yMax, size.x, Mathf.Max(0f, size.y - frame.yMax)), DIM_COLOR);
            EditorGUI.DrawRect(new Rect(0f, frame.yMin, Mathf.Max(0f, frame.xMin), frame.height), DIM_COLOR);
            EditorGUI.DrawRect(new Rect(frame.xMax, frame.yMin, Mathf.Max(0f, size.x - frame.xMax), frame.height), DIM_COLOR);
        }

        private void DrawLinks()
        {
            Handles.color = LINK_COLOR;

            foreach (var node in map.Nodes.Where(node => node != null))
            {
                foreach (var nextId in node.NextNodeIds)
                {
                    var target = map.Nodes.FirstOrDefault(other => other != null && other != node && other.Id == nextId);

                    if (target != null)
                    {
                        DrawArrow(NodeRect(node), NodeRect(target));
                    }
                }
            }
        }

        private static void DrawArrow(Rect from, Rect to)
        {
            var direction = to.center - from.center;

            if (direction.sqrMagnitude < 1f)
            {
                return;
            }

            direction.Normalize();
            var start = from.center + direction * EdgeDistance(from, direction);
            var end = to.center - direction * EdgeDistance(to, direction);
            var side = new Vector2(-direction.y, direction.x);

            Handles.DrawAAPolyLine(2f, start, end);
            Handles.DrawAAConvexPolygon(end, end - direction * ARROW_SIZE + side * ARROW_SIZE * 0.5f, end - direction * ARROW_SIZE - side * ARROW_SIZE * 0.5f);
        }

        /// <summary>How far from the node's center a ray in this (unit) direction leaves its diamond.</summary>
        private static float EdgeDistance(Rect rect, Vector2 direction)
        {
            return HalfDiagonal(rect) / (Mathf.Abs(direction.x) + Mathf.Abs(direction.y));
        }

        /// <summary>The distance from the center to each corner of the node's outermost part. The rect is the box around that diamond.</summary>
        private static float HalfDiagonal(Rect rect)
        {
            return rect.width * 0.5f;
        }

        private static Vector3[] Diamond(Vector2 center, float half)
        {
            return new Vector3[]
            {
                new Vector3(center.x, center.y - half),
                new Vector3(center.x + half, center.y),
                new Vector3(center.x, center.y + half),
                new Vector3(center.x - half, center.y)
            };
        }

        private void DrawNodes(HashSet<int> errorNodeIndices)
        {
            labelStyle ??= new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                normal = { textColor = Color.white }
            };

            idStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                normal = { textColor = Color.white }
            };

            labelStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(12f * Mathf.Clamp(scale * 1.5f, 0.7f, 1.4f)));

            for (var i = 0; i < map.Nodes.Count; i++)
            {
                var node = map.Nodes[i];

                if (node == null)
                {
                    continue;
                }

                DrawNode(node);

                if ((errorNodeIndices != null && errorNodeIndices.Contains(i)) || IsOutside(node))
                {
                    var rect = NodeRect(node);
                    var half = HalfDiagonal(rect);
                    var marker = new Rect(rect.center.x + half * 0.5f - ERROR_MARKER_SIZE * 0.5f, rect.center.y - half * 0.5f - ERROR_MARKER_SIZE * 0.5f, ERROR_MARKER_SIZE, ERROR_MARKER_SIZE);
                    EditorGUI.DrawRect(marker, ERROR_COLOR);
                    GUI.Label(marker, "!", labelStyle);
                }
            }
        }

        private void DrawNode(MapNodeDefinition node)
        {
            var rect = NodeRect(node);
            var half = HalfDiagonal(rect);
            var look = MapStore.LookOf(node.Type);
            var color = look.FillColor ?? TypeColor(node.Type);

            if (node == Selected)
            {
                Handles.color = SELECTED_COLOR;
                Handles.DrawAAConvexPolygon(Diamond(rect.center, half + SELECTION_GROW));
            }

            Handles.color = look.RingColor ?? RING_COLOR;
            Handles.DrawAAConvexPolygon(Diamond(rect.center, half));
            Handles.color = look.OutlineColor ?? TypeColor(node.Type) * OUTLINE_DARKEN;
            Handles.DrawAAConvexPolygon(Diamond(rect.center, look.OutlineHalf * scale));
            Handles.color = color;
            Handles.DrawAAConvexPolygon(Diamond(rect.center, look.FillHalf * scale));

            DrawIcon(node.Type, rect);

            var id = new GUIContent(node.Id);
            var idSize = idStyle.CalcSize(id);
            var idRect = new Rect(rect.center.x - idSize.x * 0.5f, rect.center.y - half - SELECTION_GROW - ID_LABEL_GAP - idSize.y, idSize.x, idSize.y);
            EditorGUI.DrawRect(idRect, ID_BACK_COLOR);
            GUI.Label(idRect, id, idStyle);
        }

        /// <summary>The type's icon sprite in the middle of the diamond, all icons shrunk by one factor (MapStore.IconScale) so each fits inside its fill diamond. Without a sprite, the first letter of the type.</summary>
        private void DrawIcon(MapNodeType type, Rect rect)
        {
            var icon = MapStore.LookOf(type);
            var side = icon.IconSize * MapStore.IconScale() * scale;

            if (icon.IconSprite != null && icon.IconSprite.texture != null)
            {
                var texture = icon.IconSprite.texture;
                var source = icon.IconSprite.textureRect;
                var uv = new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height);
                var size = new Vector2(side, side);

                if (icon.IconPreserveAspect && source.width > 0f && source.height > 0f)
                {
                    var fit = Mathf.Min(side / source.width, side / source.height);
                    size = new Vector2(source.width * fit, source.height * fit);
                }

                var previous = GUI.color;
                GUI.color = icon.IconColor ?? Color.white;
                GUI.DrawTextureWithTexCoords(new Rect(rect.center.x - size.x * 0.5f, rect.center.y - size.y * 0.5f, size.x, size.y), texture, uv, true);
                GUI.color = previous;
                return;
            }

            GUI.Label(rect, type.ToString().Substring(0, 1), labelStyle);
        }

        private static Color TypeColor(MapNodeType type)
        {
            switch (type)
            {
                case MapNodeType.Start:
                    return new Color(0.2f, 0.5f, 0.3f);
                case MapNodeType.Battle:
                    return new Color(0.7f, 0.4f, 0.15f);
                case MapNodeType.HardBattle:
                    return new Color(0.7f, 0.2f, 0.2f);
                case MapNodeType.Boss:
                    return new Color(0.5f, 0.2f, 0.6f);
                default:
                    return new Color(0.2f, 0.45f, 0.7f);
            }
        }

        private MapNodeDefinition NodeAt(Vector2 point)
        {
            for (var i = map.Nodes.Count - 1; i >= 0; i--)
            {
                if (map.Nodes[i] != null && IsInDiamond(NodeRect(map.Nodes[i]), point))
                {
                    return map.Nodes[i];
                }
            }

            return null;
        }

        private static bool IsInDiamond(Rect rect, Vector2 point)
        {
            var offset = point - rect.center;
            return Mathf.Abs(offset.x) + Mathf.Abs(offset.y) <= HalfDiagonal(rect);
        }

        private void HandleMouse(Event current, int controlId, Vector2 size)
        {
            var inside = new Rect(Vector2.zero, size).Contains(current.mousePosition);

            switch (current.type)
            {
                case EventType.MouseDown when current.button == 0 && inside:
                    GUI.FocusControl(null);
                    Selected = NodeAt(current.mousePosition);

                    if (Selected != null)
                    {
                        dragged = Selected;
                        dragOffset = ToCanvas(current.mousePosition) - new Vector2(Selected.X, Selected.Y);
                        GUIUtility.hotControl = controlId;
                    }

                    current.Use();
                    break;

                case EventType.MouseDrag when GUIUtility.hotControl == controlId && dragged != null:
                    var position = ToCanvas(current.mousePosition) - dragOffset;
                    var clamped = MapDevices.Clamp(safeHalfArea, Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.y));

                    if (clamped.x != dragged.X || clamped.y != dragged.Y)
                    {
                        dragged.X = clamped.x;
                        dragged.Y = clamped.y;
                        Changed?.Invoke();
                    }

                    current.Use();
                    break;

                case EventType.MouseUp when GUIUtility.hotControl == controlId:
                    GUIUtility.hotControl = 0;
                    dragged = null;
                    current.Use();
                    break;

                case EventType.ContextClick when inside:
                    ShowContextMenu(current.mousePosition);
                    current.Use();
                    break;
            }
        }

        private void ShowContextMenu(Vector2 mouse)
        {
            var node = NodeAt(mouse);
            var menu = new GenericMenu();

            if (node != null)
            {
                Selected = node;
                menu.AddItem(new GUIContent("Edit node"), false, () => Open(node));
                menu.AddItem(new GUIContent("Copy"), false, () => Copy(node));
                menu.AddItem(new GUIContent("Delete"), false, () => DeleteNode(node));
                AddNextNodeItems(menu, node);
            }
            else
            {
                Selected = null;
                var point = ToCanvas(mouse);

                foreach (MapNodeType type in Enum.GetValues(typeof(MapNodeType)))
                {
                    var nodeType = type;
                    menu.AddItem(new GUIContent($"Add {nodeType} node"), false, () => AddNode(nodeType, point));
                }
            }

            menu.ShowAsContext();
        }

        private void AddNextNodeItems(GenericMenu menu, MapNodeDefinition node)
        {
            const string TITLE = "Select next node";
            const string CREATE_TITLE = "Create next node";

            foreach (MapNodeType type in Enum.GetValues(typeof(MapNodeType)))
            {
                if (type == MapNodeType.Start)
                {
                    continue;
                }

                var nodeType = type;
                menu.AddItem(new GUIContent($"{CREATE_TITLE}/{nodeType}"), false, () => AddNextNode(node, nodeType));
            }

            var ancestors = NodesLeadingTo(node);
            var candidates = map.Nodes.Where(other => other != null && other != node && other.Type != MapNodeType.Start && !ancestors.Contains(other)).ToList();

            if (candidates.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent(TITLE));
                return;
            }

            foreach (var candidate in candidates)
            {
                var target = candidate;
                menu.AddItem(new GUIContent($"{TITLE}/{target.Id}"), node.NextNodeIds.Contains(target.Id), () => ToggleLink(node, target));
            }
        }

        /// <summary>Every node from which the given node can be reached by following links, directly or through other nodes.</summary>
        private HashSet<MapNodeDefinition> NodesLeadingTo(MapNodeDefinition node)
        {
            var found = new HashSet<MapNodeDefinition>();
            var reached = new HashSet<string> { node.Id };
            var grew = true;

            while (grew)
            {
                grew = false;

                foreach (var other in map.Nodes.Where(other => other != null && !found.Contains(other)))
                {
                    if (other.NextNodeIds.Any(reached.Contains))
                    {
                        found.Add(other);
                        grew |= reached.Add(other.Id);
                    }
                }
            }

            return found;
        }

        private void ToggleLink(MapNodeDefinition from, MapNodeDefinition to)
        {
            if (!from.NextNodeIds.Remove(to.Id))
            {
                from.NextNodeIds.Add(to.Id);
            }

            Changed?.Invoke();
        }

        private void HandleCommands(Event current)
        {
            if (EditorGUIUtility.editingTextField)
            {
                return;
            }

            if (current.type == EventType.ValidateCommand && IsHandledCommand(current.commandName))
            {
                current.Use();
            }
            else if (current.type == EventType.ExecuteCommand && IsHandledCommand(current.commandName))
            {
                Execute(current.commandName);
                current.Use();
            }
            else if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Delete && Selected != null)
            {
                DeleteNode(Selected);
                current.Use();
            }
        }

        private static bool IsHandledCommand(string command)
        {
            return command == "Copy" || command == "Paste" || command == "Delete" || command == "SoftDelete";
        }

        private void Execute(string command)
        {
            switch (command)
            {
                case "Copy":
                    Copy(Selected);
                    break;
                case "Paste":
                    Paste();
                    break;
                default:
                    DeleteNode(Selected);
                    break;
            }
        }

        private static void Copy(MapNodeDefinition node)
        {
            if (node == null)
            {
                return;
            }

            clipboard = new MapNodeDefinition
            {
                Id = node.Id,
                Type = node.Type,
                X = node.X,
                Y = node.Y,
                EnemyLineup = node.EnemyLineup.Select(enemy => enemy.Copy()).ToList()
            };
        }

        /// <summary>The copy keeps type and enemy lineup (with each enemy's bonuses), has no links, and lands a little to the lower right. Pasting again steps further, so copies do not stack.</summary>
        private void Paste()
        {
            if (clipboard == null || map == null)
            {
                return;
            }

            var position = MapDevices.Clamp(safeHalfArea, clipboard.X + PASTE_OFFSET, clipboard.Y - PASTE_OFFSET);
            var node = new MapNodeDefinition
            {
                Id = UniqueId(clipboard.Type),
                Type = clipboard.Type,
                X = position.x,
                Y = position.y,
                EnemyLineup = clipboard.EnemyLineup.Select(enemy => enemy.Copy()).ToList()
            };

            clipboard.X = node.X;
            clipboard.Y = node.Y;
            map.Nodes.Add(node);
            Selected = node;
            Changed?.Invoke();
        }

        private void AddNode(MapNodeType type, Vector2 point)
        {
            CreateNode(type, point);
            Changed?.Invoke();
        }

        private MapNodeDefinition CreateNode(MapNodeType type, Vector2 point)
        {
            var position = MapDevices.Clamp(safeHalfArea, Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y));
            var node = new MapNodeDefinition { Id = UniqueId(type), Type = type, X = position.x, Y = position.y };
            map.Nodes.Add(node);
            Selected = node;
            return node;
        }

        /// <summary>The new node goes to the right with a gap between the two visible diamonds, stepping down while that spot is taken.</summary>
        private void AddNextNode(MapNodeDefinition from, MapNodeType type)
        {
            var size = MapStore.LookOf(type).VisibleSize;
            var step = size.y + NEXT_NODE_GAP;
            var start = MapDevices.Clamp(safeHalfArea, Mathf.RoundToInt(from.X + (MapStore.LookOf(from.Type).VisibleSize.x + size.x) * 0.5f + NEXT_NODE_GAP), from.Y);
            var spot = start;

            while (IsTaken(spot, size))
            {
                spot = new Vector2Int(start.x, spot.y - Mathf.RoundToInt(step));

                if (!MapDevices.IsInside(safeHalfArea, spot.x, spot.y))
                {
                    spot = start;
                    break;
                }
            }

            var node = CreateNode(type, spot);
            from.NextNodeIds.Add(node.Id);
            Changed?.Invoke();
        }

        private bool IsTaken(Vector2Int spot, Vector2 size)
        {
            return map.Nodes.Any(node =>
            {
                if (node == null)
                {
                    return false;
                }

                var other = MapStore.LookOf(node.Type).VisibleSize;
                return Mathf.Abs(node.X - spot.x) < (other.x + size.x) * 0.5f && Mathf.Abs(node.Y - spot.y) < (other.y + size.y) * 0.5f;
            });
        }

        /// <summary>Also removes every link that points to the node.</summary>
        public void DeleteNode(MapNodeDefinition node)
        {
            if (node == null || map == null || !map.Nodes.Remove(node))
            {
                return;
            }

            foreach (var other in map.Nodes.Where(other => other != null))
            {
                other.NextNodeIds.RemoveAll(id => id == node.Id);
            }

            if (Selected == node)
            {
                Selected = null;
            }

            Changed?.Invoke();
        }

        /// <summary>Node ids are case-sensitive in the validator, so the check is too.</summary>
        private string UniqueId(MapNodeType type)
        {
            var prefix = type.ToString().ToLowerInvariant();

            for (var i = 1; ; i++)
            {
                var id = $"{prefix}_{i}";

                if (!map.Nodes.Any(node => node != null && node.Id == id))
                {
                    return id;
                }
            }
        }
    }
}
