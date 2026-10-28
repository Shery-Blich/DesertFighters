using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    /// <summary>The designer-facing character browser: list, add, edit, rename and delete characters, give them art, and press Play. It edits a CharacterDefinition (parsed from the saved JSON) and writes it with CharacterWriter; CharacterForm draws the form. Every rule message comes from CharacterLoader, run over all files with the edited character standing in for its own file.</summary>
    public sealed class CharacterEditorWindow : EditorWindow
    {
        private const float LIST_WIDTH = 230f;

        [SerializeField] private string selectedId;
        [SerializeField] private string search = string.Empty;

        private Vector2 listScroll;
        private Vector2 formScroll;
        private readonly CharacterForm form = new CharacterForm();

        private bool isNew;
        private string nameText;
        private CharacterDefinition draft;
        private ArtDraft art;
        private string savedJson;
        private ArtDraft savedArt;
        private string loadError;

        private string nameError;
        private List<string> draftErrors = new List<string>();
        private List<string> otherErrors = new List<string>();

        private HashSet<string> idsWithErrors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> idsWithoutArt = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int missingArt;

        [MenuItem("DesertFighters/Character Editor")]
        public static void Open()
        {
            var window = GetWindow<CharacterEditorWindow>("Character Editor");
            window.minSize = new Vector2(780f, 540f);
        }

        private void OnEnable()
        {
            minSize = new Vector2(780f, 540f);
            saveChangesMessage = "The character has unsaved changes.";
            RefreshLists();

            if (!string.IsNullOrEmpty(selectedId) && CharacterStore.ListIds().Contains(selectedId))
            {
                LoadCharacter(selectedId);
            }
            else
            {
                selectedId = null;
            }
        }

        private void OnFocus()
        {
            RefreshLists();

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

        private bool IsDirty()
        {
            if (draft == null)
            {
                return false;
            }

            return nameText != selectedId || CharacterWriter.ToJson(draft) != savedJson || !art.SameAs(savedArt);
        }

        private bool HasErrors()
        {
            return nameError != null || draftErrors.Count > 0;
        }

        private void OnGUI()
        {
            DrawToolbar();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                DrawForm();
            }

            hasUnsavedChanges = IsDirty();
        }

        // Toolbar

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    NewCharacter();
                }

                using (new EditorGUI.DisabledScope(draft == null))
                {
                    if (GUILayout.Button("Delete", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    {
                        DeleteCharacter();
                    }
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Play", EditorStyles.toolbarButton, GUILayout.Width(60f)))
                {
                    Play();
                }
            }
        }

        // Character list

        private void DrawList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(LIST_WIDTH)))
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                listScroll = EditorGUILayout.BeginScrollView(listScroll, GUI.skin.box);

                var ids = CharacterStore.ListIds()
                    .Where(id => string.IsNullOrEmpty(search) || id.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                if (isNew)
                {
                    DrawListRow(null, $"{nameText}  (new) *");
                }

                foreach (var id in ids)
                {
                    DrawListRow(id, ListLabel(id));
                }

                EditorGUILayout.EndScrollView();
                EditorGUILayout.LabelField("* unsaved   ! has errors   ~ no art", EditorStyles.miniLabel);
            }
        }

        private string ListLabel(string id)
        {
            var isSelected = !isNew && id == selectedId;
            var label = isSelected && nameText != id ? $"{nameText}  (was {id})" : id;
            var markers = (isSelected && IsDirty() ? " *" : string.Empty)
                + (idsWithErrors.Contains(id) ? " !" : string.Empty)
                + (idsWithoutArt.Contains(id) ? " ~" : string.Empty);

            return label + markers;
        }

        private void DrawListRow(string id, string label)
        {
            var isSelected = id == selectedId && (id == null) == isNew;
            var style = new GUIStyle(EditorStyles.label) { fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal };
            var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight + 2f);

            if (isSelected)
            {
                EditorGUI.DrawRect(rect, new Color(0.25f, 0.5f, 0.9f, 0.25f));
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && id != null)
            {
                SelectCharacter(id);
            }

            GUI.Label(rect, label, style);
        }

        // Form

        private void DrawForm()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                formScroll = EditorGUILayout.BeginScrollView(formScroll);

                if (draft == null)
                {
                    DrawNoSelection();
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    nameText = form.Draw(nameText, draft, art, CharacterArtStore.UnitHeight());

                    if (EditorGUI.EndChangeCheck())
                    {
                        Revalidate();
                    }

                    DrawValidation();
                    DrawSaveButtons();
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawNoSelection()
        {
            EditorGUILayout.Space();

            if (!string.IsNullOrEmpty(loadError))
            {
                EditorGUILayout.HelpBox($"{selectedId}.json cannot be opened in the form.\n{loadError}\nFix the file by hand, or delete the character.", MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox("Select a character in the list, or press New.", MessageType.Info);
            }

            DrawWarnings();
        }

        // Validation and buttons

        private void DrawValidation()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

            if (nameError != null)
            {
                EditorGUILayout.HelpBox(nameError, MessageType.Error);
            }

            foreach (var error in draftErrors)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
            }

            if (!HasErrors())
            {
                EditorGUILayout.HelpBox("No errors.", MessageType.None);
            }

            DrawWarnings();
        }

        private void DrawWarnings()
        {
            foreach (var error in otherErrors)
            {
                EditorGUILayout.HelpBox($"Another file: {error}", MessageType.Warning);
            }

            if (missingArt > 0)
            {
                EditorGUILayout.HelpBox($"The art catalog has {missingArt} entr{(missingArt == 1 ? "y" : "ies")} whose character file is missing.", MessageType.Warning);
            }
        }

        private void DrawSaveButtons()
        {
            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(HasErrors() || !IsDirty()))
                {
                    if (GUILayout.Button("Save", GUILayout.Height(28f)))
                    {
                        TrySave();
                    }
                }

                using (new EditorGUI.DisabledScope(!IsDirty()))
                {
                    if (GUILayout.Button("Revert", GUILayout.Height(28f)))
                    {
                        Revert();
                    }
                }
            }
        }

        // Actions

        private void RefreshLists()
        {
            CharacterStore.ForgetCachedIds();
            var ids = CharacterStore.ListIds();
            var sources = ids.Select(id => ($"{id}.json", CharacterStore.ReadJson(id))).ToList();
            var errors = CharacterLoader.Load(sources).Errors;

            var filesWithErrors = new HashSet<string>(StringComparer.Ordinal);

            foreach (var error in errors)
            {
                var end = error.IndexOf(".json:", StringComparison.Ordinal);

                if (end >= 0)
                {
                    filesWithErrors.Add(error.Substring(0, end));
                }
            }

            idsWithErrors = new HashSet<string>(ids.Where(filesWithErrors.Contains), StringComparer.OrdinalIgnoreCase);
            idsWithoutArt = new HashSet<string>(ids.Where(id => CharacterArtStore.Get(id).Sprite == null), StringComparer.OrdinalIgnoreCase);
            missingArt = CharacterArtStore.CountMissingReferences();
        }

        private void Revalidate()
        {
            if (draft == null)
            {
                return;
            }

            var original = isNew ? null : selectedId;
            nameError = CharacterStore.CheckName(nameText, original);
            var (own, others) = CharacterStore.Validate(original, nameText ?? string.Empty, nameError, draft);
            draftErrors = own;
            otherErrors = others;
        }

        private void NewCharacter()
        {
            if (!ConfirmLeave())
            {
                return;
            }

            var name = CharacterStore.NewName();
            isNew = true;
            selectedId = null;
            nameText = name;
            draft = new CharacterDefinition { Id = name, DisplayName = name, Hp = 1, Atk = 1 };
            art = new ArtDraft();
            savedJson = null;
            savedArt = art.Clone();
            loadError = null;
            Revalidate();
            GUI.FocusControl(null);
        }

        private void SelectCharacter(string id)
        {
            if ((!isNew && id == selectedId) || !ConfirmLeave())
            {
                return;
            }

            LoadCharacter(id);
            GUI.FocusControl(null);
        }

        private void LoadCharacter(string id)
        {
            var json = CharacterStore.ReadJson(id);
            selectedId = id;
            isNew = false;
            nameText = id;

            if (!CharacterLoader.TryParse($"{id}.json", json, out var parsed, out var error))
            {
                draft = null;
                art = null;
                loadError = error;
                draftErrors = new List<string>();
                otherErrors = new List<string>();
                return;
            }

            loadError = null;
            draft = parsed;
            draft.Abilities.RemoveAll(ability => ability == null);
            art = CharacterArtStore.Get(id);
            savedJson = CharacterWriter.ToJson(draft);
            savedArt = art.Clone();
            Revalidate();
        }

        private void Revert()
        {
            if (isNew)
            {
                ClearSelection();
                return;
            }

            LoadCharacter(selectedId);
        }

        private void ClearSelection()
        {
            selectedId = null;
            isNew = false;
            draft = null;
            art = null;
            loadError = null;
            draftErrors = new List<string>();
            otherErrors = new List<string>();
            nameError = null;
            RefreshLists();
        }

        /// <summary>Asks what to do with unsaved changes. Returns false when the designer cancels or a needed save fails.</summary>
        private bool ConfirmLeave()
        {
            if (!IsDirty())
            {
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

        /// <summary>Saves the JSON and the art entry together, following a rename through every reference. Returns false when it did not save.</summary>
        private bool TrySave()
        {
            if (draft == null)
            {
                return true;
            }

            CharacterStore.ForgetCachedIds();
            Revalidate();

            if (HasErrors())
            {
                EditorUtility.DisplayDialog("Cannot save", "Fix the errors listed under Validation first.", "OK");
                return false;
            }

            var originalId = isNew ? null : selectedId;
            var error = CharacterStore.Save(originalId, nameText, CharacterWriter.ToJson(draft));

            if (error != null)
            {
                EditorUtility.DisplayDialog("Cannot save", error, "OK");
                return false;
            }

            CharacterArtStore.Set(nameText, art);
            isNew = false;
            selectedId = nameText;
            savedJson = CharacterWriter.ToJson(draft);
            savedArt = art.Clone();
            RefreshLists();
            Revalidate();
            return true;
        }

        private void DeleteCharacter()
        {
            if (isNew)
            {
                if (EditorUtility.DisplayDialog("Discard new character", $"Discard '{nameText}'? It has not been saved.", "Discard", "Cancel"))
                {
                    ClearSelection();
                }

                return;
            }

            var id = selectedId;
            if (!EditorUtility.DisplayDialog("Delete character", $"Delete '{id}'? The file is removed and this cannot be undone. Its sprite is kept.", "Delete", "Cancel"))
            {
                return;
            }

            CharacterArtStore.Remove(id);
            CharacterStore.Delete(id);
            ClearSelection();
        }

        private void Play()
        {
            if (IsDirty())
            {
                switch (EditorUtility.DisplayDialogComplex("Unsaved changes", "Save the character before playing?", "Save", "Play without saving", "Cancel"))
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

            if (EditorSceneManager.GetActiveScene().path != CharacterStore.SCENE_PATH)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(CharacterStore.SCENE_PATH);
            }

            EditorApplication.isPlaying = true;
        }
    }
}
