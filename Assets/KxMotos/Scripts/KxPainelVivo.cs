using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Painel das motos funcionando de verdade: velocidade, marcha, giro (barra, arco ou ponteiro), combustível
    /// e relógio no visor de cada moto, desenhados pelo shader KxMotos/PainelVivo por cima da arte original.
    ///
    /// Cada moto tem uma ficha (<see cref="Fichas"/>) com a peça do visor (renderer + material) e, em pixels da
    /// textura dessa peça (x para a direita, y para baixo), onde fica cada elemento. As medidas foram tiradas das
    /// texturas originais (Logs/Visual/painel). Retângulo com x0 &gt; x1 e/ou y0 &gt; y1 = visor espelhado/girado no atlas.
    /// O material da peça é trocado por uma cópia no shader do painel (mesma textura, cor e emissão); nada é gravado
    /// em asset. Criado pelo KxVisualRuntime para todas as motos da cena (a sua e as dos outros jogadores).
    /// </summary>
    [DefaultExecutionOrder(1000)]   // depois de quem troca materiais da moto (desgaste da rabeta, oficina)
    public class KxPainelVivo : MonoBehaviour
    {
        // ------------------------------------------------------------------ ficha
        public sealed class Tela
        {
            public string Peca, Material;          // nome do renderer e começo do nome do material (sem "(acabamento)")
            public Vector2 Px;                     // tamanho da textura em pixels (ou virtual, na placa)
            // peça de cor lisa (sem textura): o visor vira uma placa plana sobre a face da peça, que é escondida.
            // Normal e altura da face no espaço da peça (medidas na malha); a placa cobre a caixa da malha em x e z.
            public bool Placa; public Vector3 PlacaNormal = Vector3.up; public float PlacaAltura;
            public string[] Esconder = new string[0];   // peças que cobriam o visor (telas "ao vivo" do jogo original, vazias aqui)
            public float Emissao = .8f, Fantasma, Inclinacao = .1f, Espessura = .15f;
            public float LimiteK = 10f;            // onde o corte de giro do jogo cai na escala do mostrador (milhares)
            public Vector4 Vel, VelCor, Vel2, VelCor2, Mar, MarCor, Mar2, MarCor2, Rel, RelCor;
            public Vector4 Comb, CombCor, CombOff, CombP;
            public Vector4 Arco, ArcoModo, ArcoCor, ArcoCorRed, ArcoOff, EscA = Sem3, EscB = Sem3, EscC = Sem3;
            public Vector4 LinhaA, LinhaB, LinhaC, LinhaD, LinhaK0, LinhaK1, LinhaP;
            public Vector4 Pont, PontCor, PontResto, PontRestoCor;
            public Vector4 Tampa1, Tampa2, Tampa3, Tampa4, TampaCor1, TampaCor2, TampaCor3, TampaCor4;

            /// <summary>Escala do giro: pares (milhares, ângulo em graus; 0 = direita, anti-horário).</summary>
            public Tela Escala(params float[] kA)
            {
                var v = new float[12]; for (int i = 0; i < 12; i++) v[i] = i % 2 == 0 ? -1f : 0f;
                Array.Copy(kA, v, Mathf.Min(kA.Length, 12));
                EscA = new Vector4(v[0], v[1], v[2], v[3]); EscB = new Vector4(v[4], v[5], v[6], v[7]); EscC = new Vector4(v[8], v[9], v[10], v[11]);
                return this;
            }

            /// <summary>Giro numa linha quebrada: (x, y, milhares) por ponto, até 8 pontos.</summary>
            public Tela Trilha(float meiaLargura, params float[] xyk)
            {
                int n = Mathf.Min(xyk.Length / 3, 8);
                var p = new Vector2[8]; var k = new float[8];
                for (int i = 0; i < n; i++) { p[i] = new Vector2(xyk[i * 3], xyk[i * 3 + 1]); k[i] = xyk[i * 3 + 2]; }
                LinhaA = new Vector4(p[0].x, p[0].y, p[1].x, p[1].y); LinhaB = new Vector4(p[2].x, p[2].y, p[3].x, p[3].y);
                LinhaC = new Vector4(p[4].x, p[4].y, p[5].x, p[5].y); LinhaD = new Vector4(p[6].x, p[6].y, p[7].x, p[7].y);
                LinhaK0 = new Vector4(k[0], k[1], k[2], k[3]); LinhaK1 = new Vector4(k[4], k[5], k[6], k[7]);
                LinhaP = new Vector4(meiaLargura, n, 0, 0);
                return this;
            }
        }

        static readonly Vector4 Sem3 = new Vector4(-1, 0, -1, 0);
        static Vector4 R(float x0, float y0, float x1, float y1) => new Vector4(x0, y0, x1, y1);
        /// <summary>Cor sRGB (como na textura) convertida para o espaço linear do shader; a = emite (tampas) ou opacidade.</summary>
        static Vector4 C(float r, float g, float b, float a = 1f) { var c = new Color(r, g, b).linear; return new Vector4(c.r, c.g, c.b, a); }
        // modos do giro: x aceso (0 pinta, 1 mantém a arte, 2 acende os traços escuros), y apagado (0 mantém, 1 pinta, 2 escurece o vermelho), z passo, w vermelho
        static Vector4 Modo(float aceso, float apagado, float passo, float vermelho) => new Vector4(aceso, apagado, passo, vermelho);

        /// <summary>Fichas por tipo de moto (KxGame: 0 XJ6F, 3 CB500X, 4 Twister 300, 5 S1000 RR, 6 Brutale, 7 Africa Twin, 8 Streetfighter V4).</summary>
        public static readonly Dictionary<int, Tela[]> Fichas = new Dictionary<int, Tela[]>
        {
            // Yamaha XJ6F: conta-giros de ponteiro + LCD (no atlas o LCD está girado 180°)
            [0] = new[]
            {
                new Tela
                {
                    Peca = "Frente", Material = "XJ6", Px = new Vector2(1024, 1024), Emissao = .25f, Fantasma = .05f, Inclinacao = .08f, Espessura = .16f, LimiteK = 11f,
                    Pont = new Vector4(225, 891, 46, .9f), PontCor = C(1f, .36f, .08f),
                    PontResto = new Vector4(135, 48, 1.7f, 1), PontRestoCor = C(.16f, .16f, .17f),
                    Vel = R(545, 999, 478, 974), VelCor = C(.07f, .08f, .06f),
                    Tampa1 = R(566, 961, 607, 974), TampaCor1 = C(.651f, .698f, .591f, 0),
                    Rel = R(606, 973, 567, 962), RelCor = C(.07f, .08f, .06f),
                    Comb = R(609, 984, 568, 977), CombP = new Vector4(8, .25f, 0, 0), CombCor = C(.07f, .08f, .06f), CombOff = C(.651f, .698f, .591f),
                }.Escala(0, 135, 1, 110, 2, 95, 4, 62, 8, -3.8f, 12, -64),
            },
            // Honda CB500X: anel de segmentos, marcha no centro, velocidade grande, relógio e combustível
            [3] = new[]
            {
                new Tela
                {
                    Peca = "Object_93", Material = "Painel_imagem", Px = new Vector2(1024, 1024),  Emissao = .9f, Fantasma = .04f, Inclinacao = .1f, Espessura = .16f, LimiteK = 9.6f,
                    Arco = new Vector4(192.5f, 212.5f, 110, 140), ArcoModo = Modo(1, 1, 0, 10), ArcoOff = C(.169f, .169f, .2f),
                    Tampa1 = R(150, 172, 235, 258), TampaCor1 = C(.169f, .169f, .2f, 1),
                    Mar = R(163, 181, 222, 250), MarCor = C(.86f, .86f, .88f),
                    Tampa2 = R(568, 148, 687, 277), TampaCor2 = C(.169f, .169f, .2f, 1),
                    Vel = R(380, 152, 680, 272), VelCor = C(.86f, .86f, .88f),
                    Tampa3 = R(436, 84, 532, 123), TampaCor3 = C(.161f, .161f, .197f, 1),
                    Rel = R(440, 87, 528, 120), RelCor = C(.86f, .86f, .88f),
                    Comb = R(296, 182, 324, 272), CombP = new Vector4(6, .15f, 1, 0), CombCor = Vector4.zero, CombOff = C(.218f, .218f, .27f),
                }.Escala(0, 267.5f, 4, 187.6f, 8, 100, 10, 57, 10.7f, 35.8f),
            },
            // Honda Twister 300: LCD de cor lisa (sem textura) — desenho inteiro pelo espaço do objeto
            [4] = new[]
            {
                new Tela
                {
                    Peca = "Object_385", Material = "vehiclelights", Placa = true, PlacaNormal = new Vector3(0, .98f, -.18f), PlacaAltura = .0023f, Px = new Vector2(300, 150), Emissao = 0f, Fantasma = .08f, Inclinacao = .1f, Espessura = .17f, LimiteK = 9.5f,
                    ArcoModo = Modo(0, 0, .5f, 99), ArcoCor = C(.02f, .07f, .07f), ArcoCorRed = C(.02f, .07f, .07f),
                    Vel = R(60, 60, 200, 122), VelCor = C(.02f, .07f, .07f),
                    Mar = R(228, 62, 270, 114), MarCor = C(.02f, .07f, .07f),
                    Comb = R(20, 130, 130, 142), CombP = new Vector4(6, .25f, 0, 0), CombCor = C(.02f, .07f, .07f), CombOff = Vector4.zero,
                    Rel = R(200, 127, 280, 145), RelCor = C(.02f, .07f, .07f),
                }.Trilha(5, 18, 47, 0, 282, 47, 11),
            },
            // BMW S1000 RR: arco do giro (a linha branca acende), marcha, velocidade e relógio
            [5] = new[]
            {
                new Tela
                {
                    Peca = "Chassi", Material = "PAINEL", Px = new Vector2(1024, 1024), Emissao = .8f, Inclinacao = .1f, Espessura = .15f, LimiteK = 14.5f,
                    Arco = new Vector4(348.5f, 877, 141.5f, 152), ArcoModo = Modo(1, 1, 0, 14), ArcoOff = C(.2f, .2f, .22f),
                    Vel = R(150, 642, 330, 690), VelCor = C(.95f, .95f, .97f),
                    Tampa1 = R(590, 654, 641, 704), TampaCor1 = C(.074f, .169f, .193f, 1),
                    Mar = R(595, 658, 636, 700), MarCor = C(.52f, .98f, .52f),
                    Tampa2 = R(577, 917, 654, 951), TampaCor2 = C(.017f, .025f, .036f, 1),
                    Rel = R(580, 920, 651, 948), RelCor = C(.95f, .95f, .97f),
                }.Escala(3, 195, 4, 176.7f, 8, 119.4f, 10, 91.8f, 12, 36.6f, 16, -14),
            },
            // MV Agusta Brutale: faixa vermelha do giro, velocidade no centro, marcha, relógio e combustível
            [6] = new[]
            {
                new Tela
                {
                    Peca = "Object_12", Material = "agusta_dials", Esconder = new[] { "Object_80", "Object_208" }, Px = new Vector2(1024, 1024), Emissao = .9f, Inclinacao = .1f, Espessura = .15f, LimiteK = 12.6f,
                    Arco = new Vector4(397, 245, 158, 212), ArcoModo = Modo(1, 2, 0, 99),
                    Tampa1 = R(172, 17, 246, 43), TampaCor1 = C(0, 0, 0, 1),
                    Rel = R(175, 20, 243, 40), RelCor = C(.95f, .95f, .95f),
                    Comb = R(680, 345, 831, 354), CombP = new Vector4(4, .2f, 0, 0), CombCor = Vector4.zero, CombOff = C(.12f, .12f, .12f),
                }.Escala(3, 198, 9, 90, 15, -18),
                // miolo azul do mostrador (peça por cima): velocidade no centro e marcha no recorte de cima
                new Tela
                {
                    Peca = "Object_10", Material = "topdials", Px = new Vector2(256, 256), Emissao = .9f, Inclinacao = .1f, Espessura = .15f, LimiteK = 12.6f,
                    Vel = R(94, 76, 162, 108), VelCor = C(.95f, .95f, .95f),
                    Mar = R(120, 49, 136, 69), MarCor = C(.95f, .95f, .95f),
                },
            },
            // Honda Africa Twin: TFT (giro em trilha, marcha, combustível, relógio) + LCD de baixo (velocidade e marcha)
            [7] = new[]
            {
                new Tela
                {
                    Peca = "frente", Material = "FAROIS", Px = new Vector2(1024, 1024), Emissao = .35f, Inclinacao = .08f, Espessura = .15f, LimiteK = 8.6f,
                    ArcoModo = Modo(0, 0, 0, 8), ArcoCor = C(.1f, .1f, .12f), ArcoCorRed = C(.86f, .08f, .08f),
                    Tampa1 = R(269, 71, 343, 99), TampaCor1 = C(.118f, .121f, .133f, 1),
                    Rel = R(271, 73, 341, 97), RelCor = C(.95f, .95f, .95f),
                    Tampa2 = R(485, 165, 525, 206), TampaCor2 = C(.492f, .764f, .177f, 1),
                    Mar = R(488, 168, 522, 204), MarCor = C(.98f, .98f, .98f),
                    Comb = R(472, 232, 543, 245), CombP = new Vector4(7, .25f, 0, 0), CombCor = C(.25f, .25f, .28f), CombOff = C(.916f, .932f, .957f),
                    Vel2 = R(185, 470, 305, 532), VelCor2 = C(.06f, .07f, .09f),
                    Tampa3 = R(379, 494, 421, 537), TampaCor3 = C(.635f, .714f, .674f, 0),
                    Mar2 = R(382, 496, 418, 535), MarCor2 = C(.06f, .07f, .09f),
                }.Trilha(4, 273, 240, 0, 265, 222, 1, 263, 200, 2, 275, 172, 3, 304, 157, 4, 379, 157, 6, 460, 157, 8, 543, 157, 10),
            },
            // Ducati Streetfighter V4: mostrador sem ponteiro — os traços da escala acendem com o giro
            [8] = new[]
            {
                new Tela
                {
                    Peca = "Object_88", Material = "gauge", Px = new Vector2(2048, 2048), Emissao = .9f, Fantasma = .04f, Inclinacao = .12f, Espessura = .14f, LimiteK = 15.5f,
                    Arco = new Vector4(1307, 1067, 360, 410), ArcoModo = Modo(2, 0, 0, 14.5f), ArcoCor = C(1f, .42f, .08f), ArcoCorRed = C(1f, .08f, .05f),
                    Mar = R(1232, 1012, 1308, 1128), MarCor = C(.12f, .12f, .13f),
                    Vel = R(320, 790, 660, 930), VelCor = C(.12f, .12f, .13f),
                    Rel = R(1440, 1240, 1660, 1310), RelCor = C(.12f, .12f, .13f),
                }.Escala(1, 270, 6, 220, 12, 100, 17, 4.5f),
            },
        };

        // ------------------------------------------------------------------ em jogo
        static Material modelo;

        sealed class Ativa { public Tela t; public Renderer r; public Material m; public int indice; }
        static readonly List<Material> lista = new List<Material>();

        MotoController moto;
        readonly List<Ativa> ativas = new List<Ativa>();
        float proximaBusca, proximaVel, velMostrada, kSuave;
        bool pronto;
        int tipoMontado = int.MinValue;
        float tempoLimite = 20f;

        public static KxPainelVivo Garantir(MotoController m)
        {
            if (m == null) return null;
            var p = m.GetComponent<KxPainelVivo>();
            return p != null ? p : m.gameObject.AddComponent<KxPainelVivo>();
        }

        void Awake() => moto = GetComponent<MotoController>();

        void OnDestroy()
        {
            foreach (var a in ativas) if (a.m != null) Destroy(a.m);
        }

        static Material Modelo()
        {
            if (modelo == null) modelo = Resources.Load<Material>("Visual/kx_painel_vivo");
            return modelo;
        }

        static string Limpo(string s)
        {
            int i = s.IndexOf(" (", StringComparison.Ordinal);
            return i > 0 ? s.Substring(0, i) : s;
        }

        void Montar()
        {
            tipoMontado = moto != null ? moto.tipoModelo : -1;
            if (moto == null || !Fichas.TryGetValue(moto.tipoModelo, out var telas) || Modelo() == null) { pronto = true; return; }
            var rs = GetComponentsInChildren<Renderer>(true);
            int achadas = 0;
            foreach (var t in telas)
                foreach (var r in rs)
                {
                    if (r.GetComponentInParent<Rider>() != null) continue;
                    if (Array.IndexOf(t.Esconder, r.name) >= 0) { r.enabled = false; continue; }
                    if (r.name != t.Peca) continue;
                    // todas as peças com esse nome e material (alguns modelos repetem a malha do visor)
                    var mats = r.sharedMaterials;
                    bool mudou = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null || !Limpo(mats[i].name).StartsWith(t.Material, StringComparison.OrdinalIgnoreCase)) continue;
                        var m = new Material(Modelo()) { name = Limpo(mats[i].name) + " (painel)" };
                        Copiar(mats[i], m);
                        Fixos(t, m);
                        if (t.Placa)
                        {
                            var placa = CriarPlaca(r, t, m);
                            if (placa == null) { Destroy(m); continue; }
                            ativas.Add(new Ativa { t = t, r = placa, m = m, indice = 0 });
                            achadas++;
                            continue;
                        }
                        mats[i] = m; mudou = true;
                        ativas.Add(new Ativa { t = t, r = r, m = m, indice = i });
                        achadas++;
                    }
                    if (mudou) r.sharedMaterials = mats;
                }
            pronto = achadas > 0 || Time.time > tempoLimite;
