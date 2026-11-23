using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DesertFighters.Data;
using DesertFighters.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    public sealed class MapEditorWindow : EditorWindow
    {
        private const float LIST_WIDTH = 200f;
        private const float INSPECTOR_WIDTH = 270f;
        private const float DEFAULT_WIDTH = 1500f;
        private const float DEFAULT_HEIGHT = 850f;
        private static readonly Vector2 MIN_SIZE = new Vector2(1200f, 700f);
        private const string START_MAP_FIELD = "startMap";

        private static readonly Regex NODE_ERROR = new Regex(@"^nodes\[(\d+)\]");

        [SerializeField] private string selectedName;

        private Vector2 listScroll;
        private Vector2 inspectorScroll;
        private readonly MapNodeForm form = new MapNodeForm();
        private readonly MapCanvas canvas = new MapCanvas();

        private bool isNew;
        private string nameText;
        private MapDefinition draft;
        private string savedJson;
        private string loadError;

        private string nameError;
        private List<string> draftErrors = new List<string>();
        private HashSet<int> errorNodeIndices = new HashSet<int>();

        private bool isDirty;

        // What the map pane draws is fixed on the Layout event, so every event of a frame sees the same controls even when a click changes the errors.
        private List<string> shownErrors = new List<string>();
        private string shownNameError;

        [MenuItem("DesertFighters/Map Editor")]
        public static void Open()
        {
            var window = GetWindow<MapEditorWindow>("Map Editor");
            window.minSize = MIN_SIZE;

            if (window.position.width < DEFAULT_WIDTH || window.position.height < DEFAULT_HEIGHT)
            {
                var width = Mathf.Min(DEFAULT_WIDTH, Screen.currentResolution.width);
                var height = Mathf.Min(DEFAULT_HEIGHT, Screen.currentResolution.height - 80f);
                var position = window.position;
                window.position = new Rect(position.x, Mathf.Max(position.y, 40f), Mathf.Max(width, position.width), Mathf.Max(height, position.height));
            }
        }

        private void OnEnable()
        {
            minSize = MIN_SIZE;
            saveChangesMessage = "The map has unsaved changes.";
            canvas.Changed += OnCanvasChanged;
            canvas.NodeOpened += OnNodeOpened;
            MapStore.ForgetCache();

            if (!string.IsNullOrEmpty(selectedName) && MapStore.ListNames().Contains(selectedName))
            {
                LoadMap(selectedName);
            }
            else
            {
                selectedName = null;
                var names = MapStore.ListNames();

                if (names.Count > 0)
                {
                    LoadMap(names[0]);
                }
            }
        }

        private void OnDisable()
        {
            canvas.Changed -= OnCanvasChanged;
            canvas.NodeOpened -= OnNodeOpened;
            MapNodePopup.CloseCurrent();
        }

        private void OnFocus()
        {
            MapStore.ForgetCache();

            if (draft != null)
            {
                Revalidate();
            }
        }

        public override void SaveChanges()
        {
            if (TrySave())
            {
                base.SaveChanges();
            }
        }

        public override void DiscardChanges()
        {
            Revert();
            base.DiscardChanges();
        }

        private void OnCanvasChanged()
        {
            MapNodePopup.CloseIfNodeGone(draft);
            UpdateDirty();
            Revalidate();
            Repaint();
        }

        /// <summary>The popup edits the node in place, so this is the same path as a change in the map fields.</summary>
        private void OnPopupEdited()
        {
            UpdateDirty();
            Revalidate();
            Repaint();
        }

        private void OnNodeOpened(MapNodeDefinition node, Rect guiRect)
        {
            if (draft == null)
            {
                return;
            }

            var screenRect = new Rect(position.position + guiRect.position, guiRect.size);
            MapNodePopup.Open(this, screenRect, draft, node, form, NodeErrors, OnPopupEdited);
        }

        private void UpdateDirty()
        {
            isDirty = draft != null && (nameText != selectedName || MapWriter.ToJson(draft) != savedJson);
        }

        private bool HasErrors()
        {
            return nameError != null || draftErrors.Count > 0;
        }

        private void OnGUI()
        {
            var eventType = Event.current.type;

            if (eventType == EventType.Layout)
            {
                shownErrors = new List<string>(draftErrors);
                shownNameError = nameError;
            }

            DrawToolbar();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                DrawCanvas();
                DrawInspector();
            }

            hasUnsavedChanges = isDirty;

            if (eventType != EventType.Repaint && eventType != EventType.Layout)
            {
                Repaint();
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    NewMap();
                }

                using (new EditorGUI.DisabledScope(HasErrors() || !isDirty))
                {
                    if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    {
                        TrySave();
                    }
                }

                using (new EditorGUI.DisabledScope(!isDirty))
                {
                    if (GUILayout.Button("Revert", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    {
                        Revert();
                    }
                }

                using (new EditorGUI.DisabledScope(draft == null && string.IsNullOrEmpty(selectedName)))
                {
                    if (GUILayout.Button("Delete", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    {
                        DeleteMap();
                    }
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Play", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    Play();
                }
            }
        }

        private void DrawList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(LIST_WIDTH)))
            {
                listScroll = EditorGUILayout.BeginScrollView(listScroll, GUI.skin.box);

                if (isNew)
                {
                    DrawListRow(null, $"{nameText}  (new) *");
                }

                foreach (var name in MapStore.ListNames())
                {
                    DrawListRow(name, ListLabel(name));
                }

                EditorGUILayout.EndScrollView();
                EditorGUILayout.LabelField("* unsaved", EditorStyles.miniLabel);
            }
        }

        private string ListLabel(string name)
        {
            var isSelected = !isNew && name == selectedName;
            var label = isSelected && nameText != name ? $"{nameText}  (was {name})" : name;
            return label + (isSelected && isDirty ? " *" : string.Empty);
        }

        private void DrawListRow(string name, string label)
        {
            var isSelected = name == selectedName && (name == null) == isNew;
            var style = new GUIStyle(EditorStyles.label) { fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal };
            var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 2f);

            if (isSelected)
            {
                EditorGUI.DrawRect(rect, new Color(0.25f, 0.5f, 0.9f, 0.25f));
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && name != null)
            {
                SelectMap(name);
            }

            GUI.Label(rect, label, style);
        }

        private void DrawCanvas()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
            {
                var rect = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

                if (draft == null)
                {
                    EditorGUI.DrawRect(rect, new Color(0.14f, 0.14f, 0.14f));
                    var message = string.IsNullOrEmpty(loadError) ? "Select a map in the list, or press New." : "This file cannot be edited on the canvas.";
                    GUI.Label(rect, message, new GUIStyle(EditorStyles.centeredGreyMiniLabel) { fontSize = 12 });
                    return;
                }

                canvas.Draw(rect, draft, errorNodeIndices);
            }
        }

        private void DrawInspector()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(INSPECTOR_WIDTH)))
            {
                inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);

                if (draft == null)
                {
                    DrawNoSelection();
                }
                else
                {
                    EditorGUILayout.Space();
                    canvas.DrawDeviceDropdown();
                    EditorGUI.BeginChangeCheck();
                    nameText = MapNodeForm.DrawMap(nameText, draft);

                    if (EditorGUI.EndChangeCheck())
                    {
                        UpdateDirty();
                        Revalidate();
                    }

                    DrawValidation();
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawNoSelection()
        {
            EditorGUILayout.Space();

            if (!string.IsNullOrEmpty(loadError))
            {
                EditorGUILayout.HelpBox($"{selectedName}.json cannot be opened in the tool.\n{loadError}\nFix the file by hand, or delete the map.", MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox("Select a map in the list, or press New.", MessageType.Info);
            }
        }

        private void DrawValidation()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

            if (shownNameError != null)
            {
                EditorGUILayout.HelpBox(shownNameError, MessageType.Error);
            }

            foreach (var error in shownErrors)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                var index = ErrorNodeIndex(error);

                if (index >= 0 && index < draft.Nodes.Count && draft.Nodes[index] != null && GUILayout.Button("Edit node", EditorStyles.miniButton))
                {
                    canvas.Open(draft.Nodes[index]);
                }
            }

            if (shownErrors.Count == 0 && shownNameError == null)
            {
                EditorGUILayout.HelpBox("No errors.", MessageType.None);
            }

            var characters = MapStore.LoadCharacters();

            if (!characters.IsValid)
            {
                EditorGUILayout.HelpBox($"A character file has errors, so no character is known here: {characters.Errors[0]}", MessageType.Warning);
            }
        }

        /// <summary>The errors that name this node's place in the list (nodes[3]...).</summary>
        private List<string> NodeErrors(MapNodeDefinition node)
        {
            var index = draft.Nodes.IndexOf(node);
            return index < 0 ? new List<string>() : draftErrors.Where(error => ErrorNodeIndex(error) == index).ToList();
        }

        private static int ErrorNodeIndex(string error)
        {
            var match = NODE_ERROR.Match(error);
            return match.Success ? int.Parse(match.Groups[1].Value) : -1;
        }

        private void Revalidate()
        {
            if (draft == null)
            {
                return;
            }

            var original = isNew ? null : selectedName;
            draft.Id = nameText;
            nameError = MapStore.CheckName(nameText, original);
            draftErrors = MapStore.Validate(draft);
            errorNodeIndices = new HashSet<int>(draftErrors.Select(ErrorNodeIndex).Where(index => index >= 0));
            saveChangesMessage = HasErrors()
                ? "The map has errors and cannot be saved. Choosing Save keeps the window open; Don't Save discards the changes."
                : "The map has unsaved changes.";
        }

        private void NewMap()
        {
            if (!ConfirmLeave())
            {
                return;
            }

            MapNodePopup.CloseCurrent();
            var name = MapStore.NewName();
            isNew = true;
            selectedName = null;
            nameText = name;
            draft = new MapDefinition
            {
                Id = name,
                DisplayName = name,
                Nodes = new List<MapNodeDefinition> { new MapNodeDefinition { Id = "start", Type = MapNodeType.Start } }
            };
            savedJson = null;
            loadError = null;
            canvas.Select(null);
            UpdateDirty();
            Revalidate();
            GUI.FocusControl(null);
        }

        private void SelectMap(string name)
        {
            if ((!isNew && name == selectedName) || !ConfirmLeave())
            {
                return;
            }

            LoadMap(name);
            GUI.FocusControl(null);
        }

        private void LoadMap(string name)
        {
            MapNodePopup.CloseCurrent();
            var json = MapStore.ReadJson(name);
            selectedName = name;
            isNew = false;
            nameText = name;
            canvas.Select(null);

            if (!MapLoader.TryParse($"{name}.json", json, out var parsed, out var error))
            {
                draft = null;
                loadError = error;
                draftErrors = new List<string>();
                errorNodeIndices = new HashSet<int>();
                nameError = null;
                isDirty = false;
                return;
            }

            loadError = null;
            draft = parsed;
            draft.Nodes.RemoveAll(node => node == null);
            savedJson = MapWriter.ToJson(draft);
            UpdateDirty();
            Revalidate();
        }

        private void Revert()
        {
            if (isNew)
            {
                ClearSelection();
                return;
            }

            LoadMap(selectedName);
        }

        private void ClearSelection()
        {
            MapNodePopup.CloseCurrent();
            selectedName = null;
            isNew = false;
            draft = null;
            loadError = null;
            draftErrors = new List<string>();
            errorNodeIndices = new HashSet<int>();
            nameError = null;
            isDirty = false;
            canvas.Select(null);
            MapStore.ForgetCache();
        }

        private bool ConfirmLeave()
        {
            if (!isDirty)
            {
                return true;
            }

            if (HasErrors())
            {
                if (EditorUtility.DisplayDialog("Unsaved changes", $"'{nameText}' has errors and cannot be saved.", "Keep editing", "Discard changes"))
                {
                    return false;
                }

                Revert();
                return true;
            }

            switch (EditorUtility.DisplayDialogComplex("Unsaved changes", $"'{nameText}' has unsaved changes.", "Save", "Discard", "Cancel"))
            {
                case 0:
                    return TrySave();
                case 1:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Ctrl+S while this window has focus, like the toolbar Save button. Bound with a context so it wins over File/Save only here.</summary>
        [Shortcut("Map Editor/Save", typeof(MapEditorWindow), KeyCode.S, ShortcutModifiers.Action)]
        private static void SaveShortcut(ShortcutArguments arguments)
        {
            if (arguments.context is MapEditorWindow window)
            {
                window.SaveFromShortcut();
            }
        }

        /// <summary>Does what the Save button does; when it would be disabled (nothing changed) nothing happens. Errors give the Cannot save dialog.</summary>
        public void SaveFromShortcut()
        {
            if (isDirty)
            {
                TrySave();
            }
        }

        private bool TrySave()
        {
            if (draft == null)
            {
                return true;
            }

            MapStore.ForgetCache();
            Revalidate();

            if (HasErrors())
            {
                EditorUtility.DisplayDialog("Cannot save", "Fix the errors listed under Validation first.", "OK");
                return false;
            }

            var originalName = isNew ? null : selectedName;
            var error = MapStore.Save(originalName, nameText, MapWriter.ToJson(draft));

            if (error != null)
            {
                EditorUtility.DisplayDialog("Cannot save", error, "OK");
                return false;
            }

            isNew = false;
            selectedName = nameText;
            savedJson = MapWriter.ToJson(draft);
            UpdateDirty();
            MapStore.ForgetCache();
            Revalidate();
            return true;
        }

        private void DeleteMap()
        {
            if (isNew)
            {
                if (EditorUtility.DisplayDialog("Discard new map", $"Discard '{nameText}'? It has not been saved.", "Discard", "Cancel"))
                {
                    ClearSelection();
                }

                return;
            }

            var name = selectedName;

            if (!EditorUtility.DisplayDialog("Delete map", $"Delete '{name}'? The file is removed and this cannot be undone.", "Delete", "Cancel"))
            {
                return;
            }

            MapStore.Delete(name);
            ClearSelection();
        }

        private void Play()
        {
            if (string.IsNullOrEmpty(selectedName) && !isNew)
            {
                EditorUtility.DisplayDialog("Play", "Select a map to play.", "OK");
                return;
            }

            if (isDirty && HasErrors())
            {
                if (isNew)
                {
                    EditorUtility.DisplayDialog("Play", $"'{nameText}' has errors and has never been saved, so there is nothing to play.", "OK");
                    return;
                }

                if (!EditorUtility.DisplayDialog("Unsaved changes", $"'{nameText}' has errors and cannot be saved. Play with the last saved version?", "Play saved version", "Cancel"))
                {
                    return;
                }
            }
            else if (isDirty)
            {
                switch (EditorUtility.DisplayDialogComplex("Unsaved changes", "Save the map before playing?", "Save", "Play without saving", "Cancel"))
                {
                    case 0:
                        if (!TrySave())
                        {
                            return;
                        }

                        break;
                    case 2:
                        return;
                }
            }

            if (isNew)
            {
                EditorUtility.DisplayDialog("Play", $"'{nameText}' has never been saved, so there is nothing to play.", "OK");
                return;
            }

            var mapName = selectedName;

            if (!EditorUtility.DisplayDialog("Play map", $"Playing sets the debug start map to '{mapName}' (it changes the scene's Expedition Controller and saves the scene), so the game opens in browse on that map, and deletes the saved map progress so no run is resumed. The saved characters are kept.", "Play", "Cancel"))
            {
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != CharacterStore.SCENE_PATH)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(CharacterStore.SCENE_PATH);
            }

            if (!SetSceneStartMap(mapName))
            {
                return;
            }

            var progressPath = Path.Combine(Application.persistentDataPath, ExpeditionController.PROGRESS_FILE_NAME);

            if (File.Exists(progressPath))
            {
                File.Delete(progressPath);
            }

            EditorApplication.isPlaying = true;
        }

        private static bool SetSceneStartMap(string mapName)
        {
            var controller = FindFirstObjectByType<ExpeditionController>();
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(MapStore.GetPath(mapName));

            if (controller == null || asset == null)
            {
                EditorUtility.DisplayDialog("Play", controller == null ? "The scene has no Expedition Controller." : $"{MapStore.GetPath(mapName)} could not be loaded.", "OK");
                return false;
            }

            var serialized = new SerializedObject(controller);
            serialized.FindProperty(START_MAP_FIELD).objectReferenceValue = asset;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            EditorSceneManager.SaveScene(controller.gameObject.scene);
            return true;
        }
    }
}
