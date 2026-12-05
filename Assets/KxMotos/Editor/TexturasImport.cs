using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>Configura automaticamente as texturas da pasta KxMotos/Resources/Texturas.</summary>
    public class TexturasImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("KxMotos/Resources/Texturas")) return;
            var ti = (TextureImporter)assetImporter;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.maxTextureSize = 2048;

            if (assetPath.Contains("_normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (assetPath.Contains("_mask"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else if (assetPath.Contains("ceu_"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 2048;
            }
        }
    }
}
