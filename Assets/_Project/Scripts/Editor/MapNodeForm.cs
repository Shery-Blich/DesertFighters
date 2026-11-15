using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using UnityEditor;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    /// <summary>The map fields (shown in the window's right pane) and the node fields (shown in the node popup). It edits the objects it is given; the window reacts to the change check around it.</summary>
    internal sealed class MapNodeForm
    {
        private const float BONUS_FIELD_WIDTH = 32f;
        private const float POPUP_EXTRA_WIDTH = 8f;
        private const float ENEMY_SPACING = 3f;
        private static readonly Color SEPARATOR_COLOR = new Color(0.5f, 0.5f, 0.5f, 0.25f);

        /// <summary>Draws the map fields. Returns the map's file name, which they edit.</summary>
        public static string DrawMap(string name, MapDefinition map)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Map", EditorStyles.boldLabel);
            name = EditorGUILayout.TextField(new GUIContent("Name (file name)", "The map's id. It is the file name, without .json."), name);
            map.DisplayName = EditorGUILayout.TextField("Display name", map.DisplayName);
            map.MaxEnemies = EditorGUILayout.IntField(new GUIContent("Max enemies", "The most enemies a node of this map may have. The board must have at least this many enemy positions."), map.MaxEnemies);
            return name;
        }

        public void DrawNode(MapDefinition map, MapNodeDefinition node, CharacterRepository characters)
        {
            var newId = EditorGUILayout.DelayedTextField("Id", node.Id);

            if (newId != node.Id)
            {
                RenameNode(map, node, newId);
            }

            var newType = (MapNodeType)EditorGUILayout.EnumPopup("Type", node.Type);

            if (newType != node.Type)
            {
                node.Type = newType;

                if (!HasEnemies(newType))
                {
                    node.EnemyLineup.Clear();
                }
            }

            if (!MapDevices.IsInside(MapDevices.SafeHalfArea(MapStore.ReferenceResolution(), MapStore.MatchWidthOrHeight(), MapStore.LargestVisibleSize()), node.X, node.Y))
            {
                EditorGUILayout.HelpBox("Outside the area every device shows.", MessageType.Warning);
            }

            if (HasEnemies(node.Type))
            {
                DrawEnemies(map, node, characters);
            }
        }

        private static bool HasEnemies(MapNodeType type)
        {
            return type == MapNodeType.Battle || type == MapNodeType.HardBattle || type == MapNodeType.Boss;
        }

        /// <summary>Every link that pointed to the old id follows the node to its new id.</summary>
        private static void RenameNode(MapDefinition map, MapNodeDefinition node, string newId)
        {
            var oldId = node.Id;
            node.Id = newId;

            foreach (var other in map.Nodes.Where(other => other != null && other != node))
            {
                for (var i = 0; i < other.NextNodeIds.Count; i++)
                {
                    if (other.NextNodeIds[i] == oldId)
                    {
                        other.NextNodeIds[i] = newId;
                    }
                }
            }
        }

        private static void DrawEnemies(MapDefinition map, MapNodeDefinition node,CharacterRepository characters)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Enemy lineup", EditorStyles.boldLabel);
            var characterIds = CharacterStore.ListIds();

            for (var i = 0; i < node.EnemyLineup.Count; i++)
            {
                if (!DrawLineupEntry(node, i, characterIds, characters))
                {
                    break;
                }
            }

            var limitReached = node.EnemyLineup.Count >= map.MaxEnemies;

            using (new EditorGUI.DisabledScope(characterIds.Count == 0 || limitReached))
            {
                if (GUILayout.Button("Add enemy"))
                {
                    node.EnemyLineup.Add(new MapEnemyDefinition { CharacterId = characterIds[0] });
                }
            }

            if (limitReached)
            {
                EditorGUILayout.HelpBox($"Limit of {map.MaxEnemies} enemies reached", MessageType.Info);
            }
        }

        /// <summary>Two lines per enemy: the character and the move buttons, then base + bonus = total for each stat. Returns false when the list changed and drawing must stop for this frame.</summary>
        private static bool DrawLineupEntry(MapNodeDefinition node, int index, IReadOnlyList<string> characterIds, CharacterRepository characters)
        {
            if (index > 0)
            {
                GUILayout.Space(ENEMY_SPACING);
                var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(line, SEPARATOR_COLOR);
                GUILayout.Space(ENEMY_SPACING);
            }

            var enemy = node.EnemyLineup[index];

            using (new EditorGUILayout.HorizontalScope())
            {
                enemy.CharacterId = Pick(enemy.CharacterId, characterIds, "unknown");

                using (new EditorGUI.DisabledScope(index == 0))
                {
                    if (GUILayout.Button(new GUIContent("Up", "Move up"), GUILayout.ExpandWidth(false)))
                    {
                        Move(node.EnemyLineup, index, index - 1);
                        return false;
                    }
                }

                using (new EditorGUI.DisabledScope(index == node.EnemyLineup.Count - 1))
                {
                    if (GUILayout.Button(new GUIContent("Down", "Move down"), GUILayout.ExpandWidth(false)))
                    {
                        Move(node.EnemyLineup, index, index + 1);
                        return false;
                    }
                }

                if (GUILayout.Button(new GUIContent("Remove", "Remove"), GUILayout.ExpandWidth(false)))
                {
                    node.EnemyLineup.RemoveAt(index);
                    return false;
                }
            }

            var known = characters.Contains(enemy.CharacterId);
            DrawStats(enemy, known ? characters.Get(enemy.CharacterId) : null);

            if (!known)
            {
                GUILayout.Label("unknown character", EditorStyles.miniLabel);
            }

            return true;
        }

        private static GUIStyle StatsStyle()
        {
            return new GUIStyle(EditorStyles.label) { padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0), wordWrap = false };
        }

        private static string StatText(string label, int? value)
        {
            return value.HasValue ? $"{label}({value.Value})" : $"{label}(?)";
        }

        /// <summary>The three label pieces around the two bonus fields. The totals are clamped like the game does; an unknown character shows ? for base and total.</summary>
        private static string[] StatsPieces(MapEnemyDefinition enemy, CharacterDefinition definition)
        {
            var baseAtk = definition != null ? definition.Atk : (int?)null;
            var baseHp = definition != null ? definition.Hp : (int?)null;
            var totalAtk = baseAtk.HasValue ? Mathf.Max(0, baseAtk.Value + enemy.BonusAtk) : (int?)null;
            var totalHp = baseHp.HasValue ? Mathf.Max(1, baseHp.Value + enemy.BonusHp) : (int?)null;

            return new[]
            {
                $"Base: {StatText("Atk", baseAtk)}, {StatText("HP", baseHp)}, Buff: Atk(",
                "), HP(",
                $"), Total: {StatText("Atk", totalAtk)}, {StatText("HP", totalHp)}"
            };
        }

        /// <summary>Width of the stats line of one enemy, with the two bonus fields. It never wraps; the popup is as wide as the widest line.</summary>
        public static float StatsLineWidth(MapEnemyDefinition enemy, CharacterRepository characters)
        {
            var definition = characters.Contains(enemy.CharacterId) ? characters.Get(enemy.CharacterId) : null;
            var style = StatsStyle();
            var width = 2f * BONUS_FIELD_WIDTH;

            foreach (var piece in StatsPieces(enemy, definition))
            {
                width += Mathf.Ceil(style.CalcSize(new GUIContent(piece)).x);
            }

            return width;
        }

        /// <summary>The widest stats line of the node, or 0 when it has no enemies.</summary>
        public static float WidestStatsLine(MapNodeDefinition node, CharacterRepository characters)
        {
            var widest = 0f;

            if (HasEnemies(node.Type))
            {
                foreach (var enemy in node.EnemyLineup)
                {
                    widest = Mathf.Max(widest, StatsLineWidth(enemy, characters));
                }
            }

            return widest;
        }

        /// <summary>Draws "Base: Atk(2), HP(3), Buff: Atk([1]), HP([2]), Total: Atk(3), HP(5)" on one line, the [ ] being the bonus fields.</summary>
        private static void DrawStats(MapEnemyDefinition enemy, CharacterDefinition definition)
        {
            var style = StatsStyle();
            var pieces = StatsPieces(enemy, definition);
            var rect = GUILayoutUtility.GetRect(1f, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            var x = rect.x;

            for (var i = 0; i < pieces.Length; i++)
            {
                var width = Mathf.Ceil(style.CalcSize(new GUIContent(pieces[i])).x);
                GUI.Label(new Rect(x, rect.y, width, rect.height), pieces[i], style);
                x += width;

                if (i == 0)
                {
                    enemy.BonusAtk = EditorGUI.IntField(new Rect(x, rect.y, BONUS_FIELD_WIDTH, rect.height), enemy.BonusAtk);
                    x += BONUS_FIELD_WIDTH;
                }
                else if (i == 1)
                {
                    enemy.BonusHp = EditorGUI.IntField(new Rect(x, rect.y, BONUS_FIELD_WIDTH, rect.height), enemy.BonusHp);
                    x += BONUS_FIELD_WIDTH;
                }
            }
        }

        private static void Move(List<MapEnemyDefinition> list, int from, int to)
        {
            var item = list[from];
            list.RemoveAt(from);
            list.Insert(to, item);
        }

        /// <summary>A value that is not among the options (a missing node, an unknown character) stays selectable at the top, marked with the note.</summary>
        private static string Pick(string current, IReadOnlyList<string> options, string note)
        {
            current ??= string.Empty;
            var values = options.ToList();
            var labels = options.ToList();
            var index = values.IndexOf(current);

            if (index < 0)
            {
                values.Insert(0, current);
                labels.Insert(0, $"{current} ({note})");
                index = 0;
            }

            var picked = EditorGUILayout.Popup(index, labels.ToArray(), GUILayout.Width(CharacterPopupWidth(options)));
            return values[picked];
        }

        /// <summary>Fits the longest option, with the arrow and a little padding.</summary>
        private static float CharacterPopupWidth(IReadOnlyList<string> options)
        {
            var widest = 0f;

            foreach (var option in options)
            {
                widest = Mathf.Max(widest, EditorStyles.popup.CalcSize(new GUIContent(option)).x);
            }

            return Mathf.Ceil(widest) + POPUP_EXTRA_WIDTH;
        }
    }
}
