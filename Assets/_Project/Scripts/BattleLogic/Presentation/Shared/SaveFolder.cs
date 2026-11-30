using System.IO;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Where the save files live. WebGL uses a fixed folder inside the IndexedDB mount, because persistentDataPath there changes with the page URL (itch.io changes it on every upload). The folder is created on first use.</summary>
    public static class SaveFolder
    {
        private const string WEBGL_FOLDER = "/idbfs/DesertFighters";

        public static string GetSaveFolder()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Directory.CreateDirectory(WEBGL_FOLDER);
            return WEBGL_FOLDER;
#else
            return Application.persistentDataPath;
#endif
        }
    }
}
