// Texturas de Furnished Cabin (vienen en 2048-4096) comprimidas para Quest.
using UnityEditor;

namespace QuienToca.EditorTools
{
    public class CabinQuestImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/FurnishedCabin/")) return;
            var imp = (TextureImporter)assetImporter;
            imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 1024,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = (int)TextureCompressionQuality.Normal,
            });
        }
    }
}
