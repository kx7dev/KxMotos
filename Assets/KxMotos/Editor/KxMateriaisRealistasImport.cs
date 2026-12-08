using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Importação das texturas da biblioteca de materiais realistas (Assets/KxMotos/Art/MateriaisRealistas):
    ///  - *_cor:     cor (sRGB).
    ///  - *_normal:  mapa de normal (formato OpenGL, que é o do Unity).
    ///  - *_mascara: dados lineares (R metal, G oclusão, B altura, A lisura). Sem sRGB.
    ///  - kx_ruido*: ruído de variação, linear.
    ///  - PC: até 2048, BC7 (cor/máscara) e BC5 (normal), anisotrópico 8x, mipmap sem streaming (projeção no mundo).
    ///  - iPhone: até 1024, ASTC 6x6 (cor/máscara) e ASTC 5x5 (normal, para o relevo não "lavar").
    /// </summary>
    public class KxMateriaisRealistasImport : AssetPostprocessor
    {
        public const string Pasta = "Assets/KxMotos/Art/MateriaisRealistas/";
        public override uint GetVersion() => 4;

        /// <summary>Resources/Visual: céu 4K (só o PC usa; no iPhone fica com 1024 para quase não pesar) e normais das motos.</summary>
        void Runtime()
        {
            var ti = (TextureImporter)assetImporter;
            string nome = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool ceu = nome.StartsWith("ceu_");
            ti.textureType = nome.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.mipmapEnabled = true;
            ti.wrapMode = ceu ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (ceu) ti.wrapModeU = TextureWrapMode.Repeat;
            ti.anisoLevel = ceu ? 1 : 8;
            var pc = ti.GetPlatformTextureSettings("Standalone");
            pc.overridden = true; pc.maxTextureSize = ceu ? 4096 : 512;
            pc.format = ceu ? TextureImporterFormat.BC6H : TextureImporterFormat.BC5;
            ti.SetPlatformTextureSettings(pc);
            var ios = ti.GetPlatformTextureSettings("iPhone");
            ios.overridden = true; ios.maxTextureSize = ceu ? 1024 : 256;
            ios.format = ceu ? TextureImporterFormat.ASTC_HDR_6x6 : TextureImporterFormat.ASTC_5x5;
            ti.SetPlatformTextureSettings(ios);
        }

        public const string PastaRuntime = "Assets/KxMotos/Resources/Visual/";

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(PastaRuntime)) { Runtime(); return; }
            if (!assetPath.StartsWith(Pasta)) return;
            var ti = (TextureImporter)assetImporter;
            string nome = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool normal = nome.EndsWith("_normal");
            bool linear = nome.EndsWith("_mascara") || nome.StartsWith("kx_ruido");
            bool decal = assetPath.Contains("/Decalques/");

            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal && !linear;
            // a máscara e o ruído usam o canal A (lisura / escorrido); os decalques usam A como transparência
            ti.alphaSource = (linear || decal) && !normal ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = decal && !normal;
            ti.mipmapEnabled = true;
            // sem streaming de mipmap: o shader projeta estas texturas pelo MUNDO, e o streaming do Unity calcula o
            // nível pelas UVs da malha (no terreno grande isso carregava só os mips borrados)
            ti.streamingMipmaps = false;
            ti.wrapMode = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;

            var pc = ti.GetPlatformTextureSettings("Standalone");
            pc.overridden = true;
            pc.maxTextureSize = 2048;
            pc.format = normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            pc.compressionQuality = 60;
            ti.SetPlatformTextureSettings(pc);

            var ios = ti.GetPlatformTextureSettings("iPhone");
            ios.overridden = true;
            ios.maxTextureSize = decal ? 512 : 1024;
            ios.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            ios.compressionQuality = 50;
            ti.SetPlatformTextureSettings(ios);
        }
    }
}
