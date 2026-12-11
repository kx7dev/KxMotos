using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Iluminação das motos: faróis, DRL/posição, setas, lanterna, freio e luz da placa — um sistema por moto, com a
    /// tecnologia de cada modelo real (ArtSources/Iluminacao/referencias.md).
    ///  • Lentes: cada conjunto óptico é a própria lente do modelo (Resources/Optica, assada por KxOpticaMedir) com o
    ///    shader KxMotos/Optica, que modela o interior em 3D. Ligada ou apagada, dá para ver refletor, LEDs e lâmpadas.
    ///  • Luzes reais: farol baixo e alto com a fotometria num cookie (corte do baixo), setas, lanterna/freio e placa.
    ///    Ficam presas na lente: seguem guidão, inclinação, suspensão e grau.
    ///  • Estado: vem da KxMotoEletronica (a mesma fase do pisca do painel OLED), da ignição e dos freios.
    ///  • Perfil: KxPerfilLuz, um por moto. Os conjuntos da oficina (KxKitsLuz) trocam o desenho da lente, os segmentos e as
    ///    luzes, sem mexer em malha de moto.
    ///  Convivência dos estados, da maior para a menor prioridade: parada de emergência > alerta > seta; lampejo acende só o
    ///  alto; alto soma ao baixo; DRL/posição cedem ao farol conforme o perfil; freio soma à lanterna e nunca apaga a seta;
    ///  luz de curva só com o farol baixo aceso.
    /// Desempenho: um orçamento global decide quais motos têm luz de verdade (a sua sempre; as outras pela distância); as
    /// demais ficam só com a lente acesa. Materiais só são atualizados quando visíveis e quando algo muda.
    /// </summary>
    [DefaultExecutionOrder(1010)]
    public class KxIluminacaoMoto : MonoBehaviour
    {
        /// <summary>Ferramentas de medição desligam o sistema para ver o modelo como veio.</summary>
        public static bool Desligado;

        [Serializable]
        public class Lampada
        {
            public int moto, sentido, lado, parte, sub, tris; public string nome, layout, slot, variante, pai, fonte, malha;
            public Vector4 m0, m1, m2, l0, l1; public Vector3 centro, tamanho;
        }
        [Serializable] public class ListaLampadas { public Lampada[] lampadas; }

        static readonly Color KelvinLed = new Color(.90f, .95f, 1f), Halogeno = new Color(1f, .74f, .46f);
        static readonly Color Ambar = new Color(1f, .42f, .04f), Vermelho = new Color(1f, .03f, .015f);
        public static KxPerfilLuz FichaDe(int tipo) => KxPerfilLuz.Para(tipo);

        // ------------------------------------------------------------------ fotometria (cookies gerados uma vez)
        const int HalogenoBaixo = 0, LedAssimetrico = 1, LedSimetrico = 2, AltoLed = 3, AltoHalogeno = 4, FachoCurva = 5;
        const float AnguloBaixo = 84f, AnguloAlto = 52f;
        static readonly Texture2D[] cookies = new Texture2D[6];
        static Texture2D Cookie(int tipo)
        {
            if (cookies[tipo] != null) return cookies[tipo];
            const int N = 256;
            var px = new Color32[N * N];
            float tg = Mathf.Tan((tipo == AltoLed || tipo == AltoHalogeno ? AnguloAlto : AnguloBaixo) * .5f * Mathf.Deg2Rad);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float h = Mathf.Atan((x + .5f - N / 2f) / (N / 2f) * tg) * Mathf.Rad2Deg, v = Mathf.Atan((y + .5f - N / 2f) / (N / 2f) * tg) * Mathf.Rad2Deg;
                    float i = Fotometria(tipo, h, v);
                    // a borda do cookie é sempre preta: o círculo do spot nunca aparece
                    float r = new Vector2(x - N / 2f + .5f, y - N / 2f + .5f).magnitude / (N / 2f);
                    i *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.78f, .98f, r));
                    // textura sRGB: grava com a curva para ter passos finos no escuro
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.LinearToGammaSpace(i)) * 255f);
                    px[y * N + x] = new Color32(b, b, b, b);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true, false) { name = "KxFacho" + tipo, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            t.SetPixels32(px); t.Apply(true, true);
            return cookies[tipo] = t;
        }

        static float Sino(float a, float s) => Mathf.Exp(-a * a / (2f * s * s));

        /// <summary>Intensidade relativa do facho (0..1) na direção h (graus, direita +) e v (graus, cima +).</summary>
        static float Fotometria(int tipo, float h, float v)
        {
            if (tipo == FachoCurva)
            {
                // luz de curva: mancha larga de 15 a 25 m, com corte no horizonte (Honda R&D Technical Review 32-2)
                float b = -.8f - v;
                return Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.6f, .9f, b)) * (.62f * Sino(h, 9f) * Mathf.Exp(-Mathf.Max(0f, b) / 4.2f) + .22f * Sino(h, 18f) * Mathf.Exp(-Mathf.Max(0f, b) / 9f)));
            }
            if (tipo >= AltoLed)
            {
                float f = tipo == AltoHalogeno ? 1.25f : 1f;
                return Mathf.Clamp01(.74f * Sino(h, 4.6f * f) * Sino(v - .3f, 2.6f * f) + .20f * Sino(h, 12f) * Sino(v, 4.6f) + .035f * Sino(h, 17f) * Sino(v + 4f, 8f));
            }
            // farol baixo: corte ~1% abaixo do horizonte; assimétrico = sobe 15° do lado direito (mão direita, Brasil)
            float corte = -.65f;
            if (tipo != LedSimetrico && h > 0f) corte += Mathf.Min(Mathf.Tan(15f * Mathf.Deg2Rad) * h, 2.2f);
            float borda = tipo == HalogenoBaixo ? .75f : .32f;
            float abaixo = corte - v;
            float passa = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-borda, borda, abaixo));
            float d = Mathf.Max(0f, abaixo);
            float centro = .72f * Sino(h - (tipo == LedSimetrico ? 0f : 1.5f), 7.5f) * Mathf.Exp(-d / 2.6f);
            float largo = .24f * Sino(h, 19f) * Mathf.Exp(-d / 6f);
            float perto = .030f * Sino(h, 26f) * Mathf.Exp(-d / 17f);
            float i = (centro + largo + perto) * passa + .0045f * Sino(h, 16f) * Sino(v, 9f);      // um resto de luz acima do corte
            if (tipo == HalogenoBaixo) i *= .92f + .08f * Mathf.Cos(h * 1.9f) * Mathf.Cos(v * 2.3f);  // gomos do refletor
            return Mathf.Clamp01(i);
        }

        // ------------------------------------------------------------------ dados das lentes
        static Lampada[] todas; static Material modelo;
        static readonly int idA = Shader.PropertyToID("_KxA"), idB = Shader.PropertyToID("_KxB"), idTom = Shader.PropertyToID("_KxTom"), idC = Shader.PropertyToID("_KxC"), idD = Shader.PropertyToID("_KxD"), idE = Shader.PropertyToID("_KxE");
        static Lampada[] Todas()
        {
            if (todas == null)
            {
                var t = Resources.Load<TextAsset>("Optica/lampadas");
                todas = t != null ? JsonUtility.FromJson<ListaLampadas>(t.text).lampadas : new Lampada[0];
                modelo = Resources.Load<Material>("Optica/kx_optica");
            }
            return todas;
        }

        /// <summary>Material de uma lente (usado também pelas ferramentas). "Lente" no nome faz o KxAcabamentoMoto não mexer nele.</summary>
        public static Material CriarMaterial(Lampada l) => CriarMaterial(l, l.layout);
        /// <summary>Volume (LeanPivot) das lentes de que um slot de luz trata: a câmera da oficina enquadra por ele.</summary>
        public static Bounds Regiao(int tipo, MotoSlot slot)
        {
            var b = new Bounds(new Vector3(0f, .9f, .6f), Vector3.one * .2f); bool tem = false;
            foreach (var l in Todas())
            {
                if (l.moto != tipo || l.variante != "" && l.variante != "original") continue;
                if (slot == MotoSlot.LuzLanterna ? l.sentido > 0 || l.nome.StartsWith("seta") : slot == MotoSlot.LuzSetas ? l.sentido < 0 || !l.nome.StartsWith("seta") : !l.nome.StartsWith("farol")) continue;
                if (tem) b.Encapsulate(l.centro); else { b = new Bounds(l.centro, Vector3.one * .1f); tem = true; }
            }
            return b;
        }
        static Material CriarMaterial(Lampada l, string layout)
        {
            Todas(); if (modelo == null) return null;
            var m = new Material(modelo) { name = "Lente Optica " + l.malha };
            m.shaderKeywords = new[] { "KXL_" + layout };
            if (layout == "SETA_FITA") m.SetVector(idE, new Vector4(l.tamanho.x * .5f - 4f, Mathf.Max(1.2f, l.tamanho.y * .5f - 1.6f), 0f, 0f));
            m.SetVector("_KxL0", l.l0); m.SetVector("_KxL1", l.l1);
            m.SetVector("_KxM0", l.m0); m.SetVector("_KxM1", l.m1); m.SetVector("_KxM2", l.m2);
            return m;
        }

        public static KxIluminacaoMoto Garantir(MotoController m)
        {
            if (m == null || Desligado) return null;
            var p = m.GetComponent<KxIluminacaoMoto>();
            return p != null ? p : m.gameObject.AddComponent<KxIluminacaoMoto>();
        }

        // ------------------------------------------------------------------ em jogo
        sealed class Ativa { public Lampada l; public bool farol, seta; public MeshRenderer r; public Renderer fonte; public Material m; public Vector4 a, b, c, d; public string layout; public Light luz, luz2; public bool quebrada; public int tris; }

        MotoController moto; KxMotoEletronica ele; MotoMontagem montagem; KxPerfilLuz ficha;
        readonly List<Ativa> ativas = new List<Ativa>();
        /// <summary>Luz das peças modeladas para a oficina (farol redondo, lanterna de LED): difusor com emissão e luz real.</summary>
        sealed class Auxiliar { public Renderer r; public Material m, original; public int sub; public bool frente; public Light luz, luz2; public float nivel = -1f; }
        readonly List<Auxiliar> auxiliares = new List<Auxiliar>();
        public int Auxiliares => auxiliares.Count;
        void MontarAuxiliares()
        {
            foreach (var r in moto.leanPivot.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.GetComponentInParent<PecaInstalada>() == null) continue;
                var ms = r.sharedMaterials; int i = Array.FindIndex(ms, x => x != null && x.name.StartsWith("kx_ref_luz_")); if (i < 0) continue;
                bool frente = ms[i].name.Contains("frente"); var orig = ms[i]; var m = new Material(orig); ms[i] = m; r.sharedMaterials = ms; var x = new Auxiliar { r = r, m = m, original = orig, sub = i, frente = frente };
                var c = r.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(i).bounds.center; var pai = new GameObject("KxLuzAuxiliar").transform; pai.SetParent(r.transform, false); pai.localPosition = c;
                if (frente)
                {
                    x.luz = NovaLuz(pai, LightType.Spot, KelvinLed, 70f); x.luz.spotAngle = AnguloBaixo; x.luz.innerSpotAngle = AnguloBaixo - 1f; x.luz.cookie = Cookie(LedSimetrico); x.luz.transform.localPosition = Vector3.forward * .06f;
                    x.luz2 = NovaLuz(pai, LightType.Spot, KelvinLed, 140f); x.luz2.spotAngle = AnguloAlto; x.luz2.innerSpotAngle = AnguloAlto - 1f; x.luz2.cookie = Cookie(AltoLed); x.luz2.transform.localPosition = Vector3.forward * .06f;
                }
                else { x.luz = NovaLuz(pai, LightType.Point, Vermelho, 3.2f); x.luz.transform.localPosition = Vector3.back * .09f; }
                auxiliares.Add(x);
            }
        }
        void AtualizarAuxiliares(float fator, float brilho)
        {
            foreach (var x in auxiliares)
            {
                if (x.r == null) continue; bool ver = x.r.enabled && x.r.gameObject.activeInHierarchy; float perto = Mathf.Lerp(.35f, 1f, fator);
                float n = x.frente ? pos * .45f + baixo * 1.6f + alto * 1.2f : lant * .55f + freio * 1.9f;
                if (Mathf.Abs(n * brilho - x.nivel) > .01f) { x.nivel = n * brilho; x.m.SetColor("_EmissionColor", (x.frente ? KelvinLed : new Color(1f, .015f, .008f)) * (x.nivel * (x.frente ? 2.6f : 2.2f))); }
                if (x.frente) { Ligar(x.luz, ver && nivelLuz >= 1 ? baixo * IntensidadeBaixo * .85f * fator : 0f); Ligar(x.luz2, ver && nivelLuz >= 1 ? alto * IntensidadeAlto * .9f * fator : 0f); }
                else Ligar(x.luz, ver && nivelLuz >= 1 ? (lant * .05f + freio * .18f) * perto : 0f);
            }
        }
        Light luzPlaca; Transform raizPlaca;
        int tipoMontado = int.MinValue, assinatura; float proximaConferencia;
        // conjuntos da oficina ("original" = de fábrica)
        string kFarol = "original", kSetas = "original", kLanterna = "original", kPartida = "original";
        bool esperaPartida; float partidaAntes = 99f, desligadoAntes = 99f;
        bool Sequencial => kSetas == "seq" || kSetas == "seq_drl";
        // luz de curva: estágios ligados por lado (com histerese), nível suave e a luz única que serve aos dois lados
        int estagioE, estagioD; float curvaE, curvaD, inclinacaoSuave; Light luzCurva; bool temCurva;
        // canais já com a inércia da lâmpada
        float baixo, alto, pos, setaE, setaD, setaDiantE, setaDiantD, lant, freio, brancaE, brancaD, varredura = 1f, sequencia = 1f;
        bool lampadaFarol, lampadaSeta, lampadaTras;   // farol halógeno (de fábrica ou da frente alternativa instalada)
        int nivelLuz;   // 0 = só a lente; 1 = farol e freio; 2 = tudo

        static readonly List<KxIluminacaoMoto> todasMotos = new List<KxIluminacaoMoto>();
        static float proximoOrcamento;

        void Awake() { moto = GetComponent<MotoController>(); ele = KxMotoEletronica.Garantir(moto); }
        void OnEnable() => todasMotos.Add(this);
        void OnDisable()
        {
            todasMotos.Remove(this);
            foreach (var a in ativas) { if (a.luz != null) a.luz.enabled = false; if (a.luz2 != null) a.luz2.enabled = false; }
            foreach (var x in auxiliares) { if (x.luz != null) x.luz.enabled = false; if (x.luz2 != null) x.luz2.enabled = false; }
            if (luzPlaca != null) luzPlaca.enabled = false;
            if (luzCurva != null) luzCurva.enabled = false;
        }
        void OnDestroy() => Limpar();

        bool Local => KxGame.Instance != null && KxGame.Instance.LocalMoto == moto;

        void Limpar()
        {
            foreach (var a in ativas) { if (a.m != null) Destroy(a.m); if (a.r != null) Destroy(a.r.gameObject); }
            ativas.Clear();
            foreach (var x in auxiliares) { if (x.r != null) { var ms = x.r.sharedMaterials; if (x.sub < ms.Length) { ms[x.sub] = x.original; x.r.sharedMaterials = ms; } } if (x.luz != null) Destroy(x.luz.transform.parent.gameObject); if (x.m != null) Destroy(x.m); }
            auxiliares.Clear();
            if (raizPlaca != null) Destroy(raizPlaca.gameObject);
            raizPlaca = null; luzPlaca = null;
            if (luzCurva != null) Destroy(luzCurva.gameObject); luzCurva = null;
        }

        // resumo do que está montado, sem alocar (roda 4 vezes por segundo em cada moto)
        int Assinar()
        {
            unchecked
            {
                int h = moto.tipoModelo * 31 + (moto.modeloPG2 ? 7 : 3);
                if (montagem != null)
                    foreach (var x in montagem.Slots)
                        if (x.tipo != MotoSlot.Escape && x.tipo != MotoSlot.Bagagem && x.tipo != MotoSlot.Bolha) h = h * 16777619 ^ x.exibida.GetHashCode() ^ (x.suprimida ? 977 : 0);
                return h == 0 ? 1 : h;
            }
        }
        string Kit(MotoSlot s) { var x = montagem != null ? montagem.Encontrar(s) : null; return x != null ? x.exibida : "original"; }

        /// <summary>Desenho do interior: o de fábrica ou o do conjunto instalado.</summary>
        string LayoutDe(Lampada l)
        {
            if (l.layout == "XJ6_FAROL" && kFarol == "projetor_drl") return "KIT_PROJ";
            if ((l.layout == "SETA_LAMPADA" || l.layout == "CG160_SETA") && kSetas != "original") return "SETA_LED";
            if (l.nome == "lanterna") return kLanterna == "led" ? "LANT_LED" : kLanterna == "integrada" ? "LANT_INT" : l.layout;
            return l.layout;
        }

        void Montar()
        {
            Limpar();
            tipoMontado = moto.tipoModelo; ficha = KxPerfilLuz.Para(tipoMontado);
            kFarol = Kit(MotoSlot.LuzFarol); kSetas = Kit(MotoSlot.LuzSetas); kLanterna = Kit(MotoSlot.LuzLanterna);
            string partidaNova = Kit(MotoSlot.LuzPartida); if (partidaNova != kPartida) { kPartida = partidaNova; esperaPartida = true; }   // instalar não anima: só a próxima partida
            bool ledNoFarol = kFarol == "led_h4" || kFarol == "projetor_drl";
            lampadaFarol = ficha.LampadaFarol && !ledNoFarol;
            lampadaSeta = ficha.LampadaSeta && kSetas == "original"; lampadaTras = ficha.LampadaTras && kLanterna != "led" && kLanterna != "integrada";
            if (moto.leanPivot == null) return;
            temCurva = ficha.CurvaDeFabrica || kFarol == "curva";
            foreach (var l in Todas())
            {
                if (l.moto != tipoMontado) continue;
                if (l.slot == "LuzFarol" && kFarol != l.variante) continue;   // lente de módulo da oficina
                if (l.slot != "" && l.slot != "LuzFarol" && montagem != null && Enum.TryParse(l.slot, out MotoSlot sl))
                {
                    var s = montagem.Encontrar(sl);
                    // a frente Spedy é só a carenagem: usa o farol original por trás dela
                    if (s != null && s.exibida != l.variante && !(l.variante == "original" && montagem.Particao != null) && !(s.exibida == "frente_spedy" && l.variante == "original")) continue;
                }
                Transform pai = Achar(l.pai), fonte = Achar(l.fonte);
                var malha = Resources.Load<Mesh>("Optica/" + l.malha);
                string layout = LayoutDe(l);
                var mat = malha != null && pai != null ? CriarMaterial(l, layout) : null;
                if (mat == null) { Debug.LogWarning($"[KxIluminacao] {l.malha}: peça não encontrada ({l.pai})"); continue; }
                var go = new GameObject("KxOptica_" + l.nome + (l.parte > 0 ? l.parte.ToString() : ""));
                go.layer = pai.gameObject.layer; go.transform.SetParent(pai, false);
                go.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
                var fr = fonte != null ? fonte.GetComponent<Renderer>() : null;
                if (montagem != null) fr = montagem.FonteDe(fr, l.sub, l.centro);   // a lente acompanha o pedaço de que faz parte
                if (fr != null) r.renderingLayerMask = fr.renderingLayerMask;
                if (l.layout == "H4") lampadaFarol = true;
                bool branca = l.nome.StartsWith("seta");
                mat.SetVector(idTom, branca || ledNoFarol ? (Vector4)KelvinLed : l.sentido > 0 && l.layout != "H4" ? (Vector4)ficha.Farol : Vector4.one);
                if (layout.StartsWith("LANT_")) mat.SetVector(idE, ficha.MedidaLanterna);
                var a = new Ativa { l = l, farol = l.nome.StartsWith("farol"), seta = branca, layout = layout, r = r, fonte = fr, m = mat, a = Vector4.one * -1f, tris = montagem != null ? montagem.TrisInteiros(fr, l.sub, l.tris) : l.tris };
                if (l.parte == 0) CriarLuzes(a);
                ativas.Add(a);
            }
            MontarAuxiliares();
            if (temCurva)
            {
                luzCurva = NovaLuz(moto.leanPivot, LightType.Spot, ficha.Farol, ficha.CurvaAlcance);
                luzCurva.name = "KxLuzCurva"; luzCurva.spotAngle = AnguloBaixo; luzCurva.innerSpotAngle = AnguloBaixo - 1f; luzCurva.cookie = Cookie(FachoCurva);
            }
            if (ficha.PlacaEm != Vector3.zero)
            {
                raizPlaca = new GameObject("KxLuzPlaca").transform;
                raizPlaca.SetParent(moto.leanPivot, false); raizPlaca.localPosition = ficha.PlacaEm;
                raizPlaca.localRotation = Quaternion.LookRotation(new Vector3(0f, -.94f, .34f), Vector3.forward);
                luzPlaca = NovaLuz(raizPlaca, LightType.Spot, ficha.Placa, .55f); luzPlaca.spotAngle = 130f; luzPlaca.innerSpotAngle = 60f;
            }
#if UNITY_EDITOR
            Debug.Log($"[KxIluminacao] moto {tipoMontado}: {ativas.Count} conjunto(s) óptico(s) [{assinatura}]");
#endif
        }

        Transform Achar(string caminho)
        {
            try { return MotoOficinaPerfil.Resolver(moto.leanPivot, caminho); } catch (Exception) { return null; }
        }

        /// <summary>Rabeta raspada no asfalto (RabetaDesgastavel corta a malha): se a lente foi embora, a luz também foi.</summary>
        static bool Quebrada(Ativa a)
        {
            if (a.fonte == null || a.tris <= 0) return false;
            Mesh m = a.fonte is SkinnedMeshRenderer s ? s.sharedMesh : a.fonte.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            return m != null && (a.l.sub >= m.subMeshCount || m.GetIndexCount(a.l.sub) / 3 < a.tris * .8f);
        }

        static Light NovaLuz(Transform pai, LightType tipo, Color cor, float alcance)
        {
            var go = new GameObject("Luz"); go.transform.SetParent(pai, false);
            var l = go.AddComponent<Light>();
            l.type = tipo; l.color = cor; l.range = alcance; l.shadows = LightShadows.None; l.enabled = false; l.intensity = 0f;
            return l;
        }

        // ponto e rumo da lâmpada (mm) no espaço da peça
        static void Posicionar(Transform t, Lampada l, Vector3 mm, Vector3 rumo)
        {
            var M = new Matrix4x4(); M.SetRow(0, l.m0); M.SetRow(1, l.m1); M.SetRow(2, l.m2); M.SetRow(3, new Vector4(0, 0, 0, 1));
            var i = M.inverse;
            t.localPosition = i.MultiplyPoint3x4(mm);
            t.localRotation = Quaternion.LookRotation(i.MultiplyVector(rumo) * 1e5f, i.MultiplyVector(Vector3.up) * 1e5f);
        }

        void CriarLuzes(Ativa a)
        {
            var l = a.l; var t = a.r.transform;
            float meio = l.lado != 0 ? -Mathf.Abs(l.centro.x) * 1000f : 0f;   // meio da moto visto de um conjunto lateral
            if (l.nome.StartsWith("farol"))
            {
                // um par baixo/alto por moto, no meio dos conjuntos (a BMW tem duas lentes: o facho sai entre elas)
                if (l.lado > 0) return;
                bool h4 = l.layout == "H4"; bool led = kFarol == "led_h4" || kFarol == "projetor_drl"; var cor = h4 ? Halogeno : led ? KelvinLed : ficha.Farol;
                a.luz = NovaLuz(t, LightType.Spot, cor, ficha.AlcanceBaixo);
                a.luz.spotAngle = AnguloBaixo; a.luz.innerSpotAngle = AnguloBaixo - 1f; a.luz.cookie = Cookie(h4 ? HalogenoBaixo : kFarol == "projetor_drl" ? LedAssimetrico : (int)ficha.CookieBaixo);
                Posicionar(a.luz.transform, l, new Vector3(meio, 0f, 60f), Vector3.forward);
                a.luz2 = NovaLuz(t, LightType.Spot, cor, ficha.AlcanceAlto);
                a.luz2.spotAngle = AnguloAlto; a.luz2.innerSpotAngle = AnguloAlto - 1f; a.luz2.cookie = Cookie(h4 ? AltoHalogeno : kFarol == "projetor_drl" ? AltoLed : (int)ficha.CookieAlto);
                Posicionar(a.luz2.transform, l, new Vector3(meio, 0f, 60f), Vector3.forward);
            }
            else if (l.nome.StartsWith("seta"))
            {
                a.luz = NovaLuz(t, LightType.Point, Ambar, 2.4f);
                Posicionar(a.luz.transform, l, new Vector3(0f, 0f, 38f), Vector3.forward);
            }
            else if (l.nome == "lanterna" || l.nome == "tras" || l.nome == "tras_e")
            {
                a.luz = NovaLuz(t, LightType.Point, Vermelho, 3.2f);
                Posicionar(a.luz.transform, l, new Vector3(meio, -10f, l.nome == "tras" ? 150f : 95f), Vector3.forward);
                // conjunto integrado (MV, Ducati, BMW): a seta traseira sai da mesma peça
                if (l.nome != "lanterna" || a.layout == "LANT_INT") { a.luz2 = NovaLuz(t, LightType.Point, Ambar, 2.4f); Posicionar(a.luz2.transform, l, new Vector3(0f, 0f, 60f), Vector3.forward); }
            }
        }

        static float Inercia(float atual, float alvo, bool lampada, float dt) =>
            !lampada ? alvo : Mathf.Lerp(atual, alvo, 1f - Mathf.Exp(-dt / (alvo > atual ? .022f : .045f)));   // ~50 ms / ~100 ms até 90%

        void Estado(float dt)
        {
            var f = ficha; var e = ele;
            bool ignicao = moto.EngineOn, demo = demoMoto == moto && Time.unscaledTime < demoAte;
            if (demo) dt = Time.unscaledDeltaTime;   // a oficina pode estar com o jogo pausado
            bool noite = KxCicloDia.Noite > .10f;
            // animação de partida e de desligar: só com o conjunto da oficina, e só quando a moto é ligada/desligada de verdade
            float partida = 1f; bool animando = false, apagando = false;
            if (e.TempoPartida < partidaAntes || e.TempoDesligado < desligadoAntes) esperaPartida = false;
            partidaAntes = e.TempoPartida; desligadoAntes = e.TempoDesligado;
            if (kPartida != "original" && !esperaPartida)
            {
                if (ignicao && e.TempoPartida < TempoAnimacao) { animando = true; partida = Mathf.SmoothStep(0f, 1f, (e.TempoPartida - .12f) / (TempoAnimacao - .25f)); }
                else if (!ignicao && e.TempoDesligado < TempoApagar) { apagando = true; partida = 1f - Mathf.SmoothStep(0f, 1f, e.TempoDesligado / TempoApagar); }
            }
            varredura = kPartida == "varredura" ? partida : 1f;
            float suave = kPartida == "suave" ? partida : 1f;

            bool farol = ignicao && !animando && e.TempoLigado > f.AtrasoFarol && e.FarolLigado;        // o farol acende depois da partida
            bool soDrl = f.DrlAutomatico && !noite && !e.FarolAlto;
            float aB = farol && !soDrl ? 1f : 0f, aA = ignicao && (farol && e.FarolAlto || e.Lampejo) ? 1f : 0f;
            bool viva = ignicao || apagando;
            float aP = !viva ? 0f : aB > 0f ? (f.DrlApagaDeNoite ? 0f : f.PosicaoComFarol) : 1f;
            float aL = viva ? 1f : 0f, aF = e.LuzFreio ? 1f : 0f, aE = e.PiscaEsq ? 1f : 0f, aD = e.PiscaDir ? 1f : 0f;
            bool usoE = e.SetaAtivaEsq, usoD = e.SetaAtivaDir;
            sequencia = e.SequenciaSeta;
            if (demo) Demonstracao(ref aB, ref aA, ref aP, ref aL, ref aF, ref aE, ref aD, ref usoE, ref usoD, ref suave, ref viva);

            baixo = Inercia(baixo, aB, lampadaFarol, dt); alto = Inercia(alto, aA, lampadaFarol, dt); pos = Inercia(pos, aP * suave, lampadaFarol, dt);
            lant = Inercia(lant, aL * suave, lampadaTras, dt); freio = Inercia(freio, aF, lampadaTras, dt);
            setaE = ApagaSeta(setaE, aE, dt); setaD = ApagaSeta(setaD, aD, dt);
            // setas dianteiras como luz de posição (âmbar na Twister, branca no conjunto com DRL): apagam enquanto a seta está em uso
            float meia = viva && kSetas != "seq_drl" ? f.SetaPosicao * suave : 0f, branca = viva && kSetas == "seq_drl" ? (noite ? .55f : 1f) * suave * varredura : 0f;
            setaDiantE = Mathf.Max(setaE, usoE ? 0f : meia); setaDiantD = Mathf.Max(setaD, usoD ? 0f : meia);
            brancaE = usoE ? 0f : branca; brancaD = usoD ? 0f : branca;
            Curva(dt, demo);
        }
        const float TempoAnimacao = 1.25f, TempoApagar = .7f;

        float ApagaSeta(float atual, float alvo, float dt) =>
            lampadaSeta ? Inercia(atual, alvo, true, dt) : alvo > atual || !Sequencial ? alvo : Mathf.MoveTowards(atual, alvo, dt / Mathf.Max(.005f, ficha.ApagarSequencia));

        /// <summary>
        /// Luz de curva: estágios pela inclinação lateral, com histerese e subida suave (valores no perfil; os da Adventure Sports
        /// são os da Honda: liga 12/20/28°, desliga 10/18/26°, 0,2 s). Só com o farol baixo aceso, andando e com as rodas no chão:
        /// empinada, salto e tombo não contam como curva. Nada aqui olha para a câmera.
        /// </summary>
        void Curva(float dt, bool demo)
        {
            if (!temCurva) { curvaE = curvaD = 0f; estagioE = estagioD = 0; return; }
            inclinacaoSuave = Mathf.Lerp(inclinacaoSuave, moto.InclinacaoCurva, 1f - Mathf.Exp(-dt / .08f));   // filtra vibração e piso ruim
            bool vale = baixo > .5f && moto.SpeedKmh >= ficha.CurvaVelMin && !moto.Crashed && moto.Grounded && moto.Wheelie < 8f;
            int n = Mathf.Min(ficha.CurvaLiga.Length, ficha.CurvaDesliga.Length);
            estagioD = vale ? Estagios(estagioD, inclinacaoSuave, n) : 0; estagioE = vale ? Estagios(estagioE, -inclinacaoSuave, n) : 0;
            float alvoE = n > 0 ? estagioE / (float)n : 0f, alvoD = n > 0 ? estagioD / (float)n : 0f;
            if (demo && demoSlot == MotoSlot.LuzFarol && kFarol == "curva") { float s = Mathf.PingPong(Time.unscaledTime * .6f, 2f) - 1f; alvoE = Mathf.Clamp01(-s * 1.3f); alvoD = Mathf.Clamp01(s * 1.3f); }
            float passo = dt / Mathf.Max(.02f, ficha.CurvaSobe) / Mathf.Max(1, n);
            curvaE = Mathf.MoveTowards(curvaE, alvoE, passo); curvaD = Mathf.MoveTowards(curvaD, alvoD, passo);
        }
        int Estagios(int atual, float graus, int n)
        {
            while (atual < n && graus >= ficha.CurvaLiga[atual]) atual++;
            while (atual > 0 && graus < ficha.CurvaDesliga[atual - 1]) atual--;
            return atual;
        }

        // ------------------------------------------------------------------ demonstração na oficina
        static MotoController demoMoto; static MotoSlot demoSlot; static float demoAte;
        /// <summary>A oficina mostra o conjunto funcionando com a moto desligada; vale só enquanto for chamada a cada quadro.</summary>
        public static void Demonstrar(MotoController m, MotoSlot slot) { demoMoto = m; demoSlot = slot; demoAte = Time.unscaledTime + .25f; }
        void Demonstracao(ref float aB, ref float aA, ref float aP, ref float aL, ref float aF, ref float aE, ref float aD, ref bool usoE, ref bool usoD, ref float suave, ref bool viva)
        {
            float t = Time.unscaledTime; viva = true; aP = 1f; aL = 1f; aB = aA = aF = aE = aD = 0f; usoE = usoD = false; suave = varredura = 1f;
            if (demoSlot == MotoSlot.LuzFarol) { float c = t % 6f; aB = c > 1.2f ? 1f : 0f; aA = c > 4.4f ? 1f : 0f; if (aB > 0f) aP = ficha.DrlApagaDeNoite ? 0f : ficha.PosicaoComFarol; }
            else if (demoSlot == MotoSlot.LuzPartida)
            {
                float c = t % 4f, p = c < 2.6f ? Mathf.SmoothStep(0f, 1f, c / TempoAnimacao) : 1f - Mathf.SmoothStep(0f, 1f, (c - 2.6f) / TempoApagar);
                if (kPartida == "varredura") varredura = p; else if (kPartida == "suave") suave = p; else { aP = aL = c < 2.6f ? 1f : 0f; viva = aP > 0f; }
                if (kPartida != "original" && c > 2.6f + TempoApagar) { aP = aL = 0f; viva = false; }
            }
            else
            {
                bool pisca = demoSlot == MotoSlot.LuzSetas || kLanterna == "integrada"; float c = Mathf.Repeat(t * ficha.FrequenciaSeta, 1f);
                if (pisca && t % 5f > 1.3f) { usoE = usoD = true; aE = aD = c < ficha.FracaoAcesa ? 1f : 0f; sequencia = Mathf.Clamp01(ficha.CurvaSequencia.Evaluate(c / ficha.FrequenciaSeta / ficha.DuracaoSequencia)); }
                if (demoSlot == MotoSlot.LuzLanterna) aF = t % 5f > 3.2f ? 1f : 0f;
            }
        }

        void LateUpdate()
        {
            if (moto == null) return;
            if (Time.unscaledTime >= proximaConferencia || moto.tipoModelo != tipoMontado)
            {
                proximaConferencia = Time.unscaledTime + .25f;
                if (montagem == null) montagem = GetComponent<MotoMontagem>();
                int s = Assinar();
                if (s != assinatura || ativas.Exists(a => a.r == null)) { assinatura = s; Montar(); }
                foreach (var a in ativas) a.quebrada = Quebrada(a);
            }
            if (ficha == null) return;
            Estado(Time.deltaTime);
            if (Time.unscaledTime >= proximoOrcamento) Orcamento();

            float noite = KxCicloDia.Noite;
            float brilho = Mathf.Lerp(1.15f, .62f, noite);                                  // adaptação do olho: dia claro x noite
            float fator = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.03f, .5f, noite));   // ao sol o facho some
            var cam = Camera.main; var olho = cam != null ? cam.transform.position : transform.position;
            float passos = Passos(Vector3.Distance(olho, transform.position));
            foreach (var a in ativas)
            {
                if (a.r == null) continue;
                bool ver = !a.quebrada && (a.fonte == null || a.fonte.enabled && a.fonte.gameObject.activeInHierarchy);
                if (a.r.enabled != ver) a.r.enabled = ver;
                if (ver && a.r.isVisible)
                {
                    bool frente = a.l.sentido > 0;
                    float se = frente ? setaDiantE : setaE, sd = frente ? setaDiantD : setaD;
                    // conjunto traseiro único: a seta esquerda e a direita vão separadas (o shader escolhe pelo lado)
                    var va = a.l.lado == 0 && !frente ? new Vector4(setaE, setaD, pos, 0f) : new Vector4(baixo, alto, pos, a.l.lado < 0 ? se : a.l.lado > 0 ? sd : 0f);
                    var vb = new Vector4(lant, freio, brilho, passos);
                    if (va != a.a || vb != a.b) { a.a = va; a.b = vb; a.m.SetVector(idA, va); a.m.SetVector(idB, vb); }
                    // sequência só nos conjuntos sequenciais; nos outros todos os segmentos acendem juntos
                    float sq = Sequencial || a.layout == "LANT_INT" ? sequencia : 1f;
                    bool modulo = a.layout == "CURVA";
                    var vc = new Vector4(!frente ? 0f : modulo && a.l.lado > 0 ? curvaD : curvaE, !frente || modulo ? 0f : curvaD, sq, sq);
                    var vd = new Vector4(varredura, frente && a.seta ? (a.l.lado < 0 ? brancaE : brancaD) : 0f, Transmissao(a), kFarol == "led_h4" ? 1f : 0f);
                    if (vc != a.c) { a.c = vc; a.m.SetVector(idC, vc); }
                    if (vd != a.d) { a.d = vd; a.m.SetVector(idD, vd); }
                }
                Luzes(a, ver, fator);
            }
            AtualizarAuxiliares(fator, brilho);
            LuzDeCurva(fator);
            if (luzPlaca != null) Ligar(luzPlaca, nivelLuz >= 2 && (montagem == null || montagem.TemPlaca) ? lant * .018f * fator : 0f);
        }

        // lente fumê da oficina: escurece a lente e tira um pouco da luz que sai
        float Transmissao(Ativa a) => a.farol ? (kFarol == "fume" ? .66f : 1f) : a.l.sentido < 0 && !a.seta && kLanterna == "fume" ? .58f : 1f;

        /// <summary>A luz de curva que ilumina a rua: sai do módulo do lado de dentro e aponta para dentro da curva, nivelada com o
        /// chão (o facho real é desenhado para a moto já inclinada). Uma luz só serve aos dois lados.</summary>
        void LuzDeCurva(float fator)
        {
            if (luzCurva == null) return;
            int lado = curvaD >= curvaE ? 1 : -1; float nivel = Mathf.Max(curvaE, curvaD);
            Ativa origem = null;
            foreach (var a in ativas) if (a.r != null && a.r.enabled && (a.layout == "CURVA" ? a.l.lado == lado : a.layout == "MV_FAROL")) origem = a;
            if (origem == null || nivelLuz < 2 || nivel < .01f) { luzCurva.enabled = false; return; }
            var cima = moto.transform.up; var rumo = Quaternion.AngleAxis(lado * ficha.CurvaRumo, cima) * moto.transform.forward;
            luzCurva.transform.SetPositionAndRotation(origem.r.bounds.center + rumo * .09f, Quaternion.LookRotation(rumo, cima));
            Ligar(luzCurva, nivel * IntensidadeCurva * ficha.CurvaFluxo * fator * (kFarol == "fume" ? .7f : 1f));
        }
        public static float IntensidadeCurva = 14000f;

        void Luzes(Ativa a, bool ver, float fator)
        {
            if (a.luz == null) return;
            if (!ver) { a.luz.enabled = false; if (a.luz2 != null) a.luz2.enabled = false; return; }
            float perto = Mathf.Lerp(.35f, 1f, fator);
            if (a.farol)
            {
                bool tem = nivelLuz >= 1;
                Ligar(a.luz, tem ? baixo * IntensidadeBaixo * Fluxo(ficha.Baixo) * fator : 0f);
                Ligar(a.luz2, tem ? alto * IntensidadeAlto * Fluxo(ficha.Alto) * fator : 0f);
                var sombra = Local && !Application.isMobilePlatform && Gfx.Get("shadows") >= 2 ? LightShadows.Soft : LightShadows.None;
                if (a.luz.shadows != sombra) { a.luz.shadows = sombra; a.luz.shadowNearPlane = .4f; a.luz.shadowStrength = .95f; }
            }
            else if (a.seta)
            {
                float s = a.l.lado < 0 ? (a.l.sentido > 0 ? setaDiantE : setaE) : (a.l.sentido > 0 ? setaDiantD : setaD);
                Ligar(a.luz, nivelLuz >= 2 ? s * (a.layout == "SETA_FITA" ? .07f : .13f) * perto : 0f);
            }
            else
            {
                Ligar(a.luz, nivelLuz >= 1 ? (lant * .04f + freio * .13f) * perto : 0f);
                if (a.luz2 == null) return;
                float s = Mathf.Max(setaE, setaD);
                Ligar(a.luz2, nivelLuz >= 2 ? s * .13f * perto : 0f);
                if (s < .01f) return;
                // a seta traseira acesa muda a luz de lado (no alerta fica no meio)
                float m = Mathf.Abs(a.l.centro.x) * 1000f, x = (setaD - setaE) * (a.l.lado < 0 ? m : a.l.tamanho.x * .42f);
                Posicionar(a.luz2.transform, a.l, new Vector3(a.l.lado < 0 ? -m - x : x, 0f, 60f), Vector3.forward);
            }
        }

        float Fluxo(float fabrica) => kFarol == "projetor_drl" ? 1.05f : kFarol == "led_h4" ? fabrica * 1.1f : kFarol == "fume" ? fabrica * .7f : fabrica;

        /// <summary>Intensidade de pico do facho (o cookie distribui). Ajustada pelas fotos da KxTesteIluminacao.</summary>
        public static float IntensidadeBaixo = 9500f, IntensidadeAlto = 20000f;

        static void Ligar(Light l, float i) { bool on = i > .002f; if (l.enabled != on) l.enabled = on; if (on) l.intensity = i; }

        static float Passos(float dist)
        {
            int maximo = Application.isMobilePlatform ? 26 : 56;
            return Mathf.Round(Mathf.Lerp(12f, maximo, Mathf.InverseLerp(22f, 3f, dist)));
        }

        /// <summary>Distribui as luzes reais: a moto local tem tudo; as outras, pela distância até a câmera.</summary>
        static void Orcamento()
        {
            proximoOrcamento = Time.unscaledTime + .2f;
            var cam = Camera.main; if (cam == null) return;
            bool cel = Application.isMobilePlatform; int q = Gfx.Get("lights");
            int comFarol = cel ? (q >= 2 ? 2 : 1) : q >= 4 ? 8 : q >= 2 ? 4 : 1, completas = cel ? (q >= 2 ? 1 : 0) : q >= 4 ? 4 : q >= 2 ? 2 : 1;
            var o = cam.transform.position;
            todasMotos.Sort((a, b) => Nota(a, o).CompareTo(Nota(b, o)));
            for (int i = 0; i < todasMotos.Count; i++)
            {
                float d = Nota(todasMotos[i], o);
                todasMotos[i].nivelLuz = d > 120f * 120f ? 0 : i < completas && d < 45f * 45f ? 2 : i < comFarol ? 1 : 0;
            }
        }
        static float Nota(KxIluminacaoMoto m, Vector3 o) => m.Local ? -1f : (m.transform.position - o).sqrMagnitude;

        // ------------------------------------------------------------------ conferência (ferramentas de teste)
        public string EstadoTexto() => $"conjuntos={ativas.Count} nivel={nivelLuz} baixo={baixo:0.00} alto={alto:0.00} pos={pos:0.00} setaE={setaE:0.00} setaD={setaD:0.00} lant={lant:0.00} freio={freio:0.00} curva={curvaE:0.00}/{curvaD:0.00} kits={kFarol},{kSetas},{kLanterna},{kPartida}";
        public IEnumerable<(Lampada l, MeshRenderer r)> Conjuntos() { foreach (var a in ativas) if (a.r != null) yield return (a.l, a.r); }
        public string Depurar(Lampada l) { var a = ativas.Find(x => x.l == l); return a == null ? "-" : $"quebrada={a.quebrada} fonte={(a.fonte != null ? a.fonte.name + " " + a.fonte.enabled : "-")}"; }
        public Vector3 CanaisFarol => new Vector3(baixo, alto, pos);
        public Vector2 CanaisTras => new Vector2(lant, freio);
        public Vector2 CanaisSeta => new Vector2(setaE, setaD);
        public Vector2 CanaisCurva => new Vector2(curvaE, curvaD);
        public Vector2 CanaisBrancas => new Vector2(brancaE, brancaD);
        public float Sequencia => sequencia;
        public float Varredura => varredura;
        public bool LuzDeCurvaAcesa => luzCurva != null && luzCurva.enabled;
        public IEnumerable<(Lampada l, string layout, Material m)> Opticas() { foreach (var a in ativas) if (a.r != null) yield return (a.l, a.layout, a.m); }
        public bool TemFarol => ativas.Exists(a => a.farol) || auxiliares.Exists(x => x.frente);
        public int NivelLuz => nivelLuz;
        public int LuzesAcesas() { int n = (luzPlaca != null && luzPlaca.enabled ? 1 : 0) + (LuzDeCurvaAcesa ? 1 : 0); foreach (var a in ativas) { if (a.luz != null && a.luz.enabled) n++; if (a.luz2 != null && a.luz2.enabled) n++; } return n; }
    }
}
