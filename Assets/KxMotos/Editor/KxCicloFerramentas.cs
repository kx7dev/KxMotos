using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Materiais de referência do ciclo de dia e noite em Resources/Visual (garantem os shaders no build):
    /// kx_ceu_ciclo (KxMotos/CeuCiclo) e kx_brilho_poste (URP Unlit com instancing, brilho das luminárias).
    /// O céu da noite usa as texturas de Art/Ciclo/Texturas (geradas por Tools/CeuNoturno/gerar_ceu.py): estrelas do
    /// catálogo (dados: lidas sem filtro, sem compressão e sem sRGB), Via Láctea e Lua (cor, com mipmap).
    /// Lote: -executeMethod KxMotos.EditorTools.KxCicloFerramentas.CriarMateriais
    /// </summary>
    public static class KxCicloFerramentas
    {
        [MenuItem("KxMotos/Visual/Criar materiais do dia e noite", priority = 31)]
        public static void CriarMateriaisMenu() => Criar();

        public static void CriarMateriais()
        {
            int code = 0;
            try { Criar(); } catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        const string PastaCeu = "Assets/KxMotos/Art/Ciclo/Texturas/";

        static void Criar()
        {
            Textura(PastaCeu + "kx_estrelas.png", dados: true, maximo: 2048, maximoCelular: 2048);
            Textura(PastaCeu + "kx_via_lactea.png", dados: false, maximo: 4096, maximoCelular: 2048);
            Textura(PastaCeu + "kx_lua.png", dados: false, maximo: 1024, maximoCelular: 1024);
            Mat("Assets/KxMotos/Resources/Visual/kx_ceu_ciclo.mat", "KxMotos/CeuCiclo", m =>
            {
                m.SetTexture("_KxEstrelas", AssetDatabase.LoadAssetAtPath<Texture2D>(PastaCeu + "kx_estrelas.png"));
                m.SetTexture("_KxViaLactea", AssetDatabase.LoadAssetAtPath<Texture2D>(PastaCeu + "kx_via_lactea.png"));
                m.SetTexture("_KxLua", AssetDatabase.LoadAssetAtPath<Texture2D>(PastaCeu + "kx_lua.png"));
            });
            Mat("Assets/KxMotos/Resources/Visual/kx_brilho_poste.mat", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, .8f, .55f) * 6f);
                m.enableInstancing = true;
            });
            AssetDatabase.SaveAssets();
        }

        static void Textura(string caminho, bool dados, int maximo, int maximoCelular)
        {
            var ti = AssetImporter.GetAtPath(caminho) as TextureImporter;
            if (ti == null) throw new System.Exception("Textura não encontrada: " + caminho);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !dados;
            ti.mipmapEnabled = !dados;
            ti.streamingMipmaps = false;
            ti.alphaSource = dados ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.filterMode = dados ? FilterMode.Point : FilterMode.Trilinear;
            ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = maximo;
            ti.textureCompression = dados ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            foreach (var plataforma in new[] { "iPhone", "Android" })
            {
                var o = ti.GetPlatformTextureSettings(plataforma);
                o.overridden = true; o.maxTextureSize = maximoCelular;
                o.format = dados ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(o);
            }
            ti.SaveAndReimport();
            Debug.Log("[KxVisual] textura do céu " + caminho);
        }

        static void Mat(string caminho, string shader, System.Action<Material> ajuste)
        {
            var sh = Shader.Find(shader);
            if (sh == null) throw new System.Exception("Shader não encontrado: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, caminho); }
            m.shader = sh; ajuste(m);
            EditorUtility.SetDirty(m);
            Debug.Log("[KxVisual] material " + caminho);
        }
    }
}
