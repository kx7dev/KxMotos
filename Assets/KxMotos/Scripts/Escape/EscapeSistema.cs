using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Escapamento de uma moto: simulação térmica por região, metal quente, ar quente, vapor, gotas e fuligem, conforme a moto e
    /// o escapamento instalado. As bocas, o som e a contagem de eventos ficam no ExhaustFx; a combustão, no MotoController
    /// (EscapeCombustao). Nada cria renderer na moto: o metal quente é a malha da própria peça desenhada de novo
    /// (Graphics.RenderMesh), então oficina, desgaste e garagem continuam vendo só as peças reais.
    /// </summary>
    [DefaultExecutionOrder(1020)]
    public sealed class EscapeSistema : MonoBehaviour
    {
        public static readonly List<EscapeSistema> Todos = new List<EscapeSistema>();
        MotoController moto; KxMotoEletronica eletronica; int tipo = -1; string variante = "";
        public readonly EscapeTermica Termica = new EscapeTermica();
        public FichaEscape Ficha { get; private set; }
        public EfeitoEscape Efeito { get; private set; } = EfeitoEscape.Padrao;
        /// <summary>O que está gravado (e o que a sala vê); durante a prévia da oficina é diferente de Efeito.</summary>
        public EfeitoEscape EfeitoSalvo { get; private set; } = EfeitoEscape.Padrao;
        public UsoEscape Uso { get; private set; } = new UsoEscape();
        public MotoController Moto => moto;
        public int Revisao { get; private set; }
        public int Ordem { get; private set; }            // 0 = mais perto da câmera
        public float Distancia { get; private set; }
        public float CustoMs { get; private set; }
        public int MetaisDesenhados { get; private set; } public int Particulas => (vapor != null ? vapor.particleCount : 0) + (gotas != null ? gotas.particleCount : 0) + (graos != null ? graos.particleCount : 0);
        public EscapeChamas Chamas { get; private set; }
        /// <summary>Prévia da oficina: chama sem motor ligado, cor original para comparar.</summary>
        [System.NonSerialized] public bool CompararOriginal;

        public static EscapeSistema Garantir(MotoController m)
        {
            if (m == null) return null; var s = m.GetComponent<EscapeSistema>(); if (s == null) s = m.gameObject.AddComponent<EscapeSistema>(); return s;
        }
        void Awake() { moto = GetComponent<MotoController>(); Chamas = new EscapeChamas(this); Termica.Configurar(EscapeFichas.Para(0, "original").termico); Termica.Zerar(EscapeAmbiente.Temperatura); }
        void OnEnable() { Todos.Add(this); }
        void OnDisable() { Todos.Remove(this); Chamas?.Parar(); if (luzBrasa != null) luzBrasa.enabled = false; }
        void OnDestroy() { Salvar(); Chamas?.Destruir(); SoltarMetais(); }
        void OnApplicationPause(bool p) { if (p) Salvar(); }

        // ------------------------------------------------------------------ peça instalada
        string Instalada() { var s = moto.GetComponent<MotoMontagem>()?.Encontrar(MotoSlot.Escape); return s != null ? s.exibida : "original"; }

        /// <summary>Chamado quando a moto ou o escapamento muda: troca simulação, trajeto, cores e metal na hora.</summary>
        public void Atualizar(bool forcar = false)
        {
            if (moto == null) return; string v = Instalada(); bool outraMoto = moto.tipoModelo != tipo;
            if (!forcar && !outraMoto && v == variante) return;
            if (outraMoto) { Salvar(); tipo = moto.tipoModelo; if (!moto.remote) { EfeitoSalvo = Efeito = EfeitoEscape.Carregar(tipo); Uso = UsoEscape.Carregar(tipo); } else { Uso = new UsoEscape(); } Termica.Zerar(EscapeAmbiente.Temperatura); Chamas.Parar(); }
            bool pecaNova = !outraMoto && v != variante; Ficha = EscapeFichas.Para(tipo, v);
            Termica.Configurar(Ficha.termico, pecaNova && !EscapeFichas.Completo(v) && !EscapeFichas.Completo(variante), EscapeAmbiente.Temperatura);
            if (pecaNova && (EscapeFichas.Completo(v) || EscapeFichas.Completo(variante))) Termica.Zerar(EscapeAmbiente.Temperatura);   // sistema inteiro novo: frio
            variante = v;
            var ox = Uso.variante == v ? Uso.oxido : Padrao(); for (int i = 0; i < EscapeTermica.N; i++) Termica.Oxido[i] = ox[i];
            if (Uso.variante != v && moto.GetComponent<MotoMontagem>()?.EmPrevia != true) Uso = new UsoEscape { variante = v, oxido = ox, fuligem = v == "original" ? .35f : .12f };
            MontarMetal(); Revisao++;
        }
        /// <summary>Metal novo já amaciado: o coletor de qualquer moto que rodou tem o tom palha/dourado do inox.</summary>
        float[] Padrao()
        {
            var o = new float[EscapeTermica.N]; bool cat = Ficha.TemCatalisador; float[] b = { 330f, 385f, 345f, 330f, cat ? 400f : 320f, 300f, 0f, 250f, 0f, 0f, 0f }; for (int i = 0; i < o.Length; i++) o[i] = b[i]; return o;
        }
        void Salvar()
        {
            if (moto == null || moto.remote || tipo < 0 || Uso.variante != variante) return; for (int i = 0; i < EscapeTermica.N; i++) Uso.oxido[i] = Termica.Oxido[i]; Uso.Salvar(tipo);
        }
        public void DefinirEfeito(EfeitoEscape e, bool gravar)
        {
            Efeito = e.Limitado(); if (gravar || moto != null && moto.remote) EfeitoSalvo = Efeito; Revisao++; if (moto == null) return; moto.exhaust?.AtualizarSom(); if (gravar && !moto.remote) EfeitoEscape.Salvar(moto.tipoModelo, Efeito);
        }
        /// <summary>O remap (software da oficina) liga e desliga o mapa de pops: o perfil acompanha, sem dois donos do mesmo ajuste.</summary>
        public void SincronizarMapa(bool mapaPops)
        {
            if (moto == null || moto.remote || Efeito.UsaMapaPops == mapaPops) return; var e = Efeito; e.perfil = mapaPops ? EfeitoEscape.PopsBangs : EfeitoEscape.Fabrica; DefinirEfeito(e, true);
        }
        public void LimparMetal() { Uso.fuligem = .05f; for (int i = 0; i < EscapeTermica.N; i++) Termica.Oxido[i] = 0f; Salvar(); Revisao++; }

        // ------------------------------------------------------------------ combustão
        /// <summary>O mesmo evento move chama, luz, partículas, calor e fuligem (o som sai no ExhaustFx, no mesmo quadro).</summary>
        public void AoQueimar(in EventoEscape ev, IReadOnlyList<ExhaustFx.Boca> bocas, int soBoca, bool previa)
        {
            if (!previa) { Termica.Combustao(ev.energia * 620f * Mathf.Clamp(Ficha != null ? Ficha.termico.cilindrada : .6f, .12f, 1.1f)); Uso.fuligem = Mathf.Min(1f, Uso.fuligem + ev.energia * ev.riqueza * .0006f); }
            if (Distancia > EscapeQualidade.DistanciaChama && !previa) return;
            Chamas.Disparar(ev, bocas, soBoca, previa);
            if (ev.chama > .45f && ev.riqueza > .5f && Distancia < EscapeQualidade.DistanciaGases) EmitirGraos(ev, bocas, soBoca);
        }

        // ------------------------------------------------------------------ rede: 4 temperaturas em 4 bytes
        public uint EmpacotarCalor() { uint B(RegiaoEscape r) => (uint)Mathf.Clamp(Mathf.RoundToInt(Termica[r] / 4.5f), 0, 255); return B(RegiaoEscape.CurvaInicial) | B(RegiaoEscape.Catalisador) << 8 | B(RegiaoEscape.Camara) << 16 | B(RegiaoEscape.Ponteira) << 24; }
        bool recebeu; float tRecebido = -9f;
        /// <summary>A moto do amigo simula o próprio calor com o giro e a borboleta que chegam; isto só corrige a diferença.</summary>
        public void ReceberCalor(uint u)
        {
            float dt = Mathf.Min(1f, Time.time - tRecebido); tRecebido = Time.time; float k = recebeu ? 1f - Mathf.Exp(-dt / 2.5f) : 1f; recebeu = true;
            void A(int b, params RegiaoEscape[] rs) { float alvo = ((u >> b) & 255) * 4.5f, d = alvo - Termica[rs[0]]; foreach (var r in rs) Termica.T[(int)r] = Mathf.Clamp(Termica.T[(int)r] + d * k, 0f, 1150f); }
            A(0, RegiaoEscape.CurvaInicial, RegiaoEscape.Coletor, RegiaoEscape.Juncao); A(8, RegiaoEscape.Catalisador, RegiaoEscape.Intermediario); A(16, RegiaoEscape.Camara, RegiaoEscape.InteriorPonteira); A(24, RegiaoEscape.Ponteira);
        }

        // ------------------------------------------------------------------ quadro
        static float proximaOrdem; static Camera cam; float acumulado, tempoEstalido; double relogio;
        public static Camera Cam { get { if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main; return cam; } }

        void Update()
        {
            if (moto == null) return; Atualizar(); if (Ficha == null) return;
            if (eletronica == null) eletronica = KxMotoEletronica.Garantir(moto);
            float dt = Time.deltaTime; acumulado += dt; float passo = moto.remote ? .2f : .1f;
            if (acumulado < passo) return; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Termica.Simular(acumulado, Entrada()); acumulado = 0f;
            Condensar(passo);
            CustoMs = Mathf.Lerp(CustoMs, (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency, .1f);
        }

        EntradaTermica Entrada()
        {
            bool corte = moto.CorteDeIgnicaoNoEscape; int perfil = Efeito.PerfilMotor;
            return new EntradaTermica
            {
                ligado = moto.EngineOn && !moto.Guardada, rpm = moto.Rpm, corte = moto.RedlineRpm, acelerador = moto.Throttle,
                corteIgnicao = corte ? (moto.mods.athlon || moto.ajusteRemap.corteIgnicao ? .38f : .03f) : 0f, atraso = perfil == EfeitoEscape.PopsBangs ? (moto.Throttle < .1f ? 1f : .25f) : perfil == 1 ? .15f : 0f,
                velocidade = moto.SpeedKmh / 3.6f, vento = EscapeAmbiente.Vento.magnitude, ambiente = EscapeAmbiente.Temperatura, motor = eletronica != null ? eletronica.TempMotor : 85f, chuva = EscapeAmbiente.Chuva
            };
        }
        /// <summary>Estalidos por segundo do metal contraindo: aparecem quando ele esfria rápido, desligado. O som é do MotoSomVeiculo.</summary>
        public float Contracao => moto == null || moto.EngineOn ? 0f : Mathf.Clamp01((Termica[RegiaoEscape.CurvaInicial] - EscapeAmbiente.Temperatura - 70f) / 350f);

        void LateUpdate()
        {
            if (moto == null || Ficha == null || moto.exhaust == null) return;
            var c = Cam; relogio += Time.deltaTime;
            if (Time.unscaledTime >= proximaOrdem || Time.unscaledTime < proximaOrdem - 1f) Ordenar(c);
            if (c != null) Distancia = Vector3.Distance(c.transform.position, transform.position);
            bool visivel = !moto.Guardada && moto.exhaust.isActiveAndEnabled | variante == "nenhuma"; MetaisDesenhados = 0;
            if (!visivel) { Chamas.Parar(); if (luzBrasa != null) luzBrasa.enabled = false; return; }
            Chamas.Quadro(this, Efeito, CompararOriginal);
            if (Distancia < EscapeQualidade.DistanciaMetal && !moto.VisualEscondido) DesenharMetal(); else if (luzBrasa != null) luzBrasa.enabled = false;
            if (Distancia < EscapeQualidade.DistanciaGases && !moto.VisualEscondido) { DesenharArQuente(c); Gases(Time.deltaTime); }
        }
        static void Ordenar(Camera c)
        {
            proximaOrdem = Time.unscaledTime + .25f; if (c == null) return; var p = c.transform.position;
            Todos.Sort((a, b) => (a.moto != null && !a.moto.remote ? -1f : (a.transform.position - p).sqrMagnitude).CompareTo(b.moto != null && !b.moto.remote ? -1f : (b.transform.position - p).sqrMagnitude)); for (int i = 0; i < Todos.Count; i++) Todos[i].Ordem = i;
        }

        // ------------------------------------------------------------------ metal quente
        sealed class Metal { public Renderer r; public Mesh malha; public int[] subs; public bool[] frio; public LODGroup grupo; public float perto, longe; public bool propria; }
        readonly List<Metal> metais = new List<Metal>(); float proximaBusca; int pecasVistas;
        const int MaxSeg = 40; readonly Vector4[] segA = new Vector4[MaxSeg], segB = new Vector4[MaxSeg]; readonly float[] segR = new float[MaxSeg]; int nSeg; Vector3 centroQuente; Light luzBrasa;
        MaterialPropertyBlock mpb; static Material matCalor, matAr; static Mesh folha;
        static readonly int idT0 = Shader.PropertyToID("_KxT0"), idT1 = Shader.PropertyToID("_KxT1"), idT2 = Shader.PropertyToID("_KxT2"), idO0 = Shader.PropertyToID("_KxO0"), idO1 = Shader.PropertyToID("_KxO1"), idO2 = Shader.PropertyToID("_KxO2"),
            idMet = Shader.PropertyToID("_KxMet"), idFlash = Shader.PropertyToID("_KxFlash"), idA = Shader.PropertyToID("_KxSegA"), idB = Shader.PropertyToID("_KxSegB"), idR = Shader.PropertyToID("_KxSegR"), idN = Shader.PropertyToID("_KxNSeg"), idPeca = Shader.PropertyToID("_KxPeca"), idZona = Shader.PropertyToID("_KxZona"),
            idOnda = Shader.PropertyToID("_KxOnda"), idSubida = Shader.PropertyToID("_KxSubida");

        void MontarMetal()
        {
            nSeg = 0; foreach (var t in Ficha.trajeto) Segmentos(t);
            // ponteiras do catálogo de rua: o eixo sai da própria peça encaixada
            var slot = moto.GetComponent<MotoMontagem>()?.Encontrar(MotoSlot.Escape); var info = slot?.objeto != null ? slot.objeto.GetComponent<MotoPecaModelo>() : null;
            if (info != null && slot.objeto.GetComponent<EscapePeca>() == null)
            {
                Vector3 a = moto.leanPivot.InverseTransformPoint(info.transform.TransformPoint(info.entrada)), b = moto.leanPivot.InverseTransformPoint(info.transform.TransformPoint(info.saida)); float raio = Mathf.Max(.02f, Ficha.termico.silenciosoDiametro * .5f);
                var e = Vector3.Lerp(a, b, .18f); Segmentos(new TrechoEscape(false, raio * 1.1f, 5.6f, 7f, e.x, e.y, e.z, b.x, b.y, b.z)); if (nSeg > 0) { var h = (Vector3)segB[Mathf.Max(0, nSeg - 2)]; Segmentos(new TrechoEscape(false, .028f, 5f, 5.6f, h.x, h.y, h.z, a.x, a.y, a.z, e.x, e.y, e.z)); }
            }
            Vector3 soma = Vector3.zero; int n = 0; for (int i = 0; i < nSeg; i++) if (segA[i].w < 3.2f) { soma += (Vector3)segA[i]; n++; } centroQuente = n > 0 ? soma / n : new Vector3(0f, .3f, .2f);
            Buscar();
        }
        void Segmentos(TrechoEscape t)
        {
            float total = 0f; for (int i = 1; i < t.pontos.Length; i++) total += (t.pontos[i] - t.pontos[i - 1]).magnitude; float ac = 0f;
            for (int i = 1; i < t.pontos.Length && nSeg < MaxSeg; i++)
            {
                float l = (t.pontos[i] - t.pontos[i - 1]).magnitude; Vector4 a = t.pontos[i - 1], b = t.pontos[i]; a.w = Mathf.Lerp(t.regiaoInicio, t.regiaoFim, ac / total); ac += l; b.w = Mathf.Lerp(t.regiaoInicio, t.regiaoFim, ac / total); segA[nSeg] = a; segB[nSeg] = b; segR[nSeg++] = t.raio;
            }
        }
        void SoltarMetais() { foreach (var m in metais) if (m.propria && m.malha != null) Destroy(m.malha); metais.Clear(); }
        void Buscar()
        {
            SoltarMetais(); proximaBusca = Time.unscaledTime + 1.5f; pecasVistas = moto.leanPivot.childCount; var montagem = moto.GetComponent<MotoMontagem>(); var slot = montagem?.Encontrar(MotoSlot.Escape); var vistos = new HashSet<Renderer>();
            void Somar(Renderer r)
            {
                if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer) || !vistos.Add(r)) return; var sk = r as SkinnedMeshRenderer; var malha = sk != null ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; if (malha == null) return;
                // Brutale e Ducati vêm com a moto inteira em malha com ossos; o escapamento é rígido no quadro, então basta a pose de montagem
                if (sk != null) { malha = new Mesh { name = "Metal do escapamento", hideFlags = HideFlags.DontSave }; sk.BakeMesh(malha, true); }
                var mats = r.sharedMaterials; int n = Mathf.Min(mats.Length, malha.subMeshCount); var subs = new List<int>(); var frio = new List<bool>();
                for (int i = 0; i < n; i++)
                {
                    string m = mats[i] != null ? mats[i].name.ToLowerInvariant() : ""; if (m.Contains("borracha") || m.Contains("interior") && false) continue;
                    subs.Add(i); frio.Add(m.Contains("preto") || m.Contains("plast") || m.Contains("carbon") || m.Contains("aluminio") || m.Contains("black") || m.Contains("semibrilho"));
                }
                if (subs.Count == 0) { if (sk != null) Destroy(malha); return; } var novo = new Metal { r = r, malha = malha, subs = subs.ToArray(), frio = frio.ToArray(), perto = float.MaxValue, propria = sk != null };
                // o calor acompanha o nível de detalhe desenhado: com outra malha por cima, a superfície brigaria na profundidade
                var g = r.GetComponentInParent<LODGroup>(); if (g != null) { var ls = g.GetLODs(); for (int i = 0; i < ls.Length; i++) if (System.Array.IndexOf(ls[i].renderers, r) >= 0) { if (novo.grupo == null) { novo.grupo = g; if (i > 0) novo.perto = ls[i - 1].screenRelativeTransitionHeight; } novo.longe = ls[i].screenRelativeTransitionHeight; } }
                metais.Add(novo);
            }
            if (slot != null) { if (slot.objeto != null) foreach (var r in slot.objeto.GetComponentsInChildren<Renderer>()) Somar(r); else if (slot.exibida == "original") foreach (var r in slot.originais) Somar(r); }
            if (Ficha.coletores.Length > 0) foreach (var r in moto.leanPivot.GetComponentsInChildren<Renderer>()) { if (r.GetComponentInParent<Rider>() != null) continue; string p = MotoPecasSlots.Texto(r, moto.leanPivot) + "/"; foreach (var c in Ficha.coletores) if (p.Contains(c)) { Somar(r); break; } }
        }
        static float alturaBase;
        /// <summary>Mesma conta da Unity: fração da altura da tela ocupada pelo grupo, vezes o lodBias.</summary>
        static float Altura(LODGroup g) { var t = g.transform; float d = Vector3.Distance(cam.transform.position, t.TransformPoint(g.localReferencePoint)), e = Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Max(Mathf.Abs(t.lossyScale.y), Mathf.Abs(t.lossyScale.z))); return g.size * e * alturaBase / Mathf.Max(.01f, d); }

        void DesenharMetal()
        {
            if (Time.unscaledTime >= proximaBusca && pecasVistas != moto.leanPivot.childCount) Buscar();
            if (matCalor == null) { matCalor = EscapeRecursos.Novo("kx_escape_calor"); if (matCalor == null) return; }
            if (mpb == null) mpb = new MaterialPropertyBlock();
            var t = Termica.T; var o = Termica.Oxido; float quente = Mathf.Max(t[1], Mathf.Max(t[4], Mathf.Max(t[3], t[9])));
            // de dia o olho e a câmera estão adaptados à luz: o mesmo metal parece menos aceso do que à noite
            float noite = KxCicloDia.Noite, ganho = Mathf.Lerp(.14f, .40f, noite) * EscapeRecursos.Exposicao;
            mpb.SetVector(idT0, new Vector4(t[0], t[1], t[2], t[3])); mpb.SetVector(idT1, new Vector4(t[4], t[5], t[6], t[7])); mpb.SetVector(idT2, new Vector4(t[8], t[9], t[10], t[10]));
            mpb.SetVector(idO0, new Vector4(o[0], o[1], o[2], o[3])); mpb.SetVector(idO1, new Vector4(o[4], o[5], o[6], o[7])); mpb.SetVector(idO2, new Vector4(o[8], o[9], 0f, 0f));
            var gt = Ficha.termico; mpb.SetVector(idMet, new Vector4(gt.metalColetor.coloracao, gt.metalSilencioso.coloracao == 0 ? gt.metalPonteira.coloracao : gt.metalSilencioso.coloracao, Uso.fuligem, ganho)); mpb.SetVector(idFlash, Chamas.ClaraoInterno(CompararOriginal ? EfeitoEscape.Padrao : Efeito));
            mpb.SetVectorArray(idA, segA); mpb.SetVectorArray(idB, segB); mpb.SetFloatArray(idR, segR); mpb.SetFloat(idN, nSeg);
            var raiz = moto.leanPivot.worldToLocalMatrix; if (cam != null) alturaBase = .5f * QualitySettings.lodBias / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            for (int i = metais.Count - 1; i >= 0; i--)
            {
                var m = metais[i]; if (m.r == null) { if (m.propria) Destroy(m.malha); metais.RemoveAt(i); continue; }
                if (!m.r.enabled || !m.r.gameObject.activeInHierarchy || m.r.forceRenderingOff) continue; if (m.grupo != null && cam != null) { float h = Altura(m.grupo); if (h >= m.perto || h < m.longe) continue; } var l2w = m.r.localToWorldMatrix; mpb.SetMatrix(idPeca, raiz * l2w);
                for (int k = 0; k < m.subs.Length; k++)
                {
                    mpb.SetVector(idZona, new Vector4(m.frio[k] ? 1f : 0f, 0f, 0f, 0f));
                    var rp = new RenderParams(matCalor) { matProps = mpb, layer = 2, worldBounds = m.r.bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; Graphics.RenderMesh(rp, m.malha, m.subs[k], l2w); MetaisDesenhados++;
                }
            }
            // reflexo discreto do metal aceso nas peças ao lado
            bool brasa = EscapeQualidade.Reflexo && Ordem < 2 && quente > 600f;
            if (brasa && luzBrasa == null) { var g = new GameObject("Reflexo do metal quente") { layer = 2 }; g.transform.SetParent(moto.leanPivot, false); g.AddComponent<ExhaustFxMarca>(); luzBrasa = g.AddComponent<Light>(); luzBrasa.type = LightType.Point; luzBrasa.shadows = LightShadows.None; }
            if (luzBrasa != null)
            {
                luzBrasa.enabled = brasa; if (!brasa) return; EscapeTermica.CorpoNegro(quente, out float r, out float gg, out float b); float m = Mathf.Max(1e-4f, r); luzBrasa.color = new Color(1f, Mathf.Clamp01(gg / m), Mathf.Clamp01(b / m)).gamma;
                luzBrasa.transform.localPosition = centroQuente + new Vector3(0f, -.02f, .07f); luzBrasa.range = .55f; luzBrasa.intensity = Mathf.Min(.5f, Mathf.Pow(r, .80f) * .22f) * ganho;
            }
        }

        // ------------------------------------------------------------------ ar quente
        static MaterialPropertyBlock mpbAr; float Parado => 1f / (1f + Mathf.Pow(moto.SpeedKmh / 34f, 2f));
        public float ForcaArBoca { get; private set; } public float ForcaArMetal { get; private set; }
        void DesenharArQuente(Camera c)
        {
            float amb = EscapeAmbiente.Temperatura, vento = EscapeAmbiente.Vento.magnitude, calma = Parado / (1f + vento * .12f);
            // a refração cresce com a diferença de temperatura do gás e com a vazão; o metal parado também aquece o ar
            ForcaArBoca = Mathf.Clamp01((Termica.GasSaida - amb - 40f) / 420f) * Mathf.Clamp01(.25f + Termica.Vazao * 30f) * Mathf.Lerp(.35f, 1f, calma) * (moto.EngineOn ? 1f : 0f); ForcaArMetal = Mathf.Clamp01((.6f * Termica[RegiaoEscape.CurvaInicial] + .4f * Termica[RegiaoEscape.Catalisador] - amb - 90f) / 480f) * calma;
            if (c == null || EscapeQualidade.DistanciaGases <= 0f || ForcaArBoca < .02f && ForcaArMetal < .02f) return;
            if (matAr == null) { matAr = EscapeRecursos.Novo("kx_escape_ar"); if (matAr == null) return; }
            bool tela = EscapeQualidade.Tela; if (tela != matAr.IsKeywordEnabled("_KX_TELA")) { if (tela) matAr.EnableKeyword("_KX_TELA"); else matAr.DisableKeyword("_KX_TELA"); }
            matAr.SetFloat("_SrcB", tela ? (float)BlendMode.SrcAlpha : (float)BlendMode.DstColor); matAr.SetFloat("_DstB", tela ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.SrcColor);
            if (folha == null) { folha = new Mesh { name = "Folha de ar quente", vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 } }; folha.RecalculateBounds(); }
            float perto = Mathf.Clamp01((EscapeQualidade.DistanciaGases - Distancia) / 4f); var ar = (EscapeAmbiente.Vento - moto.BodyVelocity) * .25f;
            if (ForcaArBoca > .02f) { int n = Mathf.Min(moto.exhaust.Bocas.Count, Ordem == 0 ? 4 : 1); for (int i = 0; i < n; i++) { moto.exhaust.Pose(i, out var p, out var q); var f = q * Vector3.forward; float comp = .16f + .22f * ForcaArBoca; Folha(c, p + f * (comp * .42f + .015f) + Vector3.ClampMagnitude(ar * .05f, .2f) + Vector3.up * .02f, f * 1.2f + Vector3.up * .4f + ar * .3f, comp * .62f, comp, ForcaArBoca * perto, i * .31f); } }
            if (ForcaArMetal > .02f) { var p = moto.leanPivot.TransformPoint(centroQuente); Folha(c, p + Vector3.up * .10f + Vector3.ClampMagnitude(ar * .06f, .2f), Vector3.up + ar * .3f, .34f, .46f, ForcaArMetal * perto * .8f, 2.7f); }
        }
        void Folha(Camera c, Vector3 p, Vector3 sobe, float larg, float alt, float forca, float sem)
        {
            if (mpbAr == null) mpbAr = new MaterialPropertyBlock(); var olho = c.transform.position - p; var cima = Vector3.ProjectOnPlane(sobe, olho.normalized); if (cima.sqrMagnitude < 1e-5f) cima = c.transform.up; var q = Quaternion.LookRotation(-olho.normalized, cima.normalized);
            float vel = Mathf.Clamp(sobe.magnitude * .7f, .5f, 4f); mpbAr.SetVector(idOnda, new Vector4(forca, (float)(relogio % 400.0), sem, alt / larg)); mpbAr.SetVector(idSubida, new Vector4(0f, vel, 0f, 0f));
            var rp = new RenderParams(matAr) { matProps = mpbAr, layer = 2, worldBounds = new Bounds(p, Vector3.one * (alt * 1.5f)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; Graphics.RenderMesh(rp, folha, 0, Matrix4x4.TRS(p, q, new Vector3(larg, alt, 1f)));
        }

        // ------------------------------------------------------------------ vapor, gotas e grãos
        ParticleSystem vapor, gotas, graos; static Material matVapor, matGota, matGrao; float agua, accVapor, accGota;
        /// <summary>Água condensada no miolo (g): junta com a parede abaixo do ponto de orvalho do gás (~53 °C) e seca quando esquenta.</summary>
        public float Agua => agua; public float VaporVisivel { get; private set; }
        void Condensar(float dt)
        {
            float parede = Termica[RegiaoEscape.InteriorPonteira], amb = EscapeAmbiente.Temperatura, combust = Termica.Vazao * .064f * 1000f;   // g/s; gasolina gera ~1,4 g de água por grama
            if (moto.EngineOn && parede < 53f) agua = Mathf.Min(25f, agua + combust * 1.4f * Mathf.Clamp01((53f - parede) / 30f) * .35f * dt); if (parede > 60f) agua = Mathf.Max(0f, agua - (parede - 60f) * .010f * dt);
            // nuvem: só aparece com escape frio e ar frio ou úmido; motor quente em tarde quente não solta nada
            float frioAr = Mathf.Clamp01((27f - amb) / 16f) * Mathf.Clamp01((EscapeAmbiente.Umidade - .35f) / .4f); VaporVisivel = moto.EngineOn ? frioAr * Mathf.Clamp01(1f - (parede - 45f) / 90f) * Mathf.Clamp01(.35f + combust * 4f) : 0f;
        }
        void Gases(float dt)
        {
            if (VaporVisivel > .03f && moto.exhaust.Bocas.Count > 0)
            {
                Criar(ref vapor, "Vapor do escapamento", ref matVapor, false, .9f, EscapeQualidade.Particulas); accVapor += dt * Mathf.Lerp(4f, 16f, VaporVisivel) * Mathf.Clamp01(moto.Rpm / 2500f) * EscapeQualidade.Particulas / 36f;
                while (accVapor >= 1f) { accVapor -= 1f; moto.exhaust.Pose(Random.Range(0, moto.exhaust.Bocas.Count), out var p, out var q); var f = q * Vector3.forward; vapor.Emit(new ParticleSystem.EmitParams { position = p + f * .02f, velocity = moto.BodyVelocity * .35f + f * Random.Range(.7f, 1.5f) + EscapeAmbiente.Vento * .4f + Vector3.up * .15f + Random.insideUnitSphere * .12f, startSize = Random.Range(.05f, .10f), startLifetime = Random.Range(.5f, 1.1f), startColor = new Color(.86f, .88f, .9f, .11f * VaporVisivel), rotation = Random.Range(0f, 360f) }, 1); }
            }
            // chuva em metal quente: vapor sobe da peça
            if (EscapeAmbiente.Chuva > .05f && Termica[RegiaoEscape.Coletor] > 110f) { Criar(ref vapor, "Vapor do escapamento", ref matVapor, false, .9f, EscapeQualidade.Particulas); accVapor += dt * 9f * EscapeAmbiente.Chuva; while (accVapor >= 1f) { accVapor -= 1f; int i = Random.Range(0, Mathf.Max(1, nSeg)); var p = moto.leanPivot.TransformPoint(Vector3.Lerp(segA[i], segB[i], Random.value)); vapor.Emit(new ParticleSystem.EmitParams { position = p, velocity = Vector3.up * .5f + moto.BodyVelocity * .3f, startSize = .05f, startLifetime = .7f, startColor = new Color(.85f, .87f, .9f, .09f) }, 1); } }
            if (agua > 1.2f && moto.EngineOn && Termica[RegiaoEscape.InteriorPonteira] < 75f)
            {
                Criar(ref gotas, "Gotas de condensação", ref matGota, false, 1f, 12); accGota += dt * Mathf.Clamp(agua * .10f, .15f, 1.6f);
                while (accGota >= 1f) { accGota -= 1f; agua -= .05f; moto.exhaust.Pose(Random.Range(0, moto.exhaust.Bocas.Count), out var p, out var q); float rb = moto.exhaust.raioBoca; gotas.Emit(new ParticleSystem.EmitParams { position = p + q * new Vector3(0f, -rb * .9f, 0f), velocity = moto.BodyVelocity + q * Vector3.forward * (.05f + Termica.Vazao * 12f), startSize = Random.Range(.0022f, .0042f), startLifetime = .9f, startColor = new Color(.85f, .9f, .95f, .75f) }, 1); }
            }
        }
        void EmitirGraos(in EventoEscape ev, IReadOnlyList<ExhaustFx.Boca> bocas, int so)
        {
            // fuligem acesa: poucos grãos, só em queima rica e forte; não são as faíscas de metal no asfalto (ScrapeFx)
            if ((ev.semente & 7) > 3) return; Criar(ref graos, "Fuligem acesa", ref matGrao, true, .25f, 24); int n = 1 + (int)(ev.energia * 5f); var s = new System.Random(ev.semente);
            for (int i = 0; i < n; i++)
            {
                int b = so >= 0 ? so : s.Next(bocas.Count); moto.exhaust.Pose(b, out var p, out var q); float R() => (float)s.NextDouble() * 2f - 1f;
                graos.Emit(new ParticleSystem.EmitParams { position = p + q * new Vector3(R(), R(), 0f) * moto.exhaust.raioBoca * .6f, velocity = moto.BodyVelocity * .8f + q * new Vector3(R() * .9f, R() * .9f, 5f + 4f * (R() * .5f + .5f)), startSize = .0012f + .0012f * (R() * .5f + .5f), startLifetime = .10f + .16f * (R() * .5f + .5f), startColor = new Color(1f, .62f, .26f, .85f) }, 1);
            }
        }
        void Criar(ref ParticleSystem ps, string nome, ref Material mat, bool acesa, float gravidadeOuVida, int max)
        {
            if (ps != null) { if (!ps.isPlaying) ps.Play(false); return; }
            var g = new GameObject(nome) { layer = 2 }; g.transform.SetParent(transform, false); g.AddComponent<ExhaustFxMarca>(); ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = true; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; var e = ps.emission; e.enabled = false; var sh = ps.shape; sh.enabled = false; var cor = ps.colorOverLifetime; cor.enabled = true; var gr = new Gradient(); var tam = ps.sizeOverLifetime;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            if (nome[0] == 'V') { m.gravityModifier = -.015f; gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(0f, 1f) }); tam.enabled = true; tam.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .5f, 1f, 3.2f)); var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = .6f; lim.dampen = .12f; if (mat == null) { mat = KxShaders.NewParticle(false); mat.SetTexture("_BaseMap", EscapeRecursos.Nuvem); } }
            else if (nome[0] == 'G') { m.gravityModifier = 1f; gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .9f), new GradientAlphaKey(0f, 1f) }); var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.quality = ParticleSystemCollisionQuality.Low; col.lifetimeLoss = 1f; col.collidesWith = ~(1 << 2); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .006f; r.lengthScale = 1.1f; if (mat == null) { mat = KxShaders.NewParticle(false); mat.SetTexture("_BaseMap", TexturasEfeito.Faisca); } }
            else { m.gravityModifier = .35f; gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, .42f, .16f), .5f), new GradientColorKey(new Color(.6f, .12f, .04f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0f, 1f) }); var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 1f; lim.dampen = .18f; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .0035f; r.lengthScale = 1f; if (mat == null) { mat = KxShaders.NewParticle(true); mat.SetTexture("_BaseMap", TexturasEfeito.Faisca); mat.SetColor("_BaseColor", new Color(2.2f, 1.7f, 1.2f, 1f)); } }
            cor.color = gr; r.sharedMaterial = mat; ps.Play(false);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { Todos.Clear(); cam = null; proximaOrdem = 0f; matCalor = matAr = matVapor = matGota = matGrao = null; folha = null; mpbAr = null; EscapeAmbiente.Chuva = 0f; }
    }

    /// <summary>Marca objetos dos efeitos: as varreduras de peças da moto os ignoram.</summary>
    public sealed class ExhaustFxMarca : MonoBehaviour { }
}
