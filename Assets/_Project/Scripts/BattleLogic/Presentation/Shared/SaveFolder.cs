using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>Where the save files live. WebGL uses a fixed folder inside the IndexedDB mount, because persistentDataPath there changes with the page URL (itch.io changes it on every upload).</summary>
    public static class SaveFolder
    {
        private const string WEBGL_FOLDER = "/idbfs/DesertFighters";

        public static string GetSaveFolder()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return WEBGL_FOLDER;
#else
            return Application.persistentDataPath;
#endif
        }
    }
}
