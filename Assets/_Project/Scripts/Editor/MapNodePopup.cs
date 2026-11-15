using System;
using System.Collections.Generic;
using DesertFighters.Data;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    /// <summary>The small window next to a node on the canvas that edits it. It closes when it loses focus (it is a drop-down window), on Escape, and when its node is deleted. Only one is open at a time. It draws the node with MapNodeForm and tells the Map Editor window about every edit.</summary>
    internal sealed class MapNodePopup : EditorWindow
    {
        private const float MIN_WIDTH = 400f;
        private const float MAX_WIDTH = 480f;
        private const float CONTENT_PADDING = 12f;
        private const float INITIAL_HEIGHT = 640f;
        private const float HEIGHT_SLACK = 2f;
        private const float MIN_HEIGHT = 80f;
        private const float MARGIN = 8f;
        private const float GAP = 8f;
        private const float LABEL_WIDTH = 70f;

        private static MapNodePopup current;

        private EditorWindow parent;
        private Rect nodeScreenRect;
        private MapDefinition map;
        private MapNodeDefinition node;
        private MapNodeForm form;
        private Func<MapNodeDefinition, List<string>> getErrors;
        private Action edited;
        private Vector2 scroll;
        private float width = MIN_WIDTH;
        private float contentHeight = INITIAL_HEIGHT;
        private GUIStyle contentStyle;

        // Fixed on the Layout event, so every event of a frame draws the same controls.
        private List<string> shownErrors = new List<string>();

        /// <summary>nodeScreenRect is the node's rect in screen coordinates. getErrors gives the validation errors of one node. edited is called after every change made in the popup.</summary>
        public static void Open(EditorWindow parent, Rect nodeScreenRect, MapDefinition map, MapNodeDefinition node, MapNodeForm form, Func<MapNodeDefinition, List<string>> getErrors, Action edited)
        {
            CloseCurrent();

            var popup = CreateInstance<MapNodePopup>();
            popup.parent = parent;
            popup.nodeScreenRect = nodeScreenRect;
            popup.map = map;
            popup.node = node;
            popup.form = form;
            popup.getErrors = getErrors;
            popup.edited = edited;
            popup.shownErrors = getErrors(node);
            popup.width = popup.FitWidth();
            current = popup;

            var rect = popup.Place(INITIAL_HEIGHT);
            popup.ShowAsDropDown(new Rect(rect.position, Vector2.zero), rect.size);
            popup.position = rect;
        }

        public static void CloseCurrent()
        {
            if (current != null)
            {
                current.Close();
            }

            current = null;
        }

        /// <summary>Closes the popup when its node is no longer in the map.</summary>
        public static void CloseIfNodeGone(MapDefinition map)
        {
            if (current != null && (map == null || !map.Nodes.Contains(current.node)))
            {
                CloseCurrent();
            }
        }

        /// <summary>Ctrl+S while the popup has focus saves the parent window's map.</summary>
        [Shortcut("Map Editor/Save (node popup)", typeof(MapNodePopup), KeyCode.S, ShortcutModifiers.Action)]
        private static void SaveShortcut(ShortcutArguments arguments)
        {
            if (arguments.context is MapNodePopup popup && popup.parent is MapEditorWindow window)
            {
                window.SaveFromShortcut();
            }
        }

        private void OnDisable()
        {
            if (current == this)
            {
                current = null;
            }
        }

        /// <summary>Wide enough for the widest stats line (it never wraps), between the minimum and the maximum.</summary>
        private float FitWidth()
        {
            return Mathf.Clamp(MapNodeForm.WidestStatsLine(node, MapStore.LoadCharacters()) + CONTENT_PADDING, MIN_WIDTH, MAX_WIDTH);
        }

        /// <summary>Right of the node, or left of it when there is no room, and inside the Map Editor window.</summary>
        private Rect Place(float height)
        {
            var bounds = parent.position;
            var fitted = Mathf.Max(MIN_HEIGHT, Mathf.Min(height, bounds.height - 2f * MARGIN));
            var x = nodeScreenRect.xMax + GAP;

            if (x + width > bounds.xMax - MARGIN)
            {
                x = nodeScreenRect.xMin - GAP - width;
            }

            x = Mathf.Clamp(x, bounds.xMin + MARGIN, Mathf.Max(bounds.xMin + MARGIN, bounds.xMax - MARGIN - width));
            var y = Mathf.Clamp(nodeScreenRect.y, bounds.yMin + MARGIN, Mathf.Max(bounds.yMin + MARGIN, bounds.yMax - MARGIN - fitted));
            return new Rect(x, y, width, fitted);
        }

        private void OnGUI()
        {
            var currentEvent = Event.current;

            if (node == null || map == null || parent == null || !map.Nodes.Contains(node))
            {
                Close();
                return;
            }

            if (currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape)
            {
                currentEvent.Use();
                Close();
                return;
            }

            if (currentEvent.type == EventType.Layout)
            {
                shownErrors = getErrors(node);
            }

            contentStyle ??= new GUIStyle { padding = new RectOffset(6, 6, 6, 6) };
            EditorGUIUtility.labelWidth = LABEL_WIDTH;
            scroll = EditorGUILayout.BeginScrollView(scroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            var content = EditorGUILayout.BeginVertical(contentStyle);

            EditorGUI.BeginChangeCheck();
            form.DrawNode(map, node, MapStore.LoadCharacters());

            if (EditorGUI.EndChangeCheck())
            {
                edited?.Invoke();
            }

            DrawErrors();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
            EditorGUIUtility.labelWidth = 0f;

            var fittedWidth = FitWidth();

            if (currentEvent.type == EventType.Repaint && content.height > 0f && (Mathf.Abs(content.height - contentHeight) > 1f || Mathf.Abs(fittedWidth - width) > 0.5f))
            {
                contentHeight = content.height;
                width = fittedWidth;
                position = Place(contentHeight + HEIGHT_SLACK);
                Repaint();
            }
        }

        private void DrawErrors()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation (this node)", EditorStyles.boldLabel);

            foreach (var error in shownErrors)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
            }

            if (shownErrors.Count == 0)
            {
                EditorGUILayout.HelpBox("No errors.", MessageType.None);
            }
        }
    }
}
