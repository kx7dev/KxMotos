using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KxMotos
{
    /// <summary>
    /// Todas as opções de gráfico do menu (Esc > GRÁFICOS). Cada opção tem os valores possíveis, o padrão,
    /// o valor de cada predefinição (Baixo, Médio, Alto, Ultra) e o que ela muda no jogo.
    /// As escolhas ficam salvas (PlayerPrefs) e voltam na próxima vez que o jogo abrir.
    /// </summary>
    public static class Gfx
    {
        public class Opt
        {
            public string key, label, group;
            public string[] names;
            public int def;
            public int[] preset;          // Baixo, Médio, Alto, Ultra (null = a predefinição não mexe)
            public bool desktopOnly;
            public int value;
            public Action<int> apply;
        }

        public static readonly string[] PresetNames = { "Baixo", "Médio", "Alto", "Ultra" };
        public static readonly List<Opt> Opts = new List<Opt>();
        public static bool ShowFps;
        public static event Action Changed;

        static readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        static bool built;
        const string Prefix = "kx_gfx_";

        static RenderSetup RS => RenderSetup.Instance;
        static Camera Cam => RS != null && RS.cam != null ? RS.cam : Camera.main;
        static bool Mobile => Application.isMobilePlatform;

        /// <summary>
        /// Força do celular, para escolher o padrão sozinho: 0 = simples (até 3 GB de RAM),
        /// 1 = intermediário (até 5 GB), 2 = forte. No PC é sempre 2.
        /// </summary>
        public static int Tier
        {
            get
            {
                if (!Mobile) return 2;
                int mem = SystemInfo.systemMemorySize;
                if (mem > 0 && mem <= 3200) return 0;
                if (mem > 0 && mem <= 5200) return 1;
                return 2;
            }
        }

        // muda quando os padrões do celular mudam: descarta escolhas antigas que deixavam o visual estranho
        const int MobileDefaultsVersion = 2;

        // ------------------------------------------------------------------ lista de opções
        static void Build()
        {
            if (built) return;
            built = true;
            Opts.Clear();

            // resoluções do monitor (sem repetir por taxa de atualização)
            resolutions.Clear();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(v)) resolutions.Add(v);
            }
            var cur = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(cur)) resolutions.Add(cur);
            resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var resNames = new string[resolutions.Count];
            for (int i = 0; i < resolutions.Count; i++) resNames[i] = resolutions[i].x + " x " + resolutions[i].y;

            // ---------- tela
            // ---------- dia e noite (KxCicloDia) e vegetação (KxVegetacao): no topo do painel, fáceis de achar
            Add("horario", "Horário", "DIA E NOITE", KxCicloDia.NomesHorario, 0, null, false, KxCicloDia.DefinirModo);
            float[] dia = { 12f, 24f, 48f, 96f };
            Add("diaminutos", "Duração de um dia (se passa sozinho)", "DIA E NOITE", new[] { "12 min", "24 min", "48 min", "1 h 36 min" }, 2, null, false,
                v => KxCicloDia.MinutosPorDia = dia[v]);
            Add("grama3d", "Grama 3D", "VEGETAÇÃO", new[] { "Desligada", "Até 60 m", "Até 120 m", "Até 220 m (horizonte)" }, Mobile ? 0 : 3, new[] { 0, 1, 2, 3 }, false,
                v => KxVegetacao.GramaNivel = v);
            Add("arvores", "Árvores e arbustos", "VEGETAÇÃO", new[] { "Simples (do mapa)", "Reais" }, Mobile ? 0 : 1, new[] { 0, 0, 1, 1 }, false,
                v => KxVegetacao.ArvoresReais = v == 1);
            Add("vento", "Vento nas árvores", "VEGETAÇÃO", new[] { "Parado", "Brisa", "Ventando" }, 1, null, false,
                v => KxVegetacao.VentoNivel = v);

            Add("escapefx", "Efeitos do escapamento", "ESCAPAMENTO", EscapeQualidade.Nomes, Mobile ? new[] { 0, 1, 2 }[Tier] : 3, new[] { 0, 1, 2, 3 }, false,
                v => EscapeQualidade.Nivel = v);

            Add("res", "Resolução", "TELA", resNames, Mathf.Max(0, resolutions.IndexOf(cur)), null, true, ApplyScreen);
            Add("mode", "Modo de tela", "TELA", new[] { "Tela cheia", "Tela cheia exclusiva", "Janela" }, 0, null, true, ApplyScreen);
            Add("vsync", "Sincronização vertical (VSync)", "TELA", new[] { "Desligada", "Ligada" }, 1, null, true,
                v => QualitySettings.vSyncCount = v);
            int[] fps = Mobile ? new[] { 30, 60, 90, 120 } : new[] { 30, 60, 90, 120, 144, 165, 240, -1 };
            Add("fps", "Limite de FPS", "TELA", Mobile ? new[] { "30", "60", "90", "120 (ProMotion)" } : new[] { "30", "60", "90", "120", "144", "165", "240", "Sem limite" },
                Mobile ? 1 : 7, null, false, v => Application.targetFrameRate = fps[Mathf.Clamp(v, 0, fps.Length - 1)]);
            Add("showfps", "Mostrar FPS na tela", "TELA", new[] { "Não", "Sim" }, 0, null, false, v => ShowFps = v == 1);

            // ---------- imagem
            float[] scale = Mobile ? new[] { 0.5f, 0.6f, 0.67f, 0.75f, 0.85f, 1f } : new[] { 0.5f, 0.67f, 0.75f, 0.85f, 1f, 1.25f, 1.5f, 2f };
            Add("scale", "Escala de renderização", "IMAGEM",
                Mobile ? new[] { "50%", "60%", "67%", "75%", "85%", "100%" } : new[] { "50%", "67%", "75%", "85%", "100%", "125%", "150%", "200%" },
                Mobile ? new[] { 2, 3, 4 }[Tier] : 4, Mobile ? new[] { 2, 3, 4, 5 } : new[] { 2, 3, 4, 4 }, false,
                v => RS?.SetUrp("renderScale", scale[Mathf.Clamp(v, 0, scale.Length - 1)]));
            // FXAA/SMAA/TAA são pós-processamento: só no PC. No celular o antisserrilhado é o MSAA (barato no iPhone).
            Add("aa", "Antisserrilhado", "IMAGEM", new[] { "Desligado", "FXAA", "SMAA", "TAA (temporal)" }, 2, new[] { 1, 2, 2, 2 }, true, ApplyAA);
            Add("msaa", "MSAA (bordas)", "IMAGEM", Mobile ? new[] { "Desligado", "2x", "4x" } : new[] { "Desligado", "2x", "4x", "8x" },
                Mobile ? (Tier == 0 ? 1 : 2) : 2, new[] { 0, 1, 2, 2 }, false, ApplyAA);
            Add("hdr", "HDR", "IMAGEM", new[] { "Desligado", "Ligado" }, 1, new[] { 0, 1, 1, 1 }, true, v =>
            {
                RS?.SetUrp("supportsHDR", v == 1);
                if (Cam != null) Cam.allowHDR = v == 1;
            });
            Add("fov", "Campo de visão (FOV)", "IMAGEM", new[] { "-10°", "-5°", "Padrão", "+5°", "+10°", "+15°", "+20°" }, 2, null, false,
                v => ChaseCamera.FovOffset = (v - 2) * 5f);

            // ---------- sombras
            int[] shadowRes = { 0, 1024, 2048, 4096, 8192 };
            Add("shadows", "Qualidade das sombras", "SOMBRAS",
                Mobile ? new[] { "Desligadas", "Baixa", "Média", "Alta" } : new[] { "Desligadas", "Baixa", "Média", "Alta", "Ultra" },
                Mobile ? (Tier == 0 ? 1 : 2) : 3, Mobile ? new[] { 1, 1, 2, 3 } : new[] { 1, 2, 3, 3 }, false, v =>
            {
                bool on = v > 0;
                RS?.SetUrp("supportsMainLightShadows", on);
                if (on) RS?.SetUrp("mainLightShadowmapResolution", shadowRes[v]);
                bool soft = Mobile || Get("softshadows") == 1;
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) l.shadows = on ? (soft ? LightShadows.Soft : LightShadows.Hard) : LightShadows.None;
            });
            float[] sdist = { 50f, 80f, 120f, 170f, 250f, 350f };
            Add("sdist", "Distância das sombras", "SOMBRAS", new[] { "50 m", "80 m", "120 m", "170 m", "250 m", "350 m" },
                Mobile ? (Tier == 0 ? 0 : 1) : 3, Mobile ? new[] { 0, 1, 1, 2 } : new[] { 0, 2, 3, 3 }, false,
                v => RS?.SetUrp("shadowDistance", sdist[v]));
            // o build de celular tem sombra em 2 faixas e borda suave leve: essas duas ficam só no PC
            Add("cascades", "Cascatas de sombra", "SOMBRAS", new[] { "1", "2", "3", "4" }, 3, new[] { 0, 1, 3, 3 }, true,
                v => RS?.SetUrp("shadowCascadeCount", v + 1));
            Add("softshadows", "Sombras suaves", "SOMBRAS", new[] { "Desligadas", "Ligadas" }, 1, new[] { 0, 1, 1, 1 }, true, v =>
            {
                RS?.SetUrp("supportsSoftShadows", v == 1);
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional && l.shadows != LightShadows.None) l.shadows = v == 1 ? LightShadows.Soft : LightShadows.Hard;
            });
            int[] lights = { 0, 1, 2, 4, 8 };
            Add("lights", "Luzes extras por objeto", "SOMBRAS", Mobile ? new[] { "0", "1", "2", "4" } : new[] { "0", "1", "2", "4", "8" },
                Mobile ? 2 : 4, Mobile ? new[] { 1, 2, 2, 3 } : new[] { 1, 2, 3, 4 }, false,
                v => RS?.SetUrp("maxAdditionalLightsCount", lights[v]));

            // ---------- texturas e distância
            Add("tex", "Qualidade das texturas", "TEXTURAS E DISTÂNCIA", new[] { "Baixa", "Média", "Alta", "Máxima" },
                Mobile && Tier == 0 ? 2 : 3, new[] { 1, 2, 3, 3 }, false,
                v => QualitySettings.globalTextureMipmapLimit = 3 - v);
            Add("aniso", "Filtro anisotrópico", "TEXTURAS E DISTÂNCIA", new[] { "Desligado", "Ligado", "Máximo (16x)" }, Mobile ? 1 : 2, new[] { 0, 1, 2, 2 }, false,
                v => QualitySettings.anisotropicFiltering = v == 0 ? AnisotropicFiltering.Disable : v == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable);
            float[] lod = { 0.5f, 1f, 1.5f, 2f, 2.5f, 3.5f };
            Add("lod", "Nível de detalhe dos objetos", "TEXTURAS E DISTÂNCIA", new[] { "Muito baixo", "Baixo", "Médio", "Alto", "Muito alto", "Máximo" },
                Mobile ? (Tier == 0 ? 1 : 2) : 4, new[] { 0, 2, 3, 4 }, false,
                v => QualitySettings.lodBias = lod[v]);
            float[] view = { 300f, 500f, 800f, 1100f, 1600f, 2500f };
            Add("view", "Distância de visão", "TEXTURAS E DISTÂNCIA", new[] { "300 m", "500 m", "800 m", "1100 m", "1600 m", "2500 m" },
                Mobile ? (Tier == 0 ? 1 : 2) : 4, new[] { 1, 2, 3, 4 }, false, v =>
            {
                if (Cam != null) Cam.farClipPlane = view[v];
                RenderSettings.fogEndDistance = view[v] * 0.69f;
                RenderSettings.fogStartDistance = Mathf.Min(180f, view[v] * 0.3f);
            });
            Add("fog", "Neblina", "TEXTURAS E DISTÂNCIA", new[] { "Desligada", "Ligada" }, 1, null, false, v => RenderSettings.fog = v == 1);
            Add("refl", "Reflexos em tempo real", "TEXTURAS E DISTÂNCIA", new[] { "Desligados", "Ligados" }, 1, new[] { 0, 1, 1, 1 }, false,
                v => QualitySettings.realtimeReflectionProbes = v == 1);

            // ---------- pós-processamento (só no PC: no celular o visual é o padrão do iOS, sem efeitos)
            Add("post", "Pós-processamento", "EFEITOS", new[] { "Desligado", "Ligado" }, 1, new[] { 0, 1, 1, 1 }, true, v =>
            {
                var d = Cam != null ? Cam.GetUniversalAdditionalCameraData() : null;
                if (d != null) d.renderPostProcessing = v == 1;
            });
            float[] bloom = { 0f, 0.3f, 0.55f, 0.9f, 1.4f };
            Add("bloom", "Bloom (brilho das luzes)", "EFEITOS", new[] { "Desligado", "Baixo", "Médio", "Alto", "Máximo" }, 2, new[] { 0, 1, 2, 2 }, true, v =>
            {
                if (RS?.bloom == null) return;
                RS.bloom.active = v > 0;
                RS.bloom.intensity.Override(bloom[v]);
                RS.bloom.highQualityFiltering.Override(!Mobile && v >= 2);
            });
            Add("tone", "Tonemapping (cor de cinema)", "EFEITOS", new[] { "Desligado", "Neutro", "ACES (cinema)" }, 2, null, true, v =>
            {
                if (RS?.tone == null) return;
                RS.tone.active = v > 0;
                RS.tone.mode.Override(v == 1 ? TonemappingMode.Neutral : TonemappingMode.ACES);
            });
            float[] exp = { -1f, -0.5f, -0.25f, 0f, 0.25f, 0.5f, 0.75f, 1f, 1.5f };
            Add("bright", "Brilho", "EFEITOS", new[] { "-1,0", "-0,5", "-0,25", "0", "+0,25", "+0,5", "+0,75", "+1,0", "+1,5" }, 4, null, true,
                v => RS?.color?.postExposure.Override(exp[v]));
            float[] con = { -20f, -10f, 0f, 10f, 20f, 30f };
            Add("contrast", "Contraste", "EFEITOS", new[] { "-20", "-10", "0", "+10", "+20", "+30" }, 3, null, true,
                v => RS?.color?.contrast.Override(con[v]));
            float[] sat = { -100f, -30f, -15f, 0f, 8f, 20f, 35f };
            Add("sat", "Saturação", "EFEITOS", new[] { "Preto e branco", "-30", "-15", "0", "+8", "+20", "+35" }, 4, null, true,
                v => RS?.color?.saturation.Override(sat[v]));
            float[] temp = { -20f, -10f, 0f, 4f, 10f, 20f };
            Add("temp", "Temperatura de cor", "EFEITOS", new[] { "Bem fria", "Fria", "Neutra", "Padrão", "Quente", "Bem quente" }, 3, null, true,
                v => RS?.wb?.temperature.Override(temp[v]));
            float[] vig = { 0f, 0.2f, 0.35f, 0.5f };
            Add("vig", "Vinheta (bordas escuras)", "EFEITOS", new[] { "Desligada", "Leve", "Média", "Forte" }, 1, null, true, v =>
            {
                if (RS?.vig == null) return;
                RS.vig.active = v > 0;
                RS.vig.intensity.Override(vig[v]);
            });
            float[] mb = { 0f, 0.15f, 0.3f, 0.5f };
            Add("mblur", "Desfoque de movimento", "EFEITOS", new[] { "Desligado", "Baixo", "Médio", "Alto" }, 0, new[] { 0, 0, 1, 1 }, true, v =>
            {
                if (RS?.mblur == null) return;
                RS.mblur.active = v > 0;
                RS.mblur.intensity.Override(mb[v]);
                RS.mblur.quality.Override(v >= 3 ? MotionBlurQuality.High : v == 2 ? MotionBlurQuality.Medium : MotionBlurQuality.Low);
            });
            Add("dof", "Profundidade de campo (fundo desfocado)", "EFEITOS", new[] { "Desligada", "Leve", "Forte" }, 0, null, true, v =>
            {
                if (RS?.dof == null) return;
                RS.dof.active = v > 0;
                RS.dof.mode.Override(DepthOfFieldMode.Gaussian);
                RS.dof.gaussianStart.Override(v == 2 ? 60f : 140f);
                RS.dof.gaussianEnd.Override(v == 2 ? 300f : 700f);
                RS.dof.gaussianMaxRadius.Override(v == 2 ? 1.2f : 0.7f);
                RS.dof.highQualitySampling.Override(!Mobile);
            });
            float[] grain = { 0f, 0.15f, 0.3f, 0.5f };
            Add("grain", "Granulação de filme", "EFEITOS", new[] { "Desligada", "Leve", "Média", "Forte" }, 0, null, true, v =>
            {
                if (RS?.grain == null) return;
                RS.grain.active = v > 0;
                RS.grain.intensity.Override(grain[v]);
            });
            float[] chroma = { 0f, 0.1f, 0.25f, 0.5f };
            Add("chroma", "Aberração cromática", "EFEITOS", new[] { "Desligada", "Leve", "Média", "Forte" }, 0, null, true, v =>
            {
                if (RS?.chroma == null) return;
                RS.chroma.active = v > 0;
                RS.chroma.intensity.Override(chroma[v]);
            });


            if (Mobile) Opts.RemoveAll(o => o.desktopOnly);
        }

        static void Add(string key, string label, string group, string[] names, int def, int[] preset, bool desktopOnly, Action<int> apply)
        {
            Opts.Add(new Opt { key = key, label = label, group = group, names = names, def = Mathf.Clamp(def, 0, names.Length - 1), preset = preset, desktopOnly = desktopOnly, apply = apply });
        }

        public static int Get(string key)
        {
            foreach (var o in Opts) if (o.key == key) return o.value;
            return 0;
        }

        // ------------------------------------------------------------------ aplicar / salvar
        /// <summary>Chamado pelo RenderSetup depois de montar a cena: lê o que foi salvo e aplica tudo.</summary>
        public static void LoadAndApply()
        {
            Build();
            if (Mobile && PlayerPrefs.GetInt(Prefix + "versao", 0) < MobileDefaultsVersion)
            {
                foreach (var o in Opts) PlayerPrefs.DeleteKey(Prefix + o.key);
                PlayerPrefs.SetInt(Prefix + "versao", MobileDefaultsVersion);
                PlayerPrefs.Save();
            }
            foreach (var o in Opts)
            {
                o.value = o.def;
                if (o.key == "res")
                {
                    string s = PlayerPrefs.GetString(Prefix + "res", "");
                    for (int i = 0; i < resolutions.Count; i++)
                        if (s == resolutions[i].x + "x" + resolutions[i].y) o.value = i;
                }
                else o.value = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + o.key, o.def), 0, o.names.Length - 1);
            }
            foreach (var o in Opts) Safe(o);
            Changed?.Invoke();
        }

        public static void Set(Opt o, int v)
        {
            o.value = Mathf.Clamp(v, 0, o.names.Length - 1);
            Safe(o);
            Save(o);
            Changed?.Invoke();
        }

        static void Safe(Opt o)
        {
            try { o.apply?.Invoke(o.value); }
            catch (Exception e) { Debug.Log($"[KxMotos] Gráfico: não deu para aplicar \"{o.label}\": {e.Message}"); }
        }

        static void Save(Opt o)
        {
            if (o.key == "res")
            {
                var r = resolutions[o.value];
                PlayerPrefs.SetString(Prefix + "res", r.x + "x" + r.y);
            }
            else PlayerPrefs.SetInt(Prefix + o.key, o.value);
            PlayerPrefs.Save();
        }

        /// <summary>Predefinição atual (0..3) ou -1 se o jogador mexeu em algo (Personalizado).</summary>
        public static int CurrentPreset()
        {
            for (int p = 0; p < 4; p++)
            {
                bool all = true;
                foreach (var o in Opts)
                    if (o.preset != null && o.value != Mathf.Min(o.preset[p], o.names.Length - 1)) { all = false; break; }
                if (all) return p;
            }
            return -1;
        }

        public static void ApplyPreset(int p)
        {
            foreach (var o in Opts)
                if (o.preset != null) { o.value = Mathf.Min(o.preset[p], o.names.Length - 1); Save(o); }
            foreach (var o in Opts) if (o.preset != null) Safe(o);
            Changed?.Invoke();
        }

        public static void ResetDefaults()
        {
            foreach (var o in Opts) { o.value = o.def; Save(o); }
            foreach (var o in Opts) Safe(o);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ aplicações que juntam mais de uma opção
        static void ApplyScreen(int _)
        {
            if (Mobile || resolutions.Count == 0) return;
            var r = resolutions[Mathf.Clamp(Get("res"), 0, resolutions.Count - 1)];
            int m = Get("mode");
            var mode = m == 0 ? FullScreenMode.FullScreenWindow : m == 1 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed;
            if (Screen.width != r.x || Screen.height != r.y || Screen.fullScreenMode != mode)
                Screen.SetResolution(r.x, r.y, mode);
        }

        static void ApplyAA(int _)
        {
            int aa = Get("aa");
            int msaa = Get("msaa");
            // TAA não funciona junto com MSAA
            int samples = aa == 3 ? 1 : msaa == 0 ? 1 : msaa == 1 ? 2 : msaa == 2 ? 4 : 8;
            RS?.SetUrp("msaaSampleCount", samples);
            if (Cam != null)
            {
                Cam.allowMSAA = samples > 1;
                var d = Cam.GetUniversalAdditionalCameraData();
                d.antialiasing = aa == 0 ? AntialiasingMode.None : aa == 1 ? AntialiasingMode.FastApproximateAntialiasing
                    : aa == 2 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.TemporalAntiAliasing;
                d.antialiasingQuality = AntialiasingQuality.High;
            }
        }
    }
}
