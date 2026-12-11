using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Shaders usados pelos materiais que o jogo cria na hora (moto, piloto, cidade, faíscas, escapamento, céu).
    ///
    /// No celular o Unity só coloca no build os shaders (e as combinações de efeitos) que aparecem em algum
    /// material salvo no projeto. Material criado só por código ficava sem shader no iPhone e aparecia
    /// roxo/rosa (faíscas, fumaça) ou sem brilho/transparência (farol, vidro da moto).
    /// Os materiais base em Resources/Shaders (criados pelo editor, ver Editor/KxMateriaisBase.cs)
    /// garantem que tudo isso vá para o build.
    /// </summary>
    public static class KxShaders
    {
        static readonly Dictionary<string, Material> templates = new Dictionary<string, Material>();
        static Shader lit, complexLit, particles, sky, moto;

        /// <summary>Material base salvo em Resources/Shaders (ou null se ainda não foi criado).</summary>
        public static Material Template(string name)
        {
            if (templates.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Shaders/" + name);
            templates[name] = m;
            return m;
        }

        static Shader From(string template, string shaderName)
        {
            var t = Template(template);
            if (t != null && t.shader != null && t.shader.isSupported) return t.shader;
            var s = Shader.Find(shaderName);
            if (s == null) Debug.LogWarning("[KxMotos] Shader não encontrado no build: " + shaderName + " (abra o projeto no Unity uma vez para criar Resources/Shaders)");
            return s;
        }

        /// <summary>Universal Render Pipeline/Lit (nunca null: cai para um shader simples se faltar).</summary>
        public static Shader Lit
        {
            get
            {
                if (lit == null) lit = From("KxLit", "Universal Render Pipeline/Lit");
                if (lit == null) lit = Shader.Find("Sprites/Default");
                return lit;
            }
        }

        /// <summary>Universal Render Pipeline/Complex Lit (pintura com verniz). Pode ser null.</summary>
        public static Shader ComplexLit
        {
            get
            {
                if (complexLit == null) complexLit = From("KxComplexLit_Verniz", "Universal Render Pipeline/Complex Lit");
                return complexLit;
            }
        }

        /// <summary>KxMotos/MotoRealista: lataria, plásticos e metais das motos (verniz, flocos, perolado, raspagem). Pode ser null.</summary>
        public static Shader Moto
        {
            get
            {
                if (moto == null) moto = From("KxMoto", "KxMotos/MotoRealista");
                return moto;
            }
        }

        public static Shader Particles
        {
            get
            {
                if (particles == null) particles = From("KxParticula_Aditiva", "Universal Render Pipeline/Particles/Unlit");
                if (particles == null) particles = Shader.Find("Sprites/Default");
                return particles;
            }
        }

        /// <summary>Material novo do céu (Skybox/Panoramic) ou null se o shader não existir.</summary>
        public static Material NewSky()
        {
            var t = Template("KxCeu");
            if (t != null) return new Material(t);
            if (sky == null) sky = Shader.Find("Skybox/Panoramic");
            return sky != null ? new Material(sky) : null;
        }

        /// <summary>Material de partícula: aditivo (brilha: faísca, chama) ou transparente comum (fumaça).</summary>
        public static Material NewParticle(bool additive)
        {
            var t = Template(additive ? "KxParticula_Aditiva" : "KxParticula_Alpha");
            Material m = t != null ? new Material(t) : new Material(Particles);
            SetupParticle(m, additive);
            return m;
        }

        /// <summary>Mesmas propriedades do material base (usado pelo editor e como reserva no jogo).</summary>
        public static void SetupParticle(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_BlendModePreserveSpecular")) m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", additive ? (int)BlendMode.One : (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetInt("_DstBlendAlpha", additive ? (int)BlendMode.One : (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>Transparência comum (vidro, córnea) do URP Lit, sem pré-multiplicar o brilho.</summary>
        public static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_BlendModePreserveSpecular")) m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
