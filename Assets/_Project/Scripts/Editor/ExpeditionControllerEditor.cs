using System;
using DesertFighters.Presentation;
using UnityEditor;

namespace DesertFighters.EditorTools
{
    [CustomEditor(typeof(ExpeditionController))]
    internal sealed class ExpeditionControllerEditor : UnityEditor.Editor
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

                if (property.propertyPath == "startingCharacters")
                {
                    DrawLineupHints(property);
                }
                else if (property.propertyPath == "maps")
                {
                    DrawMapHints(property);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawMapHints(SerializedProperty maps)
        {
            if (maps.arraySize == 0)
            {
                EditorGUILayout.HelpBox("Empty: browse has no map to show.", MessageType.Warning);
                return;
            }

            for (var i = 0; i < maps.arraySize; i++)
            {
                var asset = maps.GetArrayElementAtIndex(i).objectReferenceValue;

                if (asset != null && !AssetDatabase.GetAssetPath(asset).StartsWith(MapStore.MAPS_FOLDER + "/", StringComparison.Ordinal))
                {
                    EditorGUILayout.HelpBox($"Slot {i}: {asset.name} is not a map file in {MapStore.MAPS_FOLDER}.", MessageType.Warning);
                }
            }
        }

        private static void DrawLineupHints(SerializedProperty lineup)
        {
            if (lineup.arraySize == 0)
            {
                EditorGUILayout.HelpBox("Empty: the expedition starts with no characters.", MessageType.Warning);
                return;
            }

            for (var i = 0; i < lineup.arraySize; i++)
            {
                var asset = lineup.GetArrayElementAtIndex(i).objectReferenceValue;

                if (asset != null && !AssetDatabase.GetAssetPath(asset).StartsWith(CharacterStore.CHARACTERS_FOLDER + "/", StringComparison.Ordinal))
                {
                    EditorGUILayout.HelpBox($"Slot {i}: {asset.name} is not a character file in {CharacterStore.CHARACTERS_FOLDER}.", MessageType.Warning);
                }
            }
        }
    }
}
