using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Ferramentas do painel vivo (KxPainelVivo): cria o material de referência em Resources (garante que o shader
    /// KxMotos/PainelVivo entra no build) e exporta texturas de painel embutidas nos .glb para conferir medidas.
    /// Lote: -executeMethod KxMotos.EditorTools.KxPainelFerramentas.CriarMaterial
    /// </summary>
    public static class KxPainelFerramentas
    {
        const string CaminhoMaterial = "Assets/KxMotos/Resources/Visual/kx_painel_vivo.mat";

        [MenuItem("KxMotos/Visual/Criar material do painel vivo", priority = 20)]
        public static void CriarMaterialMenu() => CriarMaterialAsset();

        public static void CriarMaterial()
        {
            int code = 0;
            try { CriarMaterialAsset(); } catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        static void CriarMaterialAsset()
        {
            var sh = Shader.Find("KxMotos/PainelVivo");
            if (sh == null) throw new System.Exception("Shader KxMotos/PainelVivo não encontrado.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterial);
            if (m == null) { m = new Material(sh) { name = "kx_painel_vivo" }; AssetDatabase.CreateAsset(m, CaminhoMaterial); }
            m.shader = sh;
            m.shaderKeywords = new string[0];
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[KxPainel] material " + CaminhoMaterial);
        }

        public static void Exportar()
        {
            var pedidos = new[] { ("Assets/KxMotos/Resources/MotoCB500X", "image_9"), ("Assets/KxMotos/Resources/MotoBrutale", "image_3") };
            Directory.CreateDirectory("Logs/Visual/painel");
            foreach (var (pasta, nome) in pedidos)
                foreach (var guid in AssetDatabase.FindAssets("", new[] { pasta }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    foreach (var t in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Texture2D>().Where(x => x.name == nome))
                    {
                        var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                        Graphics.Blit(t, rt);
                        var prev = RenderTexture.active; RenderTexture.active = rt;
                        var c = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); c.Apply();
                        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                        File.WriteAllBytes($"Logs/Visual/painel/{Path.GetFileName(pasta)}_{nome}.png", c.EncodeToPNG());
                    }
                }
            EditorApplication.Exit(0);
        }
    }
}
