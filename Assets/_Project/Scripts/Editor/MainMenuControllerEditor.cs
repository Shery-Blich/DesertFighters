using System;
using DesertFighters.Presentation;
using UnityEditor;

namespace DesertFighters.EditorTools
{
    [CustomEditor(typeof(MainMenuController))]
    internal sealed class MainMenuControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var property = serializedObject.GetIterator();

            for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
            {
                using (new EditorGUI.DisabledScope(property.propertyPath == "m_Script"))
                {
                    EditorGUILayout.PropertyField(property, true);
                }

                if (property.propertyPath == "defaultCrew")
                {
                    DrawCrewHints(property);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawCrewHints(SerializedProperty crew)
        {
            if (crew.arraySize == 0)
            {
                EditorGUILayout.HelpBox("Empty list: the default crew is Random Crew Count characters picked at random from all character files.", MessageType.Info);
                return;
            }

            for (var i = 0; i < crew.arraySize; i++)
            {
                var asset = crew.GetArrayElementAtIndex(i).objectReferenceValue;

                if (asset != null && !AssetDatabase.GetAssetPath(asset).StartsWith(CharacterStore.CHARACTERS_FOLDER + "/", StringComparison.Ordinal))
                {
                    EditorGUILayout.HelpBox($"Slot {i}: {asset.name} is not a character file in {CharacterStore.CHARACTERS_FOLDER}.", MessageType.Warning);
                }
            }
        }
    }
}
