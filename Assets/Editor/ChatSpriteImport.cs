using UnityEditor;
using UnityEngine;

// Auto-sets import settings for the chat sprites (Resources/Art/chatBot_tab): Sprite type, 9-slice borders for the bubbles.
public class ChatSpriteImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("Resources/Art/chatBot_tab/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 2048;
        string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (n == "bubble_bot" || n == "bubble_user") ti.spriteBorder = new Vector4(32, 32, 32, 32);   // left, bottom, right, top
        if (n == "chat_panel") ti.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
