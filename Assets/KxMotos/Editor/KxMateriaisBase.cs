using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Cria os materiais base em Assets/KxMotos/Resources/Shaders.
    ///
    /// O jogo monta quase todos os materiais por código (moto, piloto, cidade, faíscas, escapamento, céu).
    /// No build de celular o Unity só inclui as combinações de shader que existem em materiais salvos,
    /// então sem estes arquivos as faíscas ficavam roxas e a moto perdia vidro/farol no iPhone.
    /// Cada material aqui é uma combinação usada pelo jogo. Roda sozinho ao abrir o projeto e antes do build.
    /// </summary>
    [InitializeOnLoad]
    public static class KxMateriaisBase
    {
        const string Parent = "Assets/KxMotos/Resources";
        const string Dir = Parent + "/Shaders";
        const string Tex = "Assets/KxMotos/Resources/Texturas/";

        static KxMateriaisBase()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                try { Ensure(); } catch (Exception e) { Debug.LogWarning("[KxMotos] Materiais base: " + e.Message); }
            };
        }

        [MenuItem("KxMotos/Celular/Recriar materiais base (shaders do build)")]
        static void Menu()
        {
            Ensure(true);
            Debug.Log("[KxMotos] Materiais base recriados em " + Dir);
        }

        /// <summary>Cria (ou corrige) os materiais base. Chamado também pelo BuildIOS antes de gerar o projeto.</summary>
        public static void Ensure(bool force = false)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Debug.LogWarning("[KxMotos] URP/Lit não encontrado: materiais base não criados."); return; }
            var complex = Shader.Find("Universal Render Pipeline/Complex Lit");
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var pano = Shader.Find("Skybox/Panoramic");

            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder(Parent, "Shaders");

            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "asphalt_02_normal.png");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "asphalt_02_mask.png");
            var ceu = AssetDatabase.LoadAssetAtPath<Texture>(Tex + "ceu_kloofendal.exr");

            Action<Material> relevo = m => { if (normal != null) m.SetTexture("_BumpMap", normal); };
            Action<Material> mascara = m => { if (mask != null) m.SetTexture("_MetallicGlossMap", mask); };
            Action<Material> brilho = m =>
            {
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            };
            Action<Material> transp = KxShaders.MakeTransparent;
            Action<Material> recorte = m =>
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.35f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
            };

            bool changed = false;
            changed |= Make("KxLit", lit, force, null);
            changed |= Make("KxLit_Relevo", lit, force, relevo, "_NORMALMAP");
            changed |= Make("KxLit_Mascara", lit, force, mascara, "_METALLICSPECGLOSSMAP");
            changed |= Make("KxLit_RelevoMascara", lit, force, m => { relevo(m); mascara(m); }, "_NORMALMAP", "_METALLICSPECGLOSSMAP");
            changed |= Make("KxLit_Brilho", lit, force, brilho, "_EMISSION");
            changed |= Make("KxLit_BrilhoRelevo", lit, force, m => { brilho(m); relevo(m); }, "_EMISSION", "_NORMALMAP");
            changed |= Make("KxLit_Transparente", lit, force, transp, "_SURFACE_TYPE_TRANSPARENT");
            changed |= Make("KxLit_TransparenteRelevo", lit, force, m => { transp(m); relevo(m); }, "_SURFACE_TYPE_TRANSPARENT", "_NORMALMAP");
            changed |= Make("KxLit_Recorte", lit, force, recorte, "_ALPHATEST_ON");
            changed |= Make("KxLit_RecorteRelevo", lit, force, m => { recorte(m); relevo(m); }, "_ALPHATEST_ON", "_NORMALMAP");
            var moto = Shader.Find("KxMotos/MotoRealista");
            if (moto != null) changed |= Make("KxMoto", moto, force, null);   // as combinações do shader são multi_compile: um material basta
            if (complex != null)
            {
                changed |= Make("KxComplexLit", complex, force, null);
                changed |= Make("KxComplexLit_Verniz", complex, force, m =>
                {
                    if (m.HasProperty("_ClearCoat")) m.SetFloat("_ClearCoat", 1f);
                    m.SetFloat("_ClearCoatMask", 1f);
                    m.SetFloat("_ClearCoatSmoothness", 0.96f);
                }, "_CLEARCOAT");
            }
            if (particles != null)
            {
                changed |= Make("KxParticula_Aditiva", particles, force, m => KxShaders.SetupParticle(m, true), "_SURFACE_TYPE_TRANSPARENT");
                changed |= Make("KxParticula_Alpha", particles, force, m => KxShaders.SetupParticle(m, false), "_SURFACE_TYPE_TRANSPARENT");
            }
            if (pano != null)
            {
                changed |= Make("KxCeu", pano, force, m =>
                {
                    if (ceu != null) m.SetTexture("_MainTex", ceu);
                    m.SetFloat("_Mapping", 1f);
                    m.SetFloat("_ImageType", 0f);
                    m.SetFloat("_Exposure", 1f);
                    m.SetFloat("_Rotation", 40f);
                }, null);
            }
            if (changed) AssetDatabase.SaveAssets();
        }

        /// <summary>Cria o material (ou corrige se o shader/combinação mudou). Devolve true se gravou algo.</summary>
        static bool Make(string name, Shader shader, bool force, Action<Material> setup, params string[] keywords)
        {
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            string[] want = keywords ?? new string[0];
            bool isNew = m == null;
            if (!isNew && !force && m.shader == shader && m.enableInstancing
                && (keywords == null || new System.Collections.Generic.HashSet<string>(m.shaderKeywords).SetEquals(want)))
                return false;

            if (isNew) m = new Material(shader) { name = name };
            else m.shader = shader;
            m.enableInstancing = true;   // o jogo usa instancing: sem isso essas versões do shader saem do build
            setup?.Invoke(m);
            if (keywords != null) m.shaderKeywords = want;   // exatamente a combinação usada pelo jogo

            if (isNew) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return true;
        }
    }
}
