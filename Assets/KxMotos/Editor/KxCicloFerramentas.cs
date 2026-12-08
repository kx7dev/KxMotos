using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Materiais de referência do ciclo de dia e noite em Resources/Visual (garantem os shaders no build):
    /// kx_ceu_ciclo (KxMotos/CeuCiclo) e kx_brilho_poste (URP Unlit com instancing, brilho das luminárias).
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

        static void Criar()
        {
            Mat("Assets/KxMotos/Resources/Visual/kx_ceu_ciclo.mat", "KxMotos/CeuCiclo", m => { });
            Mat("Assets/KxMotos/Resources/Visual/kx_brilho_poste.mat", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, .8f, .55f) * 6f);
                m.enableInstancing = true;
            });
            AssetDatabase.SaveAssets();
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
