using System;
using System.Collections.Generic;
using System.Linq;
using DesertFighters.Data;
using DesertFighters.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DesertFighters.EditorTools
{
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
        private SoundDraft sound;
        private string savedJson;
        private ArtDraft savedArt;
        private SoundDraft savedSound;
        private string loadError;

        private string nameError;
        private List<string> draftErrors = new List<string>();

        private bool isDirty;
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

        public override void DiscardChanges()
        {
            Revert();
            base.DiscardChanges();
        }

        private void UpdateDirty()
        {
            isDirty = draft != null && (nameText != selectedId || CharacterWriter.ToJson(draft) != savedJson || !art.SameAs(savedArt) || !sound.SameAs(savedSound));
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

            hasUnsavedChanges = isDirty;
        }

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

                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Give 2 of each", EditorStyles.toolbarButton, GUILayout.Width(95f)))
                    {
                        GiveTwoOfEach();
                    }
                }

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
                EditorGUILayout.LabelField("* unsaved   ~ no art", EditorStyles.miniLabel);
            }
        }

        private string ListLabel(string id)
        {
            var isSelected = !isNew && id == selectedId;
            var label = isSelected && nameText != id ? $"{nameText}  (was {id})" : id;
            var markers = (isSelected && isDirty ? " *" : string.Empty)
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
                    nameText = form.Draw(nameText, draft, art, sound, CharacterArtStore.UnitHeight());

                    if (EditorGUI.EndChangeCheck())
                    {
                        UpdateDirty();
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
                using (new EditorGUI.DisabledScope(HasErrors() || !isDirty))
                {
                    if (GUILayout.Button("Save", GUILayout.Height(28f)))
                    {
                        TrySave();
                    }
                }

                using (new EditorGUI.DisabledScope(!isDirty))
                {
                    if (GUILayout.Button("Revert", GUILayout.Height(28f)))
                    {
                        Revert();
                    }
                }
            }
        }

        private void RefreshLists()
        {
            CharacterStore.ForgetCachedIds();
            var ids = CharacterStore.ListIds();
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
            draftErrors = CharacterStore.Validate(draft);
            saveChangesMessage = HasErrors()
                ? "The character has errors and cannot be saved. Choosing Save keeps the window open; Don't Save discards the changes."
                : "The character has unsaved changes.";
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
            sound = new SoundDraft();
            savedJson = null;
            savedArt = art.Clone();
            savedSound = sound.Clone();
            loadError = null;
            UpdateDirty();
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
                sound = null;
                loadError = error;
                draftErrors = new List<string>();
                isDirty = false;
                return;
            }

            loadError = null;
            draft = parsed;
            draft.Abilities.RemoveAll(ability => ability == null);
            art = CharacterArtStore.Get(id);
            sound = CharacterSoundStore.Get(id);
            savedJson = CharacterWriter.ToJson(draft);
            savedArt = art.Clone();
            savedSound = sound.Clone();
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

            LoadCharacter(selectedId);
        }

        private void ClearSelection()
        {
            selectedId = null;
            isNew = false;
            draft = null;
            art = null;
            sound = null;
            loadError = null;
            draftErrors = new List<string>();
            nameError = null;
            isDirty = false;
            RefreshLists();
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
            CharacterSoundStore.Set(nameText, sound);
            isNew = false;
            selectedId = nameText;
            savedJson = CharacterWriter.ToJson(draft);
            savedArt = art.Clone();
            savedSound = sound.Clone();
            UpdateDirty();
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
            CharacterSoundStore.Remove(id);
            CharacterStore.Delete(id);
            ClearSelection();
        }

        private void GiveTwoOfEach()
        {
            if (!EditorUtility.DisplayDialog("Give 2 of each", "This replaces the saved party with 2 copies of every character and discards any ongoing expedition.", "Give", "Cancel"))
            {
                return;
            }

            var ids = CharacterStore.ListIds().SelectMany(id => new[] { id, id }).ToList();
            var saves = new RunSaves(SaveFolder.GetSaveFolder());
            saves.ResetToDefault();
            saves.GiveDefaultCrew(ids);
            Debug.Log($"Gave 2 of each of {ids.Count / 2} characters.");
        }

        private void Play()
        {
            if (isDirty && HasErrors())
            {
                if (!EditorUtility.DisplayDialog("Unsaved changes", $"'{nameText}' has errors and cannot be saved. Play with the last saved version?", "Play saved version", "Cancel"))
                {
                    return;
                }
            }
            else if (isDirty)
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
