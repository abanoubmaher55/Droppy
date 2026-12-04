using UnityEditor;
using UnityEngine;

namespace SaveWaterEG.EditorTools
{
    // Display settings so the UI is not rendered at a low resolution and then stretched.
    //
    // The project defaults were 960x600 for WebGL. A 1920x1080 UI squeezed into a 960x600
    // back buffer and then scaled up by the browser looks blocky: pixelated pictures and
    // jagged Arabic text. This sets a 1920x1080 default for WebGL and standalone builds.
    [InitializeOnLoad]
    public static class ProjectDisplaySettings
    {
        const string Key = "Droppy.DisplaySettings.Version";
        const string Current = "1";

        static ProjectDisplaySettings()
        {
            if (EditorPrefs.GetString(Key, "") == Current) return;
            EditorApplication.delayCall += () =>
            {
                EditorPrefs.SetString(Key, Current);
                Apply();
            };
        }

        [MenuItem("Droppy/Apply Display Settings")]
        public static void Apply()
        {
            PlayerSettings.defaultWebScreenWidth = 1920;
            PlayerSettings.defaultWebScreenHeight = 1080;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.allowFullscreenSwitch = true;
            AssetDatabase.SaveAssets();
            Debug.Log("[Droppy] Display settings: 1920x1080 default canvas (was 960x600 for WebGL).");
        }
    }
}
