using UnityEditor;
using UnityEngine;

namespace SaveWaterEG.EditorTools
{
    // Forces the right import settings for the illustrated fault pictures.
    //
    // Without this, Unity imports them with its defaults: mipmaps on (blurry when the
    // card is scaled), automatic compression (dull, washed colours on mobile) and a
    // max size that can downscale the picture. This runs on first import of anything
    // under Assets/Resources/Art/faults and again on every reimport.
    public class FaultArtImporter : AssetPostprocessor
    {
        public const string Root = "Assets/Resources/Art/faults/";

        void OnPreprocessTexture()
        {
            if (assetPath == null) return;
            if (!assetPath.Replace('\\', '/').StartsWith(Root)) return;

            var ti = assetImporter as TextureImporter;
            if (ti == null) return;

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;

            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = false;                        // no mip blur on the cards
            ti.filterMode = FilterMode.Bilinear;             // smooth but sharp when scaled
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.isReadable = false;

            // High quality compression: keeps the colours strong without the memory cost
            // of uncompressed 1024 textures (80 x uncompressed 1024 would be ~320 MB of VRAM).
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.crunchedCompression = false;

            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteGenerateFallbackPhysicsShape = false;
            ti.SetTextureSettings(s);
        }

        // Runs once after the scripts compile, so the settings land even if the user
        // never touches the folder. Bump the version key to force it again later.
        [InitializeOnLoad]
        public static class AutoReimport
        {
            const string Key = "Droppy.FaultArt.Version";
            const string Current = "6";

            static AutoReimport()
            {
                if (EditorPrefs.GetString(Key, "") == Current) return;
                EditorApplication.delayCall += () =>
                {
                    EditorPrefs.SetString(Key, Current);
                    ReimportFaultArt();
                };
            }
        }

        // The first delivery shipped the same pictures as 512px palette PNGs. If those are
        // still in the folder next to the new JPGs, Resources.Load can pick the old, dull
        // file. Move them out of Resources (nothing is deleted) so only the good art loads.
        static int MoveOldPngs()
        {
            string full = System.IO.Path.GetFullPath(Root);
            if (!System.IO.Directory.Exists(full)) return 0;
            string[] pngs = System.IO.Directory.GetFiles(full, "*.png", System.IO.SearchOption.AllDirectories);
            if (pngs.Length == 0) return 0;

            string dump = "Assets/_obsolete_fault_png";
            if (!AssetDatabase.IsValidFolder(dump)) AssetDatabase.CreateFolder("Assets", "_obsolete_fault_png");
            foreach (var p in pngs)
            {
                string assetPath = p.Replace('\\', '/');
                int i = assetPath.IndexOf("Assets/", System.StringComparison.Ordinal);
                if (i < 0) continue;
                assetPath = assetPath.Substring(i);
                string name = System.IO.Path.GetFileName(assetPath);
                string dest = dump + "/" + name;
                string err = AssetDatabase.MoveAsset(assetPath, dest);
                if (!string.IsNullOrEmpty(err)) Debug.LogWarning("[Droppy] could not move " + assetPath + ": " + err);
            }
            AssetDatabase.Refresh();
            Debug.Log("[Droppy] Moved " + pngs.Length + " old PNG pictures out of Resources into " + dump);
            return pngs.Length;
        }

        [MenuItem("Droppy/Reimport Fault Art")]
        public static void ReimportFaultArt()
        {
            MoveOldPngs();
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root.TrimEnd('/') });
            int n = 0;
            foreach (var g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                n++;
            }
            AssetDatabase.Refresh();
            Debug.Log("[Droppy] Reimported " + n + " fault pictures with high quality settings.");
        }
    }
}
