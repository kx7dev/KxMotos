using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Texturas dos mapas importados (Assets/KxMotos/Maps) e do minimapa (Resources/Mapas):
    ///  - PC: tamanho original (até 2048), compressão normal (DXT/BC), mipmaps com streaming.
    ///  - iPhone: metade da resolução (mín. 256, máx. 1024), ASTC 6x6. O mapa tem ~420 texturas; em tamanho
    ///    cheio passariam de 250 MB de memória de vídeo no celular. Pela metade ficam por volta de 60 MB.
    /// </summary>
    public class KxMapaTexturasImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            bool mapa = assetPath.StartsWith("Assets/KxMotos/Maps/");
            bool minimapa = assetPath.Contains("KxMotos/Resources/Mapas/");
            if (!mapa && !minimapa) return;
            var ti = (TextureImporter)assetImporter;
            if (ti.textureShape != TextureImporterShape.Texture2D) return;   // reflexos assados (cubemap): padrão do Unity

            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            int src = Mathf.Max(w, h);
            if (src <= 0) src = 1024;

            ti.mipmapEnabled = true;
            ti.streamingMipmaps = true;
            ti.anisoLevel = minimapa ? 1 : 4;
            if (minimapa) { ti.wrapMode = TextureWrapMode.Clamp; ti.sRGBTexture = true; }

            var pc = ti.GetPlatformTextureSettings("Standalone");
            pc.overridden = true;
            pc.maxTextureSize = Mathf.Min(2048, Potencia(src));
            pc.format = TextureImporterFormat.Automatic;
            pc.textureCompression = TextureImporterCompression.Compressed;
            pc.compressionQuality = 50;
            ti.SetPlatformTextureSettings(pc);

            var ios = ti.GetPlatformTextureSettings("iPhone");
            ios.overridden = true;
            ios.maxTextureSize = minimapa ? 1024 : Mathf.Clamp(Potencia(src) / 2, 256, 1024);
            ios.format = TextureImporterFormat.ASTC_6x6;
            ios.compressionQuality = 50;
            ti.SetPlatformTextureSettings(ios);
        }

        static int Potencia(int v)
        {
            int p = 32;
            while (p < v && p < 8192) p *= 2;
            return p;
        }
    }
}
