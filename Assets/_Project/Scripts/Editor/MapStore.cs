using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesertFighters.Data;
using UnityEditor;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    internal static class MapStore
    {
        public const string MAPS_FOLDER = "Assets/_Project/Resources/Data/Maps";

        private const string OVERLAY_PREFAB_PATH = "Assets/_Project/Prefabs/Map/MapOverlay.prefab";
        private const string NODES_CONTAINER_NAME = "NodesContainer";
        private const float FALLBACK_MATCH = 0.5f;
        private const double CACHE_SECONDS = 1.0;
        private const string TEMP_RENAME = "__rename_temp__";

        /// <summary>Characters no file name may contain. Checked on top of Path.GetInvalidFileNameChars(), which on Mac and Linux only rejects '/' and the null character.</summary>
        private static readonly char[] WINDOWS_INVALID_NAME_CHARS = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };

        private static readonly Vector2 FALLBACK_RESOLUTION = new Vector2(1920f, 1080f);
        private static readonly NodeLook FALLBACK_LOOK = new NodeLook { IconSize = 80f, OutlineHalf = 99.7f, FillHalf = 85.6f, OuterHalf = 106.1f };

        // Read from the overlay prefab on first use and kept for the editor session (static fields reset on a recompile). ForgetCache does not touch them.
        private const float ICON_FILL_RATIO = 0.75f;

        private static Dictionary<MapNodeType, NodeLook> cachedLooks;
        private static Vector2? cachedResolution;
        private static float? cachedMatch;
        private static List<string> cachedNames;
        private static CharacterRepository cachedCharacters;
        private static double cachedNamesAt;
        private static double cachedCharactersAt;

        public static string GetPath(string name)
        {
            return $"{MAPS_FOLDER}/{name}.json";
        }

        /// <summary>Cached for a moment so the window can ask on every repaint.</summary>
        public static IReadOnlyList<string> ListNames()
        {
            if (cachedNames == null || EditorApplication.timeSinceStartup - cachedNamesAt > CACHE_SECONDS)
            {
                cachedNames = Directory.Exists(MAPS_FOLDER)
                    ? Directory.GetFiles(MAPS_FOLDER, "*.json")
                        .Select(Path.GetFileNameWithoutExtension)
                        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                    : new List<string>();
                cachedNamesAt = EditorApplication.timeSinceStartup;
            }

            return cachedNames;
        }

        public static void ForgetCache()
        {
            cachedNames = null;
            cachedCharacters = null;
        }

        /// <summary>How a node type looks on the map overlay, in the overlay canvas's reference units. The halves are the distance from the center to each corner of the diamond: its outermost part (the ring), the dark outline and the colored fill. IconSize is the icon's side. All include every scale and rotation from the node view down.</summary>
        internal struct NodeLook
        {
            public Sprite IconSprite;
            public float IconSize;
            public bool IconPreserveAspect;
            public float OuterHalf;
            public float OutlineHalf;
            public float FillHalf;

            /// <summary>The Image colors of the prefab's Ring, Outline, Fill and Icon. Null when one could not be read.</summary>
            public Color? RingColor;
            public Color? OutlineColor;
            public Color? FillColor;
            public Color? IconColor;

            /// <summary>The box around the whole diamond.</summary>
            public Vector2 VisibleSize => Vector2.one * OuterHalf * 2f;
        }

        /// <summary>Every character file, read from disk and cached for a moment. When any character file is broken the repository is empty (see CharacterLoader.Load) and its Errors say why.</summary>
        public static CharacterRepository LoadCharacters()
        {
            if (cachedCharacters == null || EditorApplication.timeSinceStartup - cachedCharactersAt > CACHE_SECONDS)
            {
                var sources = CharacterStore.ListIds().Select(id => ($"{id}.json", CharacterStore.ReadJson(id)));
                cachedCharacters = CharacterLoader.Load(sources);
                cachedCharactersAt = EditorApplication.timeSinceStartup;
            }

            return cachedCharacters;
        }

        /// <summary>The reference resolution of the map overlay's canvas, which is the screen the node positions are laid out on. Read by name, because the Editor assembly does not reference UnityEngine.UI.</summary>
        public static Vector2 ReferenceResolution()
        {
            if (cachedResolution == null)
            {
                var scaler = FindOverlayScaler();
                var resolution = scaler != null ? new SerializedObject(scaler).FindProperty("m_ReferenceResolution") : null;
                cachedResolution = resolution != null ? resolution.vector2Value : FALLBACK_RESOLUTION;
            }

            return cachedResolution.Value;
        }

        /// <summary>The overlay canvas scaler's Match Width Or Height value (0 uses the width, 1 the height).</summary>
        public static float MatchWidthOrHeight()
        {
            if (cachedMatch == null)
            {
                var scaler = FindOverlayScaler();
                var match = scaler != null ? new SerializedObject(scaler).FindProperty("m_MatchWidthOrHeight") : null;
                cachedMatch = match != null ? Mathf.Clamp01(match.floatValue) : FALLBACK_MATCH;
            }

            return cachedMatch.Value;
        }

        /// <summary>The look of a node type as the map overlay shows it, read from the prefabs without instantiating them and cached, because reading the prefabs is slow. A type the overlay has no view for gets the same look as the current prefabs.</summary>
        public static NodeLook LookOf(MapNodeType type)
        {
            cachedLooks ??= LoadLooks();
            return cachedLooks.TryGetValue(type, out var look) ? look : FALLBACK_LOOK;
        }

        /// <summary>The largest upright square that fits inside a type's fill diamond (its side equals the diamond's half-diagonal).</summary>
        public static float InscribedSquare(MapNodeType type)
        {
            return LookOf(type).FillHalf;
        }

        /// <summary>One factor for every icon, so the relative sizes stay as in the game: the icon that overflows its fill diamond the most ends up at ICON_FILL_RATIO of the inscribed square. Never above 1.</summary>
        public static float IconScale()
        {
            cachedLooks ??= LoadLooks();
            var scale = 1f;

            foreach (var look in cachedLooks.Values)
            {
                if (look.IconSize > 0f)
                {
                    scale = Mathf.Min(scale, ICON_FILL_RATIO * look.FillHalf / look.IconSize);
                }
            }

            return scale;
        }

        /// <summary>The box around the largest diamond of any type, which the safe area has to keep on screen.</summary>
        public static Vector2 LargestVisibleSize()
        {
            cachedLooks ??= LoadLooks();
            return cachedLooks.Values.Aggregate(FALLBACK_LOOK.VisibleSize, (largest, look) => Vector2.Max(largest, look.VisibleSize));
        }

        private static Dictionary<MapNodeType, NodeLook> LoadLooks()
        {
            var looks = new Dictionary<MapNodeType, NodeLook>();
            var overlay = AssetDatabase.LoadAssetAtPath<GameObject>(OVERLAY_PREFAB_PATH);
            var controller = overlay != null ? overlay.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(component => component != null && component.GetType().Name == "MapController") : null;
            var entries = controller != null ? new SerializedObject(controller).FindProperty("nodeViewPrefabs") : null;
            var container = overlay != null ? overlay.GetComponentsInChildren<Transform>(true).FirstOrDefault(child => child.name == NODES_CONTAINER_NAME) : null;
            var containerScale = container != null ? container.localScale.x : 1f;

            for (var i = 0; entries != null && i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                var view = entry.FindPropertyRelative("prefab").objectReferenceValue as Component;
                var visual = view != null ? new SerializedObject(view).FindProperty("typeVisual").objectReferenceValue as GameObject : null;

                if (visual != null)
                {
                    looks[(MapNodeType)entry.FindPropertyRelative("type").intValue] = ReadLook(visual, containerScale);
                }
            }

            return looks;
        }

        /// <summary>The size of each part comes from its corners in the prefab, so every RectTransform size, scale and rotation above it counts (the shape square is turned 45 degrees, which makes the diamond). The layers and the Icon are found by name. Images are read by name, because the Editor assembly does not reference UnityEngine.UI.</summary>
        private static NodeLook ReadLook(GameObject visual, float containerScale)
        {
            var children = visual.GetComponentsInChildren<RectTransform>(true);
            var ring = children.FirstOrDefault(child => child.name == "Ring");
            var outline = children.FirstOrDefault(child => child.name == "Outline");
            var fill = children.FirstOrDefault(child => child.name == "Fill");
            var iconTransform = children.FirstOrDefault(child => child.name == "Icon");
            var image = iconTransform != null ? iconTransform.GetComponents<Component>().FirstOrDefault(component => component != null && component.GetType().Name == "Image") : null;
            var look = FALLBACK_LOOK;
            look.IconSprite = image != null ? new SerializedObject(image).FindProperty("m_Sprite").objectReferenceValue as Sprite : null;
            var aspect = image != null ? new SerializedObject(image).FindProperty("m_PreserveAspect") : null;
            look.IconPreserveAspect = aspect != null && aspect.boolValue;
            look.IconSize = iconTransform != null ? Box(iconTransform, containerScale).x : look.IconSize;
            look.OutlineHalf = outline != null ? Box(outline, containerScale).x * 0.5f : look.OutlineHalf;
            look.FillHalf = fill != null ? Box(fill, containerScale).x * 0.5f : look.FillHalf;
            look.OuterHalf = Mathf.Max(look.OutlineHalf, ring != null ? Box(ring, containerScale).x * 0.5f : 0f);
            look.RingColor = ImageColor(ring);
            look.OutlineColor = ImageColor(outline);
            look.FillColor = ImageColor(fill);
            look.IconColor = ImageColor(iconTransform);
            return look;
        }

        /// <summary>The color of the object's Image (m_Color), or null when it has none.</summary>
        private static Color? ImageColor(Component target)
        {
            var image = target != null ? target.GetComponents<Component>().FirstOrDefault(component => component != null && component.GetType().Name == "Image") : null;
            var color = image != null ? new SerializedObject(image).FindProperty("m_Color") : null;
            return color != null ? color.colorValue : (Color?)null;
        }

        /// <summary>The size of the box around the rect's four corners, in the overlay canvas's reference units.</summary>
        private static Vector2 Box(RectTransform rect, float containerScale)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = Vector2.one * float.MaxValue;
            var max = Vector2.one * float.MinValue;

            foreach (var corner in corners)
            {
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner);
            }

            return (max - min) * containerScale;
        }

        private static Component FindOverlayScaler()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OVERLAY_PREFAB_PATH);
            return prefab != null ? prefab.GetComponentsInChildren<Component>(true).FirstOrDefault(component => component != null && component.GetType().Name == "CanvasScaler") : null;
        }

        public static string ReadJson(string name)
        {
            return File.ReadAllText(GetPath(name));
        }

        /// <summary>originalName is the map's current name (null for a new one), which does not count as a duplicate of itself.</summary>
        public static string CheckName(string name, string originalName)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "The name must not be empty.";
            }

            if (string.Equals(name, TEMP_RENAME, StringComparison.OrdinalIgnoreCase))
            {
                return "That name is reserved for the tool. Choose another.";
            }

            if (name != name.Trim())
            {
                return "The name must not start or end with a space.";
            }

            if (name.EndsWith(".", StringComparison.Ordinal))
            {
                return "The name must not end with a dot.";
            }

            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(WINDOWS_INVALID_NAME_CHARS) >= 0)
            {
                return "The name must not contain any of / \\ : * ? \" < > |";
            }

            var duplicate = ListNames().FirstOrDefault(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase) && !string.Equals(other, originalName, StringComparison.Ordinal));
            return duplicate != null ? $"A map named '{duplicate}' already exists (names ignore upper/lower case)." : null;
        }

        /// <summary>The whole map: the map rules, against the characters on disk. Messages come without a file name.</summary>
        public static List<string> Validate(MapDefinition draft)
        {
            var errors = new List<string>();
            MapValidator.Validate(draft, LoadCharacters(), errors);
            return errors;
        }

        /// <summary>A changed name renames the file first and writes the JSON last, so a failed rename touches nothing. A change of only upper/lower case goes through a temporary name (needed on Windows) and is undone if its second step fails. Returns an error text, or null on success.</summary>
        public static string Save(string originalName, string name, string json)
        {
            ForgetCache();

            if (originalName == null)
            {
                File.WriteAllText(GetPath(name), json);
                AssetDatabase.ImportAsset(GetPath(name));
                ForgetCache();
                return null;
            }

            if (!string.Equals(originalName, name, StringComparison.Ordinal))
            {
                var error = Rename(originalName, name);

                if (error != null)
                {
                    return error;
                }
            }

            File.WriteAllText(GetPath(name), json);
            AssetDatabase.ImportAsset(GetPath(name));
            ForgetCache();
            return null;
        }

        private static string Rename(string originalName, string name)
        {
            var path = GetPath(originalName);

            if (!File.Exists(path))
            {
                return $"Could not rename: {path} no longer exists.";
            }

            if (string.Equals(originalName, name, StringComparison.OrdinalIgnoreCase))
            {
                var first = AssetDatabase.RenameAsset(path, TEMP_RENAME);

                if (!string.IsNullOrEmpty(first))
                {
                    return $"Could not rename the file: {first}";
                }

                var second = AssetDatabase.RenameAsset(GetPath(TEMP_RENAME), name);

                if (!string.IsNullOrEmpty(second))
                {
                    var undo = AssetDatabase.RenameAsset(GetPath(TEMP_RENAME), originalName);
                    return $"Could not rename the file: {second}" + (string.IsNullOrEmpty(undo) ? " The original file was restored." : $" It could not be restored from '{TEMP_RENAME}': {undo}");
                }

                return null;
            }

            if (File.Exists(GetPath(name)))
            {
                return $"Could not rename: {GetPath(name)} already exists.";
            }

            var error = AssetDatabase.RenameAsset(path, name);
            return string.IsNullOrEmpty(error) ? null : $"Could not rename the file: {error}";
        }

        public static bool Delete(string name)
        {
            var deleted = AssetDatabase.DeleteAsset(GetPath(name));
            ForgetCache();
            return deleted;
        }

        public static string NewName()
        {
            const string BASE_NAME = "NewMap";

            if (CheckName(BASE_NAME, null) == null)
            {
                return BASE_NAME;
            }

            for (var i = 2; ; i++)
            {
                if (CheckName($"{BASE_NAME}{i}", null) == null)
                {
                    return $"{BASE_NAME}{i}";
                }
            }
        }
    }
}
