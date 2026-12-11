using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Painel OLED das motos: cada moto ganha uma (ou duas) telas que ocupam a face frontal INTEIRA da carcaça do
    /// painel, sem moldura — a malha da tela foi medida no próprio modelo (Editor/KxPainelOLEDMedir → Resources/
    /// PainelOLED/tela_MM_K) e a carcaça da S1000 RR foi remodelada para ter a frente plana. A interface de cada moto é
    /// desenhada pelo shader KxMotos/PainelOLED (vetorial, em milímetros) com os dados reais do MotoController e da
    /// KxMotoEletronica. Criado pelo KxVisualRuntime para todas as motos da cena (a sua e as dos amigos online).
    ///
    /// Desempenho: um material por tela (SRP Batcher), os valores só são enviados quando a tela está visível, sem
    /// RenderTexture e sem textura de interface (só o atlas SDF de 2 MB, compartilhado). Funciona igual no PC e no iOS.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class KxPainelOLED : MonoBehaviour
    {
        /// <summary>Ferramentas de medição desligam o painel para ver a moto como veio do modelo.</summary>
        public static bool Desligado;

        [Serializable] public class Tela { public int moto, indice; public string caminho, peca, malha; public float largura, altura; }
        [Serializable] public class ListaTelas { public Tela[] telas; }

        // palavra-chave do layout de cada tela (moto, índice)
        static readonly Dictionary<(int, int), string> Layouts = new Dictionary<(int, int), string>
        {
            [(0, 0)] = "KXO_XJ6_LCD", [(0, 1)] = "KXO_XJ6_TACO", [(3, 0)] = "KXO_CB500X", [(4, 0)] = "KXO_TWISTER",
            [(5, 0)] = "KXO_S1000RR", [(6, 0)] = "KXO_BRUTALE", [(7, 0)] = "KXO_AFRICA_LCD", [(7, 1)] = "KXO_AFRICA_TFT", [(8, 0)] = "KXO_DUCATI", [(9, 0)] = "KXO_CG160",
        };
        static readonly string[] TodasPalavras = { "KXO_XJ6_LCD", "KXO_XJ6_TACO", "KXO_CB500X", "KXO_TWISTER", "KXO_S1000RR", "KXO_BRUTALE", "KXO_AFRICA_TFT", "KXO_AFRICA_LCD", "KXO_DUCATI", "KXO_CG160" };
        // peças do modelo original que ficavam na frente do visor ("telas ao vivo" vazias do jogo de origem)
        static readonly Dictionary<int, string[]> Esconder = new Dictionary<int, string[]>
        {
            [6] = new[] { "Object_80", "Object_208", "Object_8", "Object_10", "Object_12" },   // vidro e os dois mostradores impressos do modelo
            [3] = new[] { "Object_95" },
            [4] = new[] { "Object_385", "Object_381", "Object_383" },   // placa do LCD original (números em relevo) e as lâmpadas antigas
            [9] = new[] { "cg_tela" },   // superfície de referência do mostrador: a tela é a mesma malha
            [8] = new[] { "Object_86", "Object_88" },   // a tela antiga inteira: ficava logo atrás da nova
        };

        static ListaTelas lista;
        static Material modelo;
        const int Blocos = 11;
        static readonly int[] Ids = new int[Blocos];

        /// <summary>Corte e marcha lenta de cada moto (só para a prévia no editor; no jogo vem do MotoController).</summary>
        public static void Ficha(int moto, out float corte, out float lenta)
        {
            switch (moto)
            {
                case 3: corte = 9200; lenta = 1300; break;
                case 4: corte = 9000; lenta = 1400; break;
                case 5: corte = 14600; lenta = 1300; break;
                case 6: corte = 14200; lenta = 1350; break;
                case 7: corte = 8500; lenta = 1250; break;
                case 8: corte = 14500; lenta = 1350; break;
                case 9: corte = 9500; lenta = 1400; break;
                default: corte = 11650; lenta = 1300; break;
            }
        }

        /// <summary>Configura um material do painel para a tela (moto, índice).</summary>
        public static void ConfigurarMaterial(Material m, int moto, int indice, float largura, float altura)
        {
            foreach (var k in TodasPalavras) m.DisableKeyword(k);
            if (Layouts.TryGetValue((moto, indice), out var kw)) m.EnableKeyword(kw);
            m.SetVector("_KxTam", new Vector4(largura, altura, 0, 0));
            m.name = "PainelOLED " + kw;
        }

        static ListaTelas Lista()
        {
            if (lista == null)
            {
                var t = Resources.Load<TextAsset>("PainelOLED/telas_medidas");
                lista = t != null ? JsonUtility.FromJson<ListaTelas>(t.text) : new ListaTelas { telas = new Tela[0] };
            }
            return lista;
        }

        static Material Modelo()
        {
            if (modelo == null)
            {
                modelo = Resources.Load<Material>("PainelOLED/kx_painel_oled");
                for (int i = 0; i < Blocos; i++) Ids[i] = Shader.PropertyToID("_Kx" + i);
            }
            return modelo;
        }

        public static KxPainelOLED Garantir(MotoController m)
        {
            if (m == null || Desligado) return null;
            var p = m.GetComponent<KxPainelOLED>();
            return p != null ? p : m.gameObject.AddComponent<KxPainelOLED>();
        }

        // ------------------------------------------------------------------ em jogo
        sealed class Ativa { public Tela t; public MeshRenderer r; public Material m; }

        MotoController moto;
        MotoMontagem montagem;
        KxMotoEletronica ele;
        readonly List<Ativa> ativas = new List<Ativa>();
        readonly List<Renderer> escondidas = new List<Renderer>();
        int tipoMontado = int.MinValue;
        bool pronto;
        float proximaBusca, tempoLimite, proximaVel, velMostrada, rpmSuave;
        readonly Vector4[] v = new Vector4[Blocos];
        KxComputadorBordo bordo;

        void Awake() { moto = GetComponent<MotoController>(); ele = KxMotoEletronica.Garantir(moto); }

        void OnDestroy() => Limpar();

        void Limpar()
        {
            foreach (var a in ativas) { if (a.m != null) Destroy(a.m); if (a.r != null) Destroy(a.r.gameObject); }
            ativas.Clear();
            foreach (var r in escondidas) if (r != null) r.enabled = true;
            escondidas.Clear();
        }

        void Montar()
        {
            tipoMontado = moto != null ? moto.tipoModelo : -1;
            if (moto == null || Modelo() == null) { pronto = true; return; }
            int achadas = 0, esperadas = 0;
            // A tela foi medida com a direção reta: ela é presa nessa pose e depois acompanha a peça de verdade.
            var direcao = moto.steerPivot; var giro = direcao != null ? direcao.localRotation : Quaternion.identity;
            if (direcao != null) direcao.localRotation = Quaternion.identity;
            foreach (var t in Lista().telas)
            {
                if (t.moto != tipoMontado) continue;
                esperadas++;
                var dono = moto.transform.Find(t.caminho);
                if (dono == null) dono = Procurar(moto.transform, t.peca);
                var malha = Resources.Load<Mesh>("PainelOLED/" + t.malha);
                if (dono == null || malha == null) continue;
                // o painel pode ter sido separado da peça de origem (oficina): a tela segue o pedaço dela
                var mo = moto.GetComponent<MotoMontagem>(); var origem = dono.GetComponent<Renderer>(); var fonte = mo != null ? mo.FragmentoDe(origem, MotoSlot.Painel) : origem;
                if (fonte != null && fonte != origem) dono = fonte.transform;
                var go = new GameObject("KxOLED_" + t.indice);
                go.layer = dono.gameObject.layer;
                go.transform.SetParent(dono, false);
                var osso = OssoDoPainel(dono, go.transform.TransformPoint(malha.bounds.center));
                if (osso != null) go.transform.SetParent(osso, true);
                go.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = go.AddComponent<MeshRenderer>();
                var m = new Material(Modelo());
                ConfigurarMaterial(m, t.moto, t.indice, t.largura, t.altura);
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
                var rd = dono.GetComponent<Renderer>();
                if (rd != null) r.renderingLayerMask = rd.renderingLayerMask;
                ativas.Add(new Ativa { t = t, r = r, m = m });
                achadas++;
            }
            if (direcao != null) direcao.localRotation = giro;
            if (Esconder.TryGetValue(tipoMontado, out var nomes))
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (Array.IndexOf(nomes, r.name) >= 0 && r.enabled) { r.enabled = false; escondidas.Add(r); }
            pronto = esperadas == 0 || achadas == esperadas || Time.time > tempoLimite;
#if UNITY_EDITOR
            if (pronto) Debug.Log($"[KxPainelOLED] moto {tipoMontado}: {achadas}/{esperadas} tela(s)");
#endif
        }

        /// <summary>
        /// Brutale e Ducati trazem o painel em malha com ossos: o nó fica parado no quadro e quem vira com o guidão é o osso.
        /// Presa no nó, a tela nova ficava para trás e a antiga atravessava a frente dela nas curvas. Devolve o osso que
        /// move a carcaça naquele ponto, ou nulo quando a peça é rígida.
        /// </summary>
        static Transform OssoDoPainel(Transform dono, Vector3 centro)
        {
            var sk = dono.GetComponent<SkinnedMeshRenderer>();
            if (sk == null || sk.sharedMesh == null || !sk.sharedMesh.isReadable) return null;
            var pose = MotoPecasSlots.PoseSkin(sk); var pesos = sk.sharedMesh.boneWeights; var ossos = sk.bones;
            var local = dono.InverseTransformPoint(centro); int melhor = -1; float menor = float.MaxValue;
            for (int i = 0; i < pose.Length && i < pesos.Length; i++) { float d = (pose[i] - local).sqrMagnitude; if (d < menor) { menor = d; melhor = i; } }
            if (melhor < 0) return null;
            int b = pesos[melhor].boneIndex0; return b >= 0 && b < ossos.Length ? ossos[b] : null;
        }

        static Transform Procurar(Transform raiz, string nome)
        {
            if (string.IsNullOrEmpty(nome)) return null;
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true)) if (t.name == nome) return t;
            return null;
        }

        void LateUpdate()
        {
            if (moto == null) return;
            // troca de moto (mesmo MotoController, outro modelo) ou peça recriada: monta de novo
            if (pronto && (moto.tipoModelo != tipoMontado || ativas.Exists(a => a.r == null)))
            {
                Limpar(); pronto = false; proximaBusca = 0f;
            }
            if (!pronto)
            {
                if (Time.time < proximaBusca) return;
                if (proximaBusca == 0f) tempoLimite = Time.time + 20f;
                proximaBusca = Time.time + .5f;
                Limpar();
                Montar();
                return;
            }
            // a oficina religa as peças de fábrica: o mostrador antigo continua guardado, e a tela nova sai junto com o painel
            foreach (var r in escondidas) if (r != null && r.enabled) r.enabled = false;
            // (a peça de origem pode ser o próprio mostrador antigo, sempre escondido: quem manda é o painel estar montado)
            if (montagem == null) montagem = moto.GetComponent<MotoMontagem>(); var painel = montagem != null ? montagem.Encontrar(MotoSlot.Painel) : null; bool montado = painel == null || painel.exibida == "original" && !painel.suprimida;
            foreach (var a in ativas) if (a.r != null && a.r.enabled != montado) a.r.enabled = montado;
            if (ativas.Count == 0) return;
            bool visivel = false;
            foreach (var a in ativas) visivel |= a.r != null && a.r.isVisible;
            if (!visivel) return;
            Preencher();
            foreach (var a in ativas)
                if (a.r != null && a.r.isVisible)
                    for (int i = 0; i < Blocos; i++) a.m.SetVector(Ids[i], v[i]);
        }

        void Preencher()
        {
            float dt = Time.deltaTime;
            // velocidade como num painel de verdade: atualiza 8 vezes por segundo; o giro anda suave
            if (Time.time >= proximaVel) { proximaVel = Time.time + .125f; velMostrada = Mathf.Round(moto.SpeedKmh); }
            float rpm = moto.EngineOn ? moto.Rpm : 0f;
            rpmSuave = Mathf.Lerp(rpmSuave, rpm, 1f - Mathf.Exp(-dt * 22f));
            float corte = Mathf.Max(moto.RedlineRpm, 1000f);
            float marcha = moto.ForwardSpeed < -.2f ? -1f : moto.Automatica ? -2f : moto.Neutral ? 0f : moto.Gear;
            var e = ele;
            float hora = KxCicloDia.Hora % 24f; if (hora < 0f) hora += 24f;
            float hh = Mathf.Floor(hora), mm = Mathf.Floor((hora - hh) * 60f);
            // ABS: luz acesa no autoteste e até 5 km/h (diagnóstico do sensor), depois só se atuar
            float abs = (e.TempoLigado >= 0f && moto.SpeedKmh < 5f && !jaPassou5) ? 1f : moto.AbsAtuando ? 1f : 0f;
            if (moto.SpeedKmh >= 5f && moto.EngineOn) jaPassou5 = true;
            if (!moto.EngineOn) jaPassou5 = false;
            var modo = e.ModoInfo;
            float limTc = modo != null ? modo.TcFator : 1f;
            float tc = Mathf.Clamp01((moto.RazaoTracao - .94f) / .06f);
            // shift light: pisca devagar → rápido → muito rápido (REV indicator da Honda / shift light da BMW)
            float ponto = corte - 500f, shift = 0f;
            if (moto.EngineOn && moto.Gear > 0)
            {
                if (rpmSuave >= ponto) shift = Pisca(8f);
                else if (rpmSuave >= ponto - 500f) shift = Pisca(4f);
                else if (rpmSuave >= ponto - 1000f) shift = Pisca(2f);
            }
            // brilho adaptativo: dia → noite pela posição do sol (KxCicloDia), sem estourar o bloom
            float brilho = Mathf.Lerp(1.45f, .42f, KxCicloDia.Noite);
            float tLiga = moto.EngineOn ? e.TempoLigado : -1f;

            v[0] = new Vector4(velMostrada, rpmSuave, corte, marcha);
            v[1] = new Vector4(moto.Tanque != null ? moto.Tanque.Fracao : 1f, e.TempMotor, (float)e.Odometro, e.Trip);
            v[2] = new Vector4(hh, mm, e.Energia, tLiga);
            v[3] = new Vector4(e.PiscaEsq ? 1 : 0, e.PiscaDir ? 1 : 0, (e.FarolAlto && e.FarolLigado || e.Lampejo) && moto.EngineOn ? 1 : 0, abs);
            v[4] = new Vector4(tc * (limTc > 0f ? 1f : 0f), moto.CorteInjecao ? 1 : 0, e.ModoAtual, modo != null ? modo.NivelTc : 0);
            v[5] = new Vector4(moto.InclinacaoCurva, Mathf.Max(0f, moto.Wheelie), moto.Throttle, moto.FrontBrake);
            v[6] = new Vector4(e.KmPorLitro, e.Autonomia, shift, brilho);
            v[7] = new Vector4(e.InclMaxE, e.InclMaxD, Time.time % 3600f, 0f);
            v[8] = new Vector4(moto.IdleRpmValue, e.Bateria, rpm, moto.Neutral && !moto.Automatica ? 1 : 0);
            PreencherBordo();
        }

        /// <summary>Painel com computador de bordo (CG 160): troca o relógio e os mostradores pelos escolhidos em SEL e SET.</summary>
        void PreencherBordo()
        {
            if (!KxComputadorBordo.Tem(moto.tipoModelo)) return;
            if (bordo == null) bordo = KxComputadorBordo.Garantir(moto);
            if (bordo == null) return;
            var h = bordo.Relogio12(); v[2].x = h.x; v[2].y = h.y; v[9] = bordo.Pacote1(); v[10] = bordo.Pacote2();
            v[3].w = 0f;                                            // a Fan não tem ABS
            v[4].z = moto.TrocandoMarcha ? 1f : 0f;                 // marcha ainda não engatada: o indicador mostra "-"
        }
        bool jaPassou5;
        static float Pisca(float hz) => (Time.time * hz) % 1f < .5f ? 1f : 0f;

        /// <summary>Conferência para as ferramentas de teste.</summary>
        public string Estado() => ativas.Count == 0 ? "sem telas" : string.Join(" | ", ativas.ConvertAll(a => a.r == null ? "sem peça" :
            $"{a.r.transform.parent.name}/{a.r.name}: {a.m.name} ligado={a.r.enabled} visivel={a.r.isVisible} energia={v[2].z:0.00}"));
    }
}
