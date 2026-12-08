using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KxMotos
{
    /// <summary>
    /// Qualidade gráfica máxima do jogo, aplicada quando aperta Play:
    /// sombras nítidas e longas, antisserrilhado, HDR, pós-processamento de cinema
    /// (ACES, bloom, cor) e texturas/árvores com detalhe máximo à distância.
    /// No editor, as configurações do projeto voltam ao normal quando o Play termina.
    /// </summary>
    public class RenderSetup : MonoBehaviour
    {
        readonly List<(object obj, PropertyInfo prop, object old)> restore = new List<(object, PropertyInfo, object)>();

        // usados pelo menu de gráficos (Gfx)
        public static RenderSetup Instance { get; private set; }
        public Camera cam;
        public Bloom bloom;
        public Tonemapping tone;
        public ColorAdjustments color;
        public WhiteBalance wb;
        public Vignette vig;
        public MotionBlur mblur;
        public DepthOfField dof;
        public FilmGrain grain;
        public ChromaticAberration chroma;
        UniversalRenderPipelineAsset urpAsset;

        /// <summary>Muda uma propriedade do URP (devolvida ao normal quando o Play termina, no editor).</summary>
        public void SetUrp(string name, object value)
        {
            if (urpAsset != null) Set(urpAsset, name, value);
        }

        public static void Apply(Camera cam)
        {
            var go = new GameObject("Grafico");
            go.AddComponent<RenderSetup>().Setup(cam);
        }

        void Setup(Camera camera)
        {
            Instance = this;
            cam = camera;
            bool mobile = Application.isMobilePlatform;

            // ---------- pipeline (URP)
            // No celular (qualidade "Mobile"): visual padrão de iPhone, sem HDR/cor de cinema/pós-processamento.
            // Só mexe no que o build de celular suporta (2 faixas de sombra, sombra suave leve).
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            urpAsset = urp;
            if (urp != null)
            {
                Set(urp, "renderScale", 1f);
                Set(urp, "msaaSampleCount", 4);
                Set(urp, "supportsMainLightShadows", true);
                if (mobile)
                {
                    Set(urp, "shadowDistance", 80f);
                    Set(urp, "mainLightShadowmapResolution", 2048);
                    Set(urp, "maxAdditionalLightsCount", 2);
                }
                else
                {
                    Set(urp, "supportsHDR", true);
                    Set(urp, "shadowDistance", 170f);
                    Set(urp, "shadowCascadeCount", 4);
                    Set(urp, "cascade4Split", new Vector3(0.04f, 0.12f, 0.34f)); // 1ª faixa (≈7 m) só para a moto: sombra bem nítida
                    Set(urp, "mainLightShadowmapResolution", 4096);
                    Set(urp, "supportsSoftShadows", true);
                    SetEnum(urp, "colorGradingMode", "HighDynamicRange");
                    Set(urp, "maxAdditionalLightsCount", 8);
                }
            }

            // ---------- qualidade geral
            QualitySettings.lodBias = mobile ? 1.5f : 2.5f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.anisotropicFiltering = mobile ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.realtimeReflectionProbes = true;
            if (mobile) Screen.sleepTimeout = SleepTimeout.NeverSleep;   // a tela não apaga no meio da corrida

            // ---------- sol
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = mobile ? 0.85f : 0.92f;
                l.intensity = Mathf.Max(l.intensity, 1.4f);
            }

            // ---------- câmera
            if (cam != null)
            {
                cam.allowHDR = !mobile;
                cam.allowMSAA = true;
                cam.nearClipPlane = 0.08f;
                cam.farClipPlane = 1600f;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = !mobile;
                data.renderShadows = true;
                data.antialiasing = mobile ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }

            // ---------- pós-processamento (só no PC; no celular fica tudo desligado)
            if (!mobile)
            {
                var vol = gameObject.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 10f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                vol.sharedProfile = profile;

                tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);

                bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.0f);
                bloom.intensity.Override(0.55f);
                bloom.scatter.Override(0.62f);
                bloom.highQualityFiltering.Override(true);

                color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.25f);
                color.contrast.Override(10f);
                color.saturation.Override(8f);

                wb = profile.Add<WhiteBalance>(true);
                wb.temperature.Override(4f);

                vig = profile.Add<Vignette>(true);
                vig.intensity.Override(0.2f);
                vig.smoothness.Override(0.45f);

                // efeitos que começam desligados e o jogador liga no menu
                mblur = profile.Add<MotionBlur>(true);
                mblur.mode.Override(MotionBlurMode.CameraOnly);
                mblur.active = false;
                dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.active = false;
                grain = profile.Add<FilmGrain>(true);
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.active = false;
                chroma = profile.Add<ChromaticAberration>(true);
                chroma.active = false;
            }

            // escolhas salvas do jogador (Esc > GRÁFICOS)
            Gfx.LoadAndApply();

            // visual realista: céu 4K, reflexo que acompanha a moto e acabamento dos materiais das motos (KxVisualRuntime.cs)
            KxVisualRuntime.Criar(gameObject);
        }

        // ---------- ajustes no asset do URP (via reflexão: funciona em qualquer versão do URP)
        void Set(object obj, string name, object value)
        {
            var p = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p == null || !p.CanWrite || p.GetSetMethod(true) == null) return;
            try
            {
                var old = p.GetValue(obj);
                p.SetValue(obj, System.Convert.ChangeType(value, p.PropertyType));
                restore.Add((obj, p, old));
            }
            catch (System.Exception e) { Debug.Log($"[KxMotos] Gráfico: não deu para ajustar {name}: {e.Message}"); }
        }

        void SetEnum(object obj, string name, string enumName)
        {
            var p = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p == null || !p.PropertyType.IsEnum || p.GetSetMethod(true) == null) return;
            try
            {
                var old = p.GetValue(obj);
                p.SetValue(obj, System.Enum.Parse(p.PropertyType, enumName));
                restore.Add((obj, p, old));
            }
            catch (System.Exception e) { Debug.Log($"[KxMotos] Gráfico: não deu para ajustar {name}: {e.Message}"); }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
#if UNITY_EDITOR
            // devolve o asset do projeto como estava (o Play não altera arquivos do projeto)
            for (int i = restore.Count - 1; i >= 0; i--)
            {
                try { restore[i].prop.SetValue(restore[i].obj, restore[i].old); } catch { }
            }
#endif
        }
    }
}
