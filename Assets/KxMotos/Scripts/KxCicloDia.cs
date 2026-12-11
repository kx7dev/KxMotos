using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Ciclo de dia e noite (criado pelo KxVisualRuntime). Só aparência: nada de física.
    ///  - Sol: nasce às 6 h a leste, passa ao norte e se põe às 18 h; o caminho é calibrado para que às 15h30 o sol
    ///    fique exatamente onde o mapa/jogo já o colocavam (o visual de tarde de antes continua igual).
    ///  - Céu (KxMotos/CeuCiclo): HDRI de dia girado junto com o sol, horizonte quente no nascer/pôr, noite com
    ///    estrelas e lua. A luz ambiente e o reflexo do céu acompanham (atualizados a cada poucos segundos).
    ///  - Noite: a mesma luz direcional vira a lua (azulada e fraca); as luminárias dos postes acendem (todas brilham;
    ///    as mais perto da câmera iluminam a rua de verdade), as janelas das casas acendem (KxSuperficieRealista, _KxNoite)
    ///    e a moto ganha a luz do farol (obedece ao botão de farol).
    ///  - Menu de gráficos (grupo DIA E NOITE): horário (passa sozinho, manhã, tarde, pôr do sol, noite) e duração do dia.
    /// </summary>
    public class KxCicloDia : MonoBehaviour
    {
        public static KxCicloDia Instance { get; private set; }
        /// <summary>Hora do dia, 0..24.</summary>
        public static float Hora = 15.5f;
        /// <summary>Índice em NomesHorario: 0 passa sozinho; os outros fixam a hora (horasFixas).</summary>
        public static int Modo;
        public static readonly string[] NomesHorario = { "Passa sozinho", "Amanhecer", "Manhã", "Meio-dia", "Tarde", "Pôr do sol", "Noite", "Madrugada" };
        /// <summary>Minutos reais para um dia inteiro (a noite passa duas vezes mais rápido).</summary>
        public static float MinutosPorDia = 48f;
        static readonly float[] horasFixas = { 0f, 6.4f, 9f, 12.5f, 15.5f, 18.05f, 22.5f, 3f };

        /// <summary>Menu de gráficos (Horário): troca na hora, com luz ambiente e reflexo do céu recalculados.</summary>
        public static void DefinirModo(int v)
        {
            Modo = Mathf.Clamp(v, 0, horasFixas.Length - 1);
            if (Modo > 0) Hora = horasFixas[Modo];
            if (Instance != null && Instance.isActiveAndEnabled) Instance.ForcarAtualizacao();
        }
        /// <summary>Hora fixada por ferramenta/teste (fotos de conferência); negativa = segue o menu.</summary>
        public static float HoraFixa = -1f;
        /// <summary>0 = dia, 1 = noite (para outros sistemas: painel, sons...).</summary>
        public static float Noite { get; private set; }
        /// <summary>Direção da Lua (mundo), para câmeras e efeitos.</summary>
        public static Vector3 DirLua { get; private set; } = Vector3.up;

        static readonly int idNoite = Shader.PropertyToID("_KxNoite");

        Light sol;
        float solIntensidade0 = 1.4f, azimute0, elevMax = 70f, desvioAzimute;
        Material ceu;
        ReflectionProbe ceuProbe;
        float proxAmbiente, proxProbe, ultimaNoiteAmbiente = -1f, ultimaHoraAmbiente = -99f;
        Color neblinaDia;
        // luz assada do mapa (APV com oclusão do céu, só PC): força da luz do céu e vieses contra vazamento
        Volume apvVolume; ProbeVolumesOptions apvOpcoes;

        // postes
        readonly List<Vector3> luminarias = new List<Vector3>();
        readonly List<Vector2> rumosLuminaria = new List<Vector2>();
        GameObject brilhoGo;
        readonly List<Light> luzesPoste = new List<Light>();
        Material brilhoMat;
        float proxPostes; int nLuzesPoste; string mapaDosPostes;

        // reflection probes assados do mapa (foram assados de dia: à noite refletiriam céu claro)
        readonly List<ReflectionProbe> probesMapa = new List<ReflectionProbe>();

        // farol da moto
        Light farol; MotoController motoFarol; Vector3 farolLocal = new Vector3(0f, .95f, .9f); float proxFarol;

        public static void Criar(GameObject dono)
        {
            if (Instance != null) return;
            Instance = dono.AddComponent<KxCicloDia>();
        }

        void Start()
        {
            bool mobile = Application.isMobilePlatform;
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional && l.enabled) { sol = l; break; }
            if (sol != null)
            {
                solIntensidade0 = sol.intensity;
                // calibra o caminho do sol: às 15h30 ele fica onde o jogo já o colocava
                Vector3 d = -sol.transform.forward;
                float e0 = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
                azimute0 = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                elevMax = Mathf.Clamp(e0 / Mathf.Sin(Mathf.PI * (15.5f - 6f) / 12f), 35f, 82f);
                desvioAzimute = azimute0 - AzimuteBase(15.5f);
            }
            // céu: mesmo HDRI do jogo (o KxVisualRuntime já trocou para o 4K no PC)
            var hdri = RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_MainTex") ? RenderSettings.skybox.GetTexture("_MainTex") : null;
            var modelo = Resources.Load<Material>("Visual/kx_ceu_ciclo");
            if (modelo != null && hdri != null)
            {
                ceu = new Material(modelo) { name = "CeuCiclo (jogo)" };
                ceu.SetTexture("_MainTex", hdri);
                RenderSettings.skybox = ceu;
            }
            var probeGo = GameObject.Find("ReflexoCeu");
            if (probeGo != null) probeGo.TryGetComponent(out ceuProbe);
            // a caixa do reflexo do céu cobre o mapa inteiro, o mar incluído (fora dela o reflexo padrão é o céu de dia)
            if (ceuProbe != null) ceuProbe.size = new Vector3(20000f, 4000f, 20000f);
            if (!mobile)
            {
                var vgo = new GameObject("KxApvOpcoes");
                vgo.transform.SetParent(transform, false);
                apvVolume = vgo.AddComponent<Volume>();
                apvVolume.isGlobal = true; apvVolume.priority = 50f;
                var perfil = ScriptableObject.CreateInstance<VolumeProfile>();
                apvOpcoes = perfil.Add<ProbeVolumesOptions>(true);
                // sondas a cada 4,5 m: viés proporcional à distância entre elas (o escuro de dentro dos prédios não vaza
                // para a parede de fora) e um pouco de ruído para esconder a grade
                apvOpcoes.scaleBiasWithMinProbeDistance.Override(true);
                apvOpcoes.normalBias.Override(.33f);
                apvOpcoes.viewBias.Override(.15f);
                apvOpcoes.samplingNoise.Override(.2f);
                apvVolume.sharedProfile = perfil;
            }
            neblinaDia = RenderSettings.fogColor;
            nLuzesPoste = mobile ? 4 : 24;
            Hora = HoraFixa >= 0f ? HoraFixa : Modo > 0 ? horasFixas[Modo] : Hora;
            Atualizar(0f, true);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(idNoite, 0f);
        }

        // ------------------------------------------------------------------ tempo
        void Update()
        {
            float dt = Time.deltaTime;
            if (HoraFixa >= 0f) Hora = HoraFixa;
            else if (Modo > 0)
                Hora = horasFixas[Mathf.Clamp(Modo, 0, horasFixas.Length - 1)];
            else
            {
                float velocidade = 24f / Mathf.Max(1f, MinutosPorDia * 60f);   // horas de jogo por segundo
                bool noiteFunda = Hora >= 19f || Hora < 5f;
                Hora += dt * velocidade * (noiteFunda ? 2f : 1f);
                if (Hora >= 24f) Hora -= 24f;
            }
            Atualizar(dt, false);
        }

        /// <summary>Recalcula tudo agora (luz ambiente e reflexo do céu incluídos).</summary>
        public void ForcarAtualizacao() => Atualizar(0f, true);

        static float AzimuteBase(float h) => 90f - Mathf.Clamp01((h - 6f) / 12f) * 180f;   // leste → norte → oeste

        static Vector3 Direcao(float azimute, float elevacao)
        {
            float a = azimute * Mathf.Deg2Rad, e = elevacao * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        void Atualizar(float dt, bool forcar)
        {
            // sol: elevação positiva entre 6 h e 18 h; negativa à noite (para o céu saber o quanto escureceu)
            float frac = (Hora - 6f) / 12f;
            float elev = elevMax * Mathf.Sin(Mathf.PI * frac);
            if (frac < 0f || frac > 1f) elev = -Mathf.Min(18f, 60f * Mathf.Min(Mathf.Abs(frac < 0f ? frac : frac - 1f), 1f));
            float az = AzimuteBase(Hora) + desvioAzimute;
            if (frac > 1f) az = AzimuteBase(18f) + desvioAzimute;
            if (frac < 0f) az = AzimuteBase(6f) + desvioAzimute;
            Vector3 dirSol = Direcao(az, elev);

            float noite = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1f, -9f, elev));
            float crepusculo = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 20f, Mathf.Abs(elev)));
            Noite = noite;
            Shader.SetGlobalFloat(idNoite, noite);

            // lua: do lado oposto, mais alta no meio da noite
            float fracNoite = Hora >= 18f ? (Hora - 18f) / 12f : (Hora + 6f) / 12f;
            Vector3 dirLua = Direcao(az + 180f + 20f, 18f + 37f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(fracNoite)));
            DirLua = dirLua;

            if (sol != null)
            {
                // de dia é o sol; quando ele some no horizonte a mesma luz vira a lua (troca com brilho zero)
                float luzSol = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.5f, 8f, elev));
                float luzLua = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-5f, -12f, elev)) * .42f;
                bool ehLua = luzSol <= 0.001f;
                Vector3 d = ehLua ? dirLua : dirSol;
                sol.transform.rotation = Quaternion.LookRotation(-d, Vector3.up);
                Color quente = new Color(1f, .62f, .36f), tarde = new Color(1f, .955f, .885f);
                sol.color = ehLua ? new Color(.62f, .72f, 1f) : Color.Lerp(quente, tarde, Mathf.InverseLerp(2f, 30f, elev));
                sol.intensity = ehLua ? solIntensidade0 * luzLua : solIntensidade0 * luzSol;
                sol.shadowStrength = ehLua ? .75f : 1f;
                sol.enabled = sol.intensity > .002f;
            }

            if (ceu != null)
            {
                // giro do HDRI: o sol impresso na foto fica no rumo do sol de verdade (nuvens iluminadas do lado certo)
                float azHdri = Mathf.Atan2(-0.3775f, 0.5547f) * Mathf.Rad2Deg;          // sol do HDRI: atan2(z, x)
                float azMundo = Mathf.Atan2(dirSol.z, dirSol.x) * Mathf.Rad2Deg;
                ceu.SetFloat("_Rotation", azHdri - azMundo);
                ceu.SetVector("_SolDir", dirSol);
                ceu.SetVector("_LuaDir", dirLua);
                // o céu continua claro até o sol sumir e escurece no crepúsculo (até -9°)
                ceu.SetFloat("_Exposure", elev > 0f ? Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(0f, 14f, elev)) : Mathf.Lerp(.55f, .1f, Mathf.InverseLerp(0f, -9f, elev)));
                ceu.SetColor("_Tint", Color.Lerp(Color.white, new Color(1f, .78f, .62f), crepusculo * .55f));
                ceu.SetFloat("_HorizonteForca", crepusculo * .85f);
                ceu.SetFloat("_Noite", noite);
                // céu real: hora sideral pela hora do jogo (por volta das 22 h o centro da Via Láctea fica alto, como
                // numa noite de inverno no Sudeste); a latitude fica no material (-23,5°, São Paulo)
                ceu.SetFloat("_KxLST", Mathf.Repeat(Hora - 4.2f, 24f));
                Color corSol = (elev > 0f ? Color.Lerp(new Color(1f, .5f, .2f), new Color(1f, .93f, .82f), Mathf.InverseLerp(0f, 25f, elev)) : new Color(1f, .4f, .15f)) * 45f;
                ceu.SetColor("_SolCor", corSol);
            }

            // neblina acompanha o céu
            Color neblinaPor = new Color(.78f, .55f, .42f), neblinaNoite = new Color(.025f, .032f, .05f);
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(neblinaDia, neblinaPor, crepusculo * .7f), neblinaNoite, noite);
            // o céu da noite é quase preto: a luz ambiente é compensada (brilho da cidade e da lua no céu)
            RenderSettings.ambientIntensity = Mathf.Lerp(1f + .8f * crepusculo, 3.2f, noite);
            // reflexo padrão (fora de qualquer probe): é o céu de dia; à noite quase some
            RenderSettings.reflectionIntensity = Mathf.Lerp(1f, .08f, noite);
            // APV: a oclusão do céu escurece becos e paredes viradas para prédios; sem a luz rebatida do sol
            // (que não é assada, porque o sol anda), o céu é reforçado para a sombra não ficar preta
            if (apvOpcoes != null) apvOpcoes.skyOcclusionIntensityMultiplier.Override(Mathf.Lerp(1.8f, 1.7f, noite));

            // luz ambiente e reflexo do céu: recalculados de tempos em tempos (não a cada quadro)
            float agora = Time.unscaledTime;
            bool mudou = Mathf.Abs(noite - ultimaNoiteAmbiente) > .02f || Mathf.Abs(Mathf.DeltaAngle(Hora * 15f, ultimaHoraAmbiente * 15f)) > 3f;
            if (forcar || (agora >= proxAmbiente && mudou))
            {
                proxAmbiente = agora + (Application.isMobilePlatform ? 6f : 3f);
                ultimaNoiteAmbiente = noite; ultimaHoraAmbiente = Hora;
                DynamicGI.UpdateEnvironment();
                if (ceuProbe != null && (forcar || agora >= proxProbe)) { proxProbe = agora + 8f; ceuProbe.RenderProbe(); }
            }

            float reflexo = Mathf.Lerp(1f, .06f, noite) * Mathf.Lerp(1f, .6f, crepusculo * (1f - noite));
            foreach (var rp in probesMapa) if (rp != null) rp.intensity = reflexo;

            AtualizarPostes(noite);
            AtualizarFarol(noite);
        }

        // ------------------------------------------------------------------ postes
        void CarregarPostes(int nLuzes)
        {
            luminarias.Clear(); rumosLuminaria.Clear();
            if (brilhoGo != null) Destroy(brilhoGo);
            foreach (var l in luzesPoste) if (l != null) Destroy(l.gameObject);
            luzesPoste.Clear();
            if (KxMapas.Atual != KxMapas.ProjetoGrau2) { Debug.Log($"[KxCicloDia] mapa {KxMapas.Atual}: sem lista de postes"); return; }
            var ta = Resources.Load<TextAsset>("Mapas/ProjetoGrau2_postes");
            if (ta == null) return;
            var inv = CultureInfo.InvariantCulture;
            // postes das regiões novas (favela Mineradora: Tools/Favela/blender_postes.py) ficam num arquivo próprio
            var extra = Resources.Load<TextAsset>("Mapas/ProjetoGrau2_postes_favela");
            foreach (var linha in (ta.text + "\n" + (extra != null ? extra.text : "")).Split('\n'))
            {
                if (linha.Length < 5 || linha[0] == '#') continue;
                var p = linha.Trim().Split(';');
                if (p.Length < 3) continue;
                luminarias.Add(new Vector3(float.Parse(p[0], inv), float.Parse(p[1], inv), float.Parse(p[2], inv)));
                rumosLuminaria.Add(p.Length >= 5 ? new Vector2(float.Parse(p[3], inv), float.Parse(p[4], inv)) : Vector2.zero);
            }
            var cor = new Color(1f, .76f, .46f);   // vapor de sódio (o laranja dos postes de rua)
            for (int i = 0; i < nLuzes; i++)
            {
                var go = new GameObject("LuzPoste " + i);
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                // luminária pública: o facho é jogado para a rua (o poste fica na calçada), não reto para baixo
                l.type = LightType.Spot; l.spotAngle = 124f; l.innerSpotAngle = 70f; l.range = 40f;
                l.color = cor; l.intensity = 0f; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
                go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                l.enabled = false;
                luzesPoste.Add(l);
            }
            Debug.Log($"[KxCicloDia] mapa {KxMapas.Atual}: {luminarias.Count} luminárias, {nLuzes} luzes de poste");
            // brilho das luminárias: uma malha só com uma "lente" acesa embaixo de cada uma (uma chamada de desenho)
            var modelo = Resources.Load<Material>("Visual/kx_brilho_poste");
            if (modelo == null || luminarias.Count == 0) return;
            brilhoMat = new Material(modelo);
            var vs = new List<Vector3>(); var ts = new List<int>();
            for (int i = 0; i < luminarias.Count; i++)
            {
                // a lente fica logo abaixo da carcaça (o ponto medido é a parte de baixo da cabeça)
                Vector3 c = luminarias[i] + Vector3.down * .025f;
                Vector3 f = rumosLuminaria[i].sqrMagnitude > .01f ? new Vector3(rumosLuminaria[i].x, 0f, rumosLuminaria[i].y).normalized : Vector3.forward;
                Vector3 r = Vector3.Cross(Vector3.up, f);
                Vector3 ex = f * .26f, ez = r * .13f, ey = Vector3.up * .035f;
                int o = vs.Count;
                // caixinha achatada (8 vértices, 12 triângulos)
                for (int k = 0; k < 8; k++) vs.Add(c + ((k & 1) == 0 ? -ex : ex) + ((k & 2) == 0 ? -ez : ez) + ((k & 4) == 0 ? -ey : ey));
                int[] q = { 0,1,3, 0,3,2,  4,6,7, 4,7,5,  0,4,5, 0,5,1,  2,3,7, 2,7,6,  0,2,6, 0,6,4,  1,5,7, 1,7,3 };
                foreach (int k in q) ts.Add(o + k);
            }
            var malha = new Mesh { name = "BrilhoPostes", indexFormat = vs.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            malha.SetVertices(vs); malha.SetTriangles(ts, 0); malha.RecalculateBounds();
            brilhoGo = new GameObject("BrilhoPostes");
            brilhoGo.transform.SetParent(transform, false);
            brilhoGo.AddComponent<MeshFilter>().sharedMesh = malha;
            var mr = brilhoGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = brilhoMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            brilhoGo.SetActive(false);
        }

        readonly List<(float d, int i)> ordem = new List<(float, int)>();
        void AtualizarPostes(float noite)
        {
            // a lista vem do mapa: carrega quando ele termina de abrir (e de novo se trocar de mapa)
            if (KxMapas.Pronto && mapaDosPostes != KxMapas.Atual)
            {
                mapaDosPostes = KxMapas.Atual; CarregarPostes(nLuzesPoste);
                probesMapa.Clear();
                foreach (var rp in FindObjectsByType<ReflectionProbe>())
                    if (rp.mode != ReflectionProbeMode.Realtime) probesMapa.Add(rp);
            }
            if (luminarias.Count == 0) return;
            float acesas = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .7f, noite));
            if (brilhoGo != null)
            {
                if (brilhoGo.activeSelf != acesas > .01f) brilhoGo.SetActive(acesas > .01f);
                if (acesas > .01f) brilhoMat.SetColor("_BaseColor", new Color(1f, .66f, .34f) * (6f * acesas));   // vapor de sódio
            }
            var cam = Camera.main;
            if (cam == null) return;
            if (Time.unscaledTime >= proxPostes)
            {
                proxPostes = Time.unscaledTime + .4f;
                ordem.Clear();
                Vector3 c = cam.transform.position;
                for (int i = 0; i < luminarias.Count; i++) ordem.Add(((luminarias[i] - c).sqrMagnitude, i));
                ordem.Sort((a, b) => a.d.CompareTo(b.d));
                for (int k = 0; k < luzesPoste.Count; k++)
                {
                    var l = luzesPoste[k];
                    bool usa = k < ordem.Count && ordem[k].d < 160f * 160f;
                    if (usa)
                    {
                        int i = ordem[k].i;
                        Vector2 r = rumosLuminaria[i];
                        // facho inclinado 35° para o lado do braço (a rua); sem rumo conhecido, reto para baixo
                        Vector3 dir = r.sqrMagnitude > .01f ? (Vector3.down * .819f + new Vector3(r.x, 0f, r.y).normalized * .574f) : Vector3.down;
                        l.transform.SetPositionAndRotation(luminarias[i] + Vector3.down * .1f, Quaternion.LookRotation(dir, Vector3.up));
                    }
                    l.enabled = usa && acesas > .01f;
                }
            }
            foreach (var l in luzesPoste) if (l.enabled) l.intensity = 320f * acesas;
        }

        // ------------------------------------------------------------------ farol
        /// <summary>Frente da moto no espaço do leanPivot: z máximo das peças (sem piloto, partículas e efeitos) e altura
        /// média das peças da frente. Devolve o ponto do farol 12 cm à frente disso.</summary>
        static bool MedirFrente(MotoController moto, out Vector3 local)
        {
            Transform lp = moto.leanPivot != null ? moto.leanPivot : moto.transform;
            local = new Vector3(0f, .95f, .9f);
            float zMax = float.MinValue;
            var cantos = new List<Vector3>(256);
            var ys = new List<(float z, float y)>(256);
            foreach (var r in moto.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.gameObject.layer == 2 || r.GetComponentInParent<Rider>() != null) continue;
                var b = r.localBounds;
                if (b.size.sqrMagnitude < 1e-6f || b.size.magnitude > 6f) continue;
                for (int k = 0; k < 8; k++)
                {
                    var c = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    var l = lp.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (l.z > zMax) zMax = l.z;
                    ys.Add((l.z, l.y));
                }
            }
            if (zMax == float.MinValue || zMax > 4f) return false;
            float soma = 0f; int n = 0;
            foreach (var (z, y) in ys) if (z > zMax - .35f) { soma += y; n++; }
            float yFrente = n > 0 ? Mathf.Clamp(soma / n, .55f, 1.3f) : .95f;
            local = new Vector3(0f, yFrente, zMax + .12f);
            return true;
        }

        void AtualizarFarol(float noite)
        {
            var moto = KxGame.Instance != null ? KxGame.Instance.LocalMoto : null;
            // as motos com conjunto óptico próprio têm o facho na KxIluminacaoMoto; este é só para as demais
            var ilum = moto != null ? moto.GetComponent<KxIluminacaoMoto>() : null;
            bool ligar = moto != null && (ilum == null || !ilum.TemFarol) && noite > .08f && MotoVisual.HeadlightOn && moto.EngineOn;
            if (farol == null)
            {
                if (!ligar) return;
                var go = new GameObject("LuzFarol");
                go.transform.SetParent(transform, false);
                farol = go.AddComponent<Light>();
                farol.type = LightType.Spot; farol.spotAngle = 58f; farol.innerSpotAngle = 26f; farol.range = 90f;
                farol.color = new Color(1f, .97f, .92f);
                farol.shadows = Application.isMobilePlatform ? LightShadows.None : LightShadows.Soft;
                farol.shadowNearPlane = .6f;
                farol.renderMode = LightRenderMode.ForcePixel;
            }
            farol.enabled = ligar;
            if (!ligar) return;
            // ponto do farol: medido na própria moto (recalculado ao trocar de moto). A luz sai À FRENTE da parte mais
            // avançada da moto, na altura da frente: nunca de dentro da carenagem ou do para-brisa (lá ela estourava,
            // com a luz forte a poucos centímetros das peças) e o facho não acerta a própria moto.
            // (a troca de moto reaproveita o mesmo MotoController e só troca o modelo: mede de novo a cada 3 s)
            if (motoFarol != moto || Time.unscaledTime >= proxFarol)
            {
                motoFarol = moto; proxFarol = Time.unscaledTime + 3f;
                if (!MedirFrente(moto, out farolLocal)) farolLocal = new Vector3(0f, .95f, 1.4f);
            }
            Transform piv = moto.leanPivot != null ? moto.leanPivot : moto.transform;
            Vector3 frente = piv.forward;
            Vector3 pos = piv.TransformPoint(farolLocal);
            // farol alto (tecla J / botão; KxMotoEletronica): facho mais alto, mais fechado e mais longo
            bool alto = KxMotoEletronica.FarolAltoLocal;
            farol.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Quaternion.AngleAxis(alto ? 1.5f : 5f, piv.right) * frente, piv.up));
            farol.spotAngle = alto ? 46f : 58f; farol.innerSpotAngle = alto ? 18f : 26f; farol.range = alto ? 160f : 90f;
            farol.intensity = (alto ? 520f : 280f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .5f, noite));
        }
    }
}
