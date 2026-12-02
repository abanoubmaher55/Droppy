#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SaveWaterEG
{
    // Auto-sets Sprite type + 9-slice borders for Assets/Resources/Art/chatBot_tab/*.png
    public class ChatbotSpriteImporter : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/Art/chatBot_tab/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            // border = left, bottom, right, top (pixels)
            switch (System.IO.Path.GetFileNameWithoutExtension(assetPath))
            {
                case "bubble_bot":
                case "bubble_user": ti.spriteBorder = new Vector4(28, 28, 28, 28); break;
                case "input_field": ti.spriteBorder = new Vector4(32, 32, 32, 32); break;
                case "chat_frame":  ti.spriteBorder = new Vector4(36, 36, 36, 4); break;
                default: ti.spriteBorder = Vector4.zero; break;
            }
        }
    }

    // Menu: Droppy > Reimport chatbot sprites (use if borders look wrong)
    public static class ChatbotSpriteMenu
    {
        [MenuItem("Droppy/Reimport chatbot sprites")]
        static void Reimport()
        {
            AssetDatabase.ImportAsset("Assets/Resources/Art/chatBot_tab",
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }
    }
}
#endif