#if UNITY_EDITOR
            if (pronto) Debug.Log($"[KxPainel] moto {moto.tipoModelo}: {achadas}/{telas.Length} visor(es) " + string.Join(", ", ativas.ConvertAll(a => a.r.name + "/" + a.m.name + " st=" + a.m.GetTextureScale("_BaseMap") + "," + a.m.GetTextureOffset("_BaseMap"))));
#endif
        }

        static void Copiar(Material o, Material m)
        {
            Texture tex = o.HasProperty("_BaseMap") ? o.GetTexture("_BaseMap") : o.mainTexture;
            m.SetTexture("_BaseMap", tex);
            if (o.HasProperty("_BaseMap")) { m.SetTextureScale("_BaseMap", o.GetTextureScale("_BaseMap")); m.SetTextureOffset("_BaseMap", o.GetTextureOffset("_BaseMap")); }
            m.SetColor("_BaseColor", o.HasProperty("_BaseColor") ? o.GetColor("_BaseColor") : Color.white);
            m.SetFloat("_Smoothness", o.HasProperty("_Smoothness") ? o.GetFloat("_Smoothness") : .5f);
            m.SetFloat("_Metallic", o.HasProperty("_Metallic") ? o.GetFloat("_Metallic") : 0f);
            bool emite = o.IsKeywordEnabled("_EMISSION") && o.HasProperty("_EmissionColor");
            m.SetColor("_EmissionColor", emite ? o.GetColor("_EmissionColor") : Color.black);
            m.SetTexture("_EmissionMap", emite && o.HasProperty("_EmissionMap") ? o.GetTexture("_EmissionMap") : Texture2D.whiteTexture);
            if (o.HasProperty("_Cull")) m.SetFloat("_Cull", o.GetFloat("_Cull"));   // modelos .glb de face dupla
            m.renderQueue = o.renderQueue;
        }

        // placa plana do visor sobre a face da peça (a peça original some: ela tem números fixos em relevo)
        static Renderer CriarPlaca(Renderer r, Tela t, Material m)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return null;
            var b = mf.sharedMesh.bounds;
            var n = t.PlacaNormal.normalized;
            Vector3 P(float u, float v)
            {
                float x = Mathf.Lerp(b.min.x, b.max.x, u), z = Mathf.Lerp(b.min.z, b.max.z, v);
                float y = (t.PlacaAltura + .0004f - n.x * x - n.z * z) / Mathf.Max(n.y, 1e-3f);   // 0,4 mm acima da face
                return new Vector3(x, y, z);
            }
            // UV: o visor é lido girado 180° em relação aos eixos da peça (x da peça para a esquerda do piloto)
            var malha = new Mesh { name = "KxVisorPlaca" };
            malha.SetVertices(new List<Vector3> { P(0, 0), P(1, 0), P(1, 1), P(0, 1) });
            malha.SetUVs(0, new List<Vector2> { new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0) });
            malha.SetNormals(new List<Vector3> { n, n, n, n });
            malha.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            malha.RecalculateTangents(); malha.RecalculateBounds();
            var go = new GameObject("KxVisor");
            go.layer = r.gameObject.layer;
            go.transform.SetParent(r.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = malha;
            var nr = go.AddComponent<MeshRenderer>();
            nr.sharedMaterial = m; nr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nr.renderingLayerMask = r.renderingLayerMask;
            m.SetFloat("_Cull", 0);   // vale para os dois lados (não importa a ordem dos vértices)
            r.enabled = false;
            return nr;
        }

        static void Fixos(Tela t, Material m)
        {
            m.SetVector("_PvGeral", new Vector4(t.Emissao, t.Fantasma, t.Inclinacao, t.Espessura));
            m.SetVector("_PvTexPx", new Vector4(t.Px.x, t.Px.y, 0, 0));
            void V(string n, Vector4 v) => m.SetVector(n, v);
            V("_PvVel", t.Vel); V("_PvVelCor", t.VelCor); V("_PvVel2", t.Vel2); V("_PvVelCor2", t.VelCor2);
            V("_PvMar", t.Mar); V("_PvMarCor", t.MarCor); V("_PvMar2", t.Mar2); V("_PvMarCor2", t.MarCor2);
            V("_PvRel", t.Rel); V("_PvRelCor", t.RelCor);
            V("_PvComb", t.Comb); V("_PvCombCor", t.CombCor); V("_PvCombOff", t.CombOff); V("_PvCombP", t.CombP);
            V("_PvArco", t.Arco); V("_PvArcoModo", t.ArcoModo); V("_PvArcoCor", t.ArcoCor); V("_PvArcoCorRed", t.ArcoCorRed); V("_PvArcoOff", t.ArcoOff);
            V("_PvEscA", t.EscA); V("_PvEscB", t.EscB); V("_PvEscC", t.EscC);
            V("_PvLinhaA", t.LinhaA); V("_PvLinhaB", t.LinhaB); V("_PvLinhaC", t.LinhaC); V("_PvLinhaD", t.LinhaD);
            V("_PvLinhaK0", t.LinhaK0); V("_PvLinhaK1", t.LinhaK1); V("_PvLinhaP", t.LinhaP);
            V("_PvPont", t.Pont); V("_PvPontCor", t.PontCor); V("_PvPontResto", t.PontResto); V("_PvPontRestoCor", t.PontRestoCor);
            V("_PvTampa1", t.Tampa1); V("_PvTampa2", t.Tampa2); V("_PvTampa3", t.Tampa3); V("_PvTampa4", t.Tampa4);
            V("_PvTampaCor1", t.TampaCor1); V("_PvTampaCor2", t.TampaCor2); V("_PvTampaCor3", t.TampaCor3); V("_PvTampaCor4", t.TampaCor4);
        }

        void LateUpdate()
        {
            // troca de moto: o mesmo MotoController recebe outro modelo — monta o visor de novo
            if (moto != null && pronto && (moto.tipoModelo != tipoMontado || ativas.Exists(a => a.r == null)))
            {
                foreach (var a in ativas) if (a.m != null) Destroy(a.m);
                ativas.Clear(); pronto = false; proximaBusca = 0f;
            }
            if (!pronto)
            {
                if (Time.time < proximaBusca) return;
                if (proximaBusca == 0f) tempoLimite = Time.time + 20f;
                proximaBusca = Time.time + .5f;
                Montar();
                return;
            }
            if (ativas.Count == 0 || moto == null) return;

            // velocidade como num painel de verdade: atualiza 4 vezes por segundo; o giro anda suave
            float dt = Time.deltaTime;
            if (Time.time >= proximaVel) { proximaVel = Time.time + .25f; velMostrada = Mathf.Round(moto.SpeedKmh); }
            float corte = Mathf.Max(moto.RedlineRpm, 1000f);
            var agora = DateTime.Now;
            float comb = moto.Tanque != null ? moto.Tanque.Fracao : 1f;
            float giro = Mathf.Clamp01(moto.Rpm / corte);
            kSuave = Mathf.Lerp(kSuave, giro, 1f - Mathf.Exp(-dt * 18f));   // fração do corte, suavizada (ponteiro sem tremer)
            foreach (var a in ativas)
            {
                if (a.r == null || a.m == null) continue;
                // o desgaste da rabeta (chassi das motos do PG2) e a oficina devolvem a lista original de materiais
                a.r.GetSharedMaterials(lista);
                if (a.indice < lista.Count && lista[a.indice] != a.m && lista[a.indice] != null &&
                    Limpo(lista[a.indice].name).StartsWith(a.t.Material, StringComparison.OrdinalIgnoreCase))
                {
                    lista[a.indice] = a.m; a.r.SetSharedMaterials(lista);
                }
                if (!a.r.isVisible) continue;
                a.m.SetVector(Valores, new Vector4(velMostrada, kSuave * a.t.LimiteK, moto.Gear, comb));
                a.m.SetVector(Valores2, new Vector4(agora.Hour, agora.Minute, 0, 1));
            }
        }

        /// <summary>Conferência: cada visor ainda está com o material do painel, ligado e visível?</summary>
        public string Estado() => string.Join(" | ", ativas.ConvertAll(a => a.r == null ? "sem peça" :
            $"{a.r.name}: material {(Array.IndexOf(a.r.sharedMaterials, a.m) >= 0 ? "ok" : "TROCADO por " + string.Join(",", Array.ConvertAll(a.r.sharedMaterials, x => x != null ? x.name : "-")))} ligado={a.r.enabled} visivel={a.r.isVisible} lod={(a.r.GetComponentInParent<LODGroup>() != null)}"));

        static readonly int Valores = Shader.PropertyToID("_PvValores"), Valores2 = Shader.PropertyToID("_PvValores2");
    }
}
