using System;
using UnityEngine;

namespace DesertFighters.EditorTools
{
    /// <summary>The devices the map is checked against, what each one shows in map units, and the area where a node is visible on all of them. Pure math, no GUI. To support another device, add one row to ALL.</summary>
    internal static class MapDevices
    {
        internal readonly struct Device
        {
            /// <summary>Stable id used for remembering the choice. Never change it when renaming the label.</summary>
            public readonly string Key;
            public readonly string Name;
            public readonly float AspectWidth;
            public readonly float AspectHeight;
            /// <summary>The cutout on each of the left and right sides in landscape, as a fraction of the screen width.</summary>
            public readonly float NotchFraction;

            public Device(string key, string name, float aspectWidth, float aspectHeight, float notchFraction)
            {
                Key = key;
                Name = name;
                AspectWidth = aspectWidth;
                AspectHeight = aspectHeight;
                NotchFraction = notchFraction;
            }
        }

        public static readonly Device[] ALL =
        {
            new Device("tablet", "Tablet (4:3)", 4f, 3f, 0f),
            new Device("oldPhone", "Old phone (2018-) (16:9)", 16f, 9f, 0f),
            new Device("modernPhone", "Modern phone (2018+) (20:9)", 20f, 9f, 0.07f)
        };

        public const int DEFAULT_INDEX = 2;

        /// <summary>The index of the device with this key, or the default when the key is empty or unknown.</summary>
        public static int IndexOfKey(string key)
        {
            for (var i = 0; i < ALL.Length; i++)
            {
                if (ALL[i].Key == key)
                {
                    return i;
                }
            }

            return DEFAULT_INDEX;
        }

        /// <summary>The size in map units of what the device shows, when the canvas scales like Unity's CanvasScaler with Scale With Screen Size.</summary>
        public static Vector2 VisibleArea(Device device, Vector2 referenceResolution, float match)
        {
            var aspect = device.AspectWidth / device.AspectHeight;
            var logScale = Mathf.Lerp(Mathf.Log(aspect / referenceResolution.x, 2f), Mathf.Log(1f / referenceResolution.y, 2f), match);
            var scale = Mathf.Pow(2f, logScale);
            return new Vector2(aspect / scale, 1f / scale);
        }

        /// <summary>Half the width and half the height of the area every device shows, once the notch strips are removed.</summary>
        public static Vector2 SharedHalfArea(Vector2 referenceResolution, float match)
        {
            var half = new Vector2(float.MaxValue, float.MaxValue);

            foreach (var device in ALL)
            {
                var visible = VisibleArea(device, referenceResolution, match);
                half.x = Mathf.Min(half.x, visible.x * (0.5f - device.NotchFraction));
                half.y = Mathf.Min(half.y, visible.y * 0.5f);
            }

            return half;
        }

        /// <summary>Half the width and half the height of the area where a node's center may be, so the whole node stays visible on every device.</summary>
        public static Vector2 SafeHalfArea(Vector2 referenceResolution, float match, Vector2 nodeSize)
        {
            return SharedHalfArea(referenceResolution, match) - nodeSize * 0.5f;
        }

        public static bool IsInside(Vector2 safeHalfArea, float x, float y)
        {
            return Math.Abs(x) <= safeHalfArea.x && Math.Abs(y) <= safeHalfArea.y;
        }

        public static Vector2Int Clamp(Vector2 safeHalfArea, int x, int y)
        {
            var maxX = Mathf.FloorToInt(safeHalfArea.x);
            var maxY = Mathf.FloorToInt(safeHalfArea.y);
            return new Vector2Int(Mathf.Clamp(x, -maxX, maxX), Mathf.Clamp(y, -maxY, maxY));
        }
    }
}
