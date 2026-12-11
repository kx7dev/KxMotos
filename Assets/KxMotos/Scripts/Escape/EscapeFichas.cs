using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Trecho do trajeto do gás no espaço do LeanPivot: linha de centro, raio do tubo e regiões térmicas das pontas.</summary>
    public sealed class TrechoEscape
    {
        public readonly Vector3[] pontos; public readonly float raio, regiaoInicio, regiaoFim;
        /// <summary>true = fica na moto quando a ponteira é trocada (coletor de fábrica).</summary>
        public readonly bool fixo;
        public TrechoEscape(bool fixo, float raio, float r0, float r1, params float[] xyz)
        {
            this.fixo = fixo; this.raio = raio; regiaoInicio = r0; regiaoFim = r1; pontos = new Vector3[xyz.Length / 3];
            for (int i = 0; i < pontos.Length; i++) pontos[i] = new Vector3(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2]);
        }
    }

    /// <summary>Tudo o que muda com a moto e com o escapamento instalado. Fontes e estimativas: docs/escape/ESCAPAMENTOS.md.</summary>
    public sealed class FichaEscape
    {
        public int moto; public string variante;
        public ConjuntoTermico termico; public CaraterCombustao combustao;
        /// <summary>Comprimento acústico até a boca (m): define a ressonância do estouro.</summary>
        public float comprimento;
        public List<TrechoEscape> trajeto = new List<TrechoEscape>();
        /// <summary>Peças da moto (nome no caminho) que são coletor e continuam com a ponteira trocada.</summary>
        public string[] coletores = new string[0];
        public string material;
        public bool TemCatalisador => termico.catalisador > .05f;
    }

    /// <summary>
    /// Fichas por moto. Os originais partem do motor e do escapamento reais; medidas de tubo vêm da geometria do jogo.
    /// Moto nova: acrescentar um caso em Base() e o trajeto em Trajeto(); sem ficha própria ela usa uma aproximação pela
    /// cilindrada (MotoSomPerfis) e avisa no console.
    /// </summary>
    public static class EscapeFichas
    {
        static readonly Dictionary<string, FichaEscape> cache = new Dictionary<string, FichaEscape>();

        public static FichaEscape Para(int moto, string variante)
        {
            variante = string.IsNullOrEmpty(variante) ? "original" : variante; string k = moto + "/" + variante;
            if (!cache.TryGetValue(k, out var f)) cache[k] = f = Criar(moto, variante);
            return f;
        }

        static ConjuntoTermico T(float litros, int cil, float dPrim, float lPrim, float dTubo, float lTubo, float sil, float dSil, float pont, float dPont, int saidas, float exposicao, float protecao) => new ConjuntoTermico
        {
            cilindrada = litros, cilindros = cil, primarioDiametro = dPrim, primarioComprimento = lPrim, primarioParede = .0012f, tuboDiametro = dTubo, tuboComprimento = lTubo, tuboParede = .0013f,
            silencioso = sil, silenciosoDiametro = dSil, silenciosoParede = .0012f, ponteira = pont, ponteiraDiametro = dPont, ponteiraParede = .0014f, saidas = saidas,
            metalColetor = MetalEscape.Inox, metalSilencioso = MetalEscape.Inox, metalPonteira = MetalEscape.Inox, catalisador = 1f, isolamento = .82f, exposicao = exposicao, protecao = protecao
        };
        static CaraterCombustao C(float fechar, float troca, float reducao, float corte, float abertura, float volume) => new CaraterCombustao
        { combustivelFechar = fechar, ignicaoTroca = troca, reducao = reducao, corte = corte, abertura = abertura, catalisador = 1f, volume = volume };

        static FichaEscape Base(int moto)
        {
            var f = new FichaEscape { moto = moto, variante = "original", material = "Aço inoxidável" };
            switch (moto)
            {
                // XJ6F: 4x2x1 e silencioso central de três estágios; catalisador junto dele; comportamento contido
                case 0: f.termico = T(.600f, 4, .0306f, .52f, .046f, .10f, .29f, .19f, .06f, .046f, 1, .75f, .006f); f.combustao = C(.35f, 0f, .25f, .10f, .20f, 5.2f); f.comprimento = 1.05f; f.termico.metalSilencioso = MetalEscape.AcoPintado; break;
                case 1: f.termico = T(.124f, 1, .026f, .55f, .028f, .20f, .45f, .10f, .04f, .020f, 1, .9f, .02f); f.combustao = C(.10f, 0f, .10f, .05f, .20f, 2.2f); f.comprimento = 1.2f; f.termico.metalSilencioso = f.termico.metalPonteira = MetalEscape.AcoCromado; break;
                case 2: f.termico = T(.125f, 1, .026f, .40f, .028f, .15f, .38f, .12f, .04f, .020f, 1, .3f, .03f); f.combustao = C(0f, 0f, 0f, .02f, .12f, 2.6f); f.comprimento = .95f; break;
                // CB500X: 2x1, um silencioso com duas saídas (2019+); bicilíndrico a 180°
                case 3: f.termico = T(.471f, 2, .0376f, .48f, .042f, .30f, .45f, .14f, .03f, .0215f, 2, .65f, .030f); f.combustao = C(.22f, 0f, .22f, .06f, .16f, 4.6f); f.comprimento = 1.45f; break;
                // Twister: o manual trata explosão no escape como falha; original saudável não pipoca
                case 4: f.termico = T(.293f, 1, .034f, .50f, .045f, .22f, .33f, .12f, .04f, .032f, 1, .50f, .040f); f.combustao = C(0f, 0f, 0f, .02f, .12f, 3.6f); f.comprimento = 1.25f; f.termico.metalSilencioso = MetalEscape.AcoPintado; break;
                // S1000RR: dois catalisadores, silencioso dianteiro e traseiro, válvula; quickshifter corta ignição
                case 5: f.termico = T(.999f, 4, .0356f, .47f, .049f, .36f, .25f, .11f, .05f, .058f, 1, .35f, .030f); f.combustao = C(.55f, 1f, .55f, .30f, .32f, 5.5f); f.comprimento = 1.55f; break;
                // Brutale 1000: 4x1x4, saídas curtas; posição do catalisador não encontrada (aqui: no corpo do 4x1)
                case 6: f.termico = T(.998f, 4, .0410f, .45f, .056f, .50f, .17f, .062f, .04f, .046f, 4, .80f, .020f); f.combustao = C(.45f, 1f, .45f, .22f, .34f, 5.0f); f.comprimento = 1.50f; break;
                // Africa Twin: dois catalisadores compactos perto da porta; silencioso com uma entrada e duas saídas
                case 7: f.termico = T(1.084f, 2, .0386f, .52f, .050f, .40f, .43f, .13f, .03f, .038f, 2, .55f, .050f); f.combustao = C(.40f, .35f, .50f, .08f, .26f, 6.0f); f.comprimento = 1.75f; break;
                // Streetfighter V4 S: 4x2x1x2 com dois silenciosos curtos sob o motor
                case 8: f.termico = T(1.103f, 4, .0400f, .48f, .052f, .12f, .30f, .20f, .05f, .034f, 2, .45f, .060f); f.combustao = C(.62f, 1f, .60f, .28f, .36f, 5.5f); f.comprimento = .95f; break;
                // CG 160 Fan 2025: um cilindro, catalisador no coletor, silencioso grande com saída de 16 mm. Original saudável não pipoca (PROMOT M5)
                case 9: f.termico = T(.1627f, 1, .0285f, .46f, .030f, .40f, .50f, .115f, .03f, .0158f, 1, .85f, .020f); f.combustao = C(0f, 0f, 0f, .02f, .12f, 2.9f); f.comprimento = 1.48f; f.termico.metalSilencioso = f.termico.metalPonteira = MetalEscape.AcoPintado; break;
                default:
                    var m = MotoSomPerfis.Para(moto); Debug.LogWarning("[KxMotos] Escapamento sem ficha para a moto " + moto + ": aproximação pela cilindrada.");
                    f.termico = T(m.cilindrada / 1000f, m.cilindros, .022f + .0011f * Mathf.Sqrt(m.cilindrada / m.cilindros), .48f, .046f, .25f, .35f, .12f, .04f, .040f, 1, .6f, .02f); f.combustao = C(.3f, 0f, .25f, .08f, .25f, 4f + m.cilindrada * .001f); f.comprimento = 1.3f; break;
            }
            return f;
        }

        static FichaEscape Criar(int moto, string variante)
        {
            var f = Base(moto); f.variante = variante; f.trajeto = Trajeto(moto, variante); f.coletores = Coletores(moto);
            if (variante == "original") return f;
            var t = f.termico; var c = f.combustao; var som = MotoSomPerfis.ParaEscape(variante, moto);
            bool completo = Completo(variante), cano = variante == "br_cano" || variante == "br_direto", nenhuma = variante == "nenhuma";
            if (nenhuma)
            {   // só o cano: sem silencioso; o catalisador só continua onde ele mora no coletor de fábrica (CB500X e Twister)
                t.silencioso = .04f; t.silenciosoDiametro = t.tuboDiametro; t.saidas = moto == 6 ? 4 : moto == 8 ? 2 : 1; t.isolamento = 0f; t.catalisador = moto == 4 || moto == 3 || moto == 6 ? 1f : 0f; c.volume *= .45f; f.material = "Inox, cano aberto";
                // diâmetro interno da boca e comprimento da válvula à boca, medidos nos modelos cano_N
                (t.ponteiraDiametro, f.comprimento) = moto switch { 0 => (.0478f, .98f), 3 => (.045f, 1.16f), 4 => (.038f, .87f), 5 => (.057f, 1.14f), 6 => (.040f, 1.19f), 7 => (.0494f, 1.09f), 8 => (.0506f, .87f), 9 => (.0288f, .93f), _ => (t.tuboDiametro, f.comprimento * .6f) }; t.ponteira = .06f;
            }
            else
            {
                var p = OficinaCatalogo.Escape(variante);
                if (moto == 9)
                {   // CG 160: sistemas completos de aço, sem catalisador, com abafador interno (Tools/Escape/modelos.py)
                    bool longo = variante == "cg160_estralador", curto = variante == "cg160_curto"; t.metalColetor = t.metalSilencioso = t.metalPonteira = curto ? MetalEscape.AcoPintado : MetalEscape.AcoCromado; f.material = curto ? "Aço com pintura térmica" : "Aço cromado";
                    t.silencioso = longo ? .575f : curto ? .25f : .375f; t.silenciosoDiametro = longo ? .082f : curto ? .086f : .094f; t.ponteiraDiametro = longo ? .038f : curto ? .043f : .041f; t.ponteira = .04f; t.saidas = 1; t.catalisador = 0f; t.isolamento = longo ? .45f : .62f;
                    f.comprimento = longo ? 1.52f : curto ? 1.12f : 1.32f; c.volume *= longo ? .8f : .7f;
                }
                else if (p != null)
                {
                    t.silencioso = p.length; t.silenciosoDiametro = p.r * 2f; t.ponteiraDiametro = p.tip * 2f; t.ponteira = .05f; t.saidas = 1; Metal(p.finish, ref t, out f.material); if (cano) t.isolamento = variante == "br_cano" ? 0f : .25f; else t.isolamento = .70f;
                    t.catalisador = cano ? 0f : .85f; c.volume *= cano ? .55f : .8f;      // só a ponteira sai: o catalisador do coletor continua, menos na saída direta
                }
                else
                {
                    bool carb = variante.Contains("carbono") || variante.Contains("curto"), inox = variante == "xj_4x1" || variante == "africa_curto"; Metal(inox ? "inox" : carb ? "carbono" : "titanio", ref t, out f.material);
                    if (variante == "xj_4x1") { t.metalSilencioso = MetalEscape.Titanio; f.material = "Inox com silencioso de titânio"; }
                    t.catalisador = completo ? 0f : .85f; t.isolamento = .68f; if (!inox && completo && moto != 6 && moto != 8) { t.metalColetor = MetalEscape.Titanio; t.primarioParede = t.tuboParede = .0010f; }
                    t.silencioso = carb ? .22f : .30f; t.silenciosoDiametro = .10f; t.ponteiraDiametro = variante == "mv_titanio" ? .048f : .053f; t.saidas = variante == "mv_titanio" ? 4 : variante == "mv_carbono" || variante.StartsWith("ducati") ? 2 : 1; c.volume *= .7f; if (carb) f.comprimento *= .85f;
                }
            }
            // motor com ponteira livre: sobra mais mistura ao fechar a mão e nas reduções; o teto continua sendo o de cada motor
            float livre = nenhuma ? 1f : som.abertura; c.abertura = nenhuma ? 1f : Mathf.Clamp01(som.abertura); c.catalisador = t.catalisador;
            c.combustivelFechar = Mathf.Min(.95f, c.combustivelFechar + (moto == 4 || moto == 9 || moto <= 2 && moto > 0 ? .34f : .26f) * livre); c.reducao = Mathf.Min(.9f, c.reducao + .32f * livre); c.corte = Mathf.Min(.5f, c.corte + .10f * livre);
            f.termico = t; f.combustao = c; return f;
        }

        static void Metal(string acabamento, ref ConjuntoTermico t, out string nome)
        {
            switch (acabamento)
            {
                case "titanio": t.metalSilencioso = t.metalPonteira = MetalEscape.Titanio; t.silenciosoParede = .0009f; nome = "Titânio"; break;
                case "carbono": t.metalSilencioso = MetalEscape.Carbono; t.silenciosoParede = .0018f; nome = "Fibra de carbono"; break;
                case "preto": t.metalSilencioso = MetalEscape.AcoPintado; nome = "Aço com pintura térmica"; break;
                default: nome = "Aço inoxidável"; break;
            }
        }
        /// <summary>Sistemas completos (do cabeçote à ponta): o catalisador sai junto.</summary>
        public static bool Completo(string v) => v == "xj_4x1" || v == "xj_curto" || v == "bmw_titanio" || v == "bmw_curto" || v == "africa_titanio" || v == "africa_curto" || v == "ducati_alto" || v == "ducati_direto" || v == "mv_titanio" || v == "mv_carbono" || v.StartsWith("cg160_");

        static string[] Coletores(int moto) => moto switch
        {
            3 => new[] { "/object_168/", "/object_170/" }, 4 => new[] { "/object_434/", "/object_400/" }, 6 => new[] { "/object_200/" }, 8 => new[] { "/object_104/" }, _ => new string[0]
        };

        // ------------------------------------------------------------------ trajetos (metros, LeanPivot)
        static TrechoEscape Tr(bool fixo, float r, float a, float b, params float[] p) => new TrechoEscape(fixo, r, a, b, p);

        static List<TrechoEscape> Trajeto(int moto, string v)
        {
            var l = new List<TrechoEscape>(); bool orig = v == "original";
            switch (moto)
            {
                case 0:
                    float fim = v == "xj_4x1" ? .020f : .060f;
                    foreach (var x in new[] { new[] { -.110f, -.111f, -.100f, -.077f, -.058f }, new[] { -.038f, -.037f, -.035f, -.028f, -.020f }, new[] { .030f, .032f, .031f, .022f, .018f }, new[] { .106f, .106f, .098f, .074f, .055f } })
                        l.Add(Tr(false, .0185f, 0f, 2.9f, x[0], .492f, .230f, x[1], .400f, .303f, x[2], .310f, .282f, x[3], .200f, .180f, x[4], .150f, fim));
                    if (v == "nenhuma") { l.Add(Tr(false, .040f, 2.9f, 3.6f, .004f, .156f, .030f, .030f, .163f, -.060f)); l.Add(Tr(false, .027f, 3.6f, 7f, .030f, .163f, -.060f, .083f, .212f, -.215f, .104f, .238f, -.290f, .163f, .294f, -.421f)); }
                    else if (orig) { l.Add(Tr(false, .055f, 2.9f, 4f, 0f, .150f, .060f, 0f, .155f, -.050f, 0f, .186f, -.135f)); l.Add(Tr(false, .105f, 5.7f, 6.2f, 0f, .243f, -.150f, -.01f, .243f, -.370f)); l.Add(Tr(false, .026f, 6.2f, 7f, .050f, .281f, -.330f, .112f, .279f, -.386f, .150f, .268f, -.4065f)); }
                    else if (v == "xj_4x1") { l.Add(Tr(false, .040f, 2.9f, 3.6f, .004f, .156f, .030f, .030f, .163f, -.060f)); l.Add(Tr(false, .029f, 3.6f, 5.5f, .030f, .163f, -.060f, .083f, .212f, -.215f, .104f, .244f, -.300f, .146f, .280f, -.378f)); l.Add(Tr(false, .054f, 5.6f, 7f, .146f, .280f, -.378f, .238f, .353f, -.621f)); }
                    else { l.Add(Tr(false, .050f, 2.9f, 3.6f, 0f, .150f, .112f, .020f, .157f, -.010f)); l.Add(Tr(false, .029f, 3.6f, 5.5f, .020f, .157f, -.010f, .048f, .168f, -.080f, .108f, .208f, -.215f)); l.Add(Tr(false, .050f, 5.6f, 7f, .108f, .208f, -.215f, .155f, .232f, -.444f)); }
                    break;
                case 3:
                    l.Add(Tr(true, .022f, 0f, 2.8f, -.036f, .591f, .217f, -.040f, .524f, .284f, .020f, .390f, .292f, .044f, .329f, .282f, .016f, .245f, .215f, .022f, .232f, .134f));
                    l.Add(Tr(true, .022f, 0f, 2.8f, .038f, .591f, .217f, .042f, .520f, .270f, .088f, .395f, .262f, .096f, .350f, .250f, .062f, .252f, .190f, .064f, .230f, .141f));
                    l.Add(Tr(true, .042f, 2.8f, 3.7f, .044f, .232f, .134f, .052f, .235f, .030f)); l.Add(Tr(true, .050f, 3.7f, 4.4f, .055f, .235f, .020f, .080f, .238f, -.175f)); l.Add(Tr(true, .027f, 4.4f, 5.4f, .098f, .236f, -.195f, .108f, .242f, -.310f));
                    if (v == "nenhuma") l.Add(Tr(false, .026f, 5.4f, 7f, .108f, .242f, -.310f, .120f, .256f, -.355f, .139f, .278f, -.420f));
                    if (orig) { l.Add(Tr(false, .085f, 5.6f, 6.7f, .125f, .262f, -.330f, .200f, .380f, -.560f, .222f, .470f, -.730f)); l.Add(Tr(false, .016f, 6.7f, 7f, .228f, .452f, -.727f, .2367f, .4768f, -.7826f)); l.Add(Tr(false, .016f, 6.7f, 7f, .236f, .497f, -.705f, .2443f, .5219f, -.7613f)); }
                    break;
                case 4:
                    l.Add(Tr(true, .026f, 0f, 3f, .002f, .545f, .200f, 0f, .450f, .311f, .009f, .395f, .313f, .063f, .286f, .195f, .063f, .237f, .150f, .062f, .212f, .086f)); l.Add(Tr(true, .072f, 3.2f, 4.5f, .050f, .215f, .030f, .030f, .218f, -.140f)); l.Add(Tr(true, .030f, 4.5f, 5.4f, .030f, .218f, -.140f, .070f, .225f, -.170f));
                    if (v == "nenhuma") l.Add(Tr(false, .022f, 5.4f, 7f, .065f, .214f, -.150f, .070f, .228f, -.200f, .090f, .245f, -.272f));
                    if (orig) { l.Add(Tr(false, .080f, 5.5f, 6.7f, .065f, .228f, -.170f, .136f, .262f, -.330f, .200f, .385f, -.500f)); l.Add(Tr(false, .020f, 6.7f, 7f, .2145f, .397f, -.514f, .2203f, .4243f, -.5649f)); }
                    break;
                case 5:
                    foreach (var h in new[] { new[] { -.133f, -.120f, -.092f, -.079f }, new[] { .128f, .114f, .087f, .070f } }) l.Add(Tr(false, .021f, 0f, 2.6f, h[0], .566f, .279f, h[1], .440f, .310f, h[2], .320f, .303f, h[3], .222f, .185f));
                    foreach (var h in new[] { new[] { -.036f, -.040f, -.046f, -.072f }, new[] { .036f, .032f, .037f, .063f } }) l.Add(Tr(false, .021f, 0f, 2.6f, h[0], .560f, .274f, h[1], .440f, .308f, h[2], .240f, .298f, h[3], .205f, .185f));
                    l.Add(Tr(false, .030f, 2.6f, 3.6f, -.079f, .212f, .190f, -.079f, .205f, -.105f)); l.Add(Tr(false, .030f, 2.6f, 3.6f, .070f, .212f, .190f, .079f, .205f, -.105f));
                    if (orig) { l.Add(Tr(false, .100f, 4f, 4.4f, 0f, .212f, -.120f, 0f, .200f, -.350f)); l.Add(Tr(false, .0275f, 4.4f, 5.5f, .092f, .252f, -.205f, .108f, .270f, -.262f, .146f, .322f, -.320f, .176f, .385f, -.372f, .1845f, .438f, -.430f)); l.Add(Tr(false, .058f, 5.6f, 7f, .1845f, .438f, -.430f, .2185f, .605f, -.664f)); }
                    else
                    {
                        l.Add(Tr(false, .036f, 3.6f, 4f, -.079f, .205f, -.105f, 0f, .207f, -.195f, .079f, .205f, -.105f));
                        if (v == "nenhuma") l.Add(Tr(false, .030f, 4f, 7f, 0f, .207f, -.185f, .085f, .238f, -.250f, .146f, .322f, -.320f, .1845f, .432f, -.423f, .189f, .462f, -.463f));
                        else if (v == "bmw_curto") { l.Add(Tr(false, .034f, 4f, 5.5f, 0f, .207f, -.185f, .092f, .232f, -.252f, .138f, .258f, -.285f)); l.Add(Tr(false, .053f, 5.6f, 7f, .138f, .258f, -.285f, .237f, .319f, -.489f)); }
                        else { l.Add(Tr(false, .032f, 4f, 5.5f, 0f, .207f, -.185f, .085f, .238f, -.250f, .146f, .322f, -.320f, .1845f, .438f, -.430f)); l.Add(Tr(false, .057f, 5.6f, 7f, .1845f, .438f, -.430f, .214f, .628f, -.695f)); }
                    }
                    break;
                case 6:
                    l.Add(Tr(true, .025f, 0f, 2.7f, -.142f, .570f, .296f, -.140f, .465f, .290f, -.132f, .392f, .238f, -.030f, .285f, .228f, .012f, .248f, .178f)); l.Add(Tr(true, .025f, 0f, 2.7f, -.058f, .570f, .295f, -.072f, .450f, .290f, -.050f, .300f, .276f, -.036f, .240f, .250f, -.018f, .205f, .173f));
                    l.Add(Tr(true, .025f, 0f, 2.7f, .059f, .570f, .296f, .020f, .450f, .292f, .004f, .300f, .264f, .020f, .220f, .225f, .031f, .196f, .179f)); l.Add(Tr(true, .025f, 0f, 2.7f, .142f, .570f, .299f, .152f, .452f, .275f, .160f, .390f, .234f, .078f, .277f, .228f, .040f, .242f, .180f));
                    l.Add(Tr(true, .056f, 2.7f, 4.4f, .008f, .223f, .165f, .022f, .215f, .060f, .030f, .222f, -.135f));
                    l.Add(Tr(true, .040f, 4.4f, 5f, .030f, .222f, -.135f, .080f, .330f, -.215f, .1125f, .449f, -.2755f));
                    // da junção real às bocas: um tubo sobe atrás da chapa, cruza e abre duas saídas de cada lado
                    l.Add(Tr(false, .031f, 5f, 5.5f, .1125f, .449f, -.2755f, .104f, .525f, -.297f, .094f, .572f, -.314f)); float fimMv = v == "nenhuma" ? 7f : 6f; if (v != "mv_carbono") l.Add(Tr(false, .027f, 5.2f, 5.5f, .094f, .570f, -.313f, .020f, .640f, -.348f, -.112f, .640f, -.357f));
                    foreach (int s in v == "mv_carbono" ? new[] { 1 } : new[] { 1, -1 })
                    {
                        float ix = s > 0 ? .096f : -.098f, iy = s > 0 ? .580f : .642f, iz = s > 0 ? -.318f : -.352f; l.Add(Tr(false, .024f, 5.5f, fimMv, ix, iy, iz, .112f * s, .640f, -.385f, .154f * s, .680f, -.490f)); l.Add(Tr(false, .024f, 5.5f, fimMv, ix, iy, iz, .122f * s, .597f, -.392f, .185f * s, .6085f, -.4585f));
                        if (v == "nenhuma") continue; float k = v == "mv_carbono" ? .215f : .165f, r = v == "mv_carbono" ? .041f : .036f; l.Add(Tr(false, r, 5.6f, 7f, .154f * s, .680f, -.490f, (.154f + .128f * k) * s, .680f + .352f * k, -.490f - .927f * k)); l.Add(Tr(false, r, 5.6f, 7f, .185f * s, .6085f, -.4585f, (.185f + .105f * k) * s, .6085f + .360f * k, -.4585f - .927f * k));
                    }
                    break;
                case 7:
                    l.Add(Tr(false, .0225f, 0f, 2.7f, .052f, .520f, .262f, .105f, .490f, .328f, .146f, .395f, .300f, .160f, .310f, .135f, .152f, .296f, .060f)); l.Add(Tr(false, .0225f, 0f, 2.7f, .120f, .520f, .255f, .165f, .475f, .310f, .186f, .390f, .268f, .181f, .312f, .120f, .168f, .297f, .060f));
                    if (orig) { l.Add(Tr(false, .035f, 2.7f, 3.6f, .160f, .2965f, .068f, .156f, .298f, -.020f)); l.Add(Tr(false, .043f, 3.6f, 4.4f, .156f, .298f, -.020f, .155f, .303f, -.150f)); l.Add(Tr(false, .029f, 4.4f, 5.5f, .155f, .303f, -.150f, .158f, .307f, -.320f, .188f, .334f, -.388f, .222f, .378f, -.446f)); l.Add(Tr(false, .078f, 5.6f, 6.75f, .222f, .378f, -.446f, .216f, .695f, -.793f)); l.Add(Tr(false, .024f, 6.75f, 7f, .215f, .725f, -.790f, .2145f, .7395f, -.8010f)); l.Add(Tr(false, .022f, 6.75f, 7f, .215f, .680f, -.810f, .2145f, .6975f, -.8340f)); }
                    else if (v == "nenhuma") l.Add(Tr(false, .030f, 2.7f, 7f, .160f, .2965f, .068f, .156f, .299f, -.040f, .158f, .307f, -.320f, .188f, .334f, -.388f, .222f, .378f, -.446f, .2205f, .4305f, -.5035f));
                    else { l.Add(Tr(false, .032f, 2.7f, 5.5f, .160f, .2965f, .068f, .156f, .299f, -.040f, .158f, .307f, -.320f, .188f, .334f, -.388f, .222f, .378f, -.446f)); float k = v == "africa_curto" ? .66f : .97f; var a = new Vector3(.222f, .378f, -.446f); var b = Vector3.Lerp(a, new Vector3(.2145f, .7165f, -.8165f), k); l.Add(Tr(false, .062f, 5.6f, 7f, a.x, a.y, a.z, b.x, b.y, b.z)); }
                    break;
                case 8:
                    // banco dianteiro (blindado na frente do motor) e traseiro (desce pela direita)
                    l.Add(Tr(true, .048f, 0f, 2.8f, -.030f, .500f, .338f, 0f, .440f, .335f, -.010f, .260f, .300f, .015f, .200f, .250f, .030f, .205f, .090f)); l.Add(Tr(true, .055f, 0f, 2.8f, .020f, .620f, -.250f, .110f, .610f, -.300f, .160f, .530f, -.295f, .125f, .430f, -.285f, .110f, .385f, -.300f));
                    if (orig) { l.Add(Tr(false, .130f, 3.6f, 6.3f, .010f, .210f, .060f, .010f, .240f, -.110f, 0f, .250f, -.230f)); l.Add(Tr(false, .075f, 6.2f, 6.8f, .090f, .230f, -.100f, .098f, .200f, -.262f)); l.Add(Tr(false, .075f, 6.2f, 6.8f, -.090f, .230f, -.100f, -.094f, .200f, -.260f)); l.Add(Tr(false, .020f, 6.8f, 7f, .0885f, .2157f, -.2389f, .0999f, .1946f, -.2803f)); l.Add(Tr(false, .020f, 6.8f, 7f, -.0845f, .2197f, -.2400f, -.0961f, .1935f, -.2785f)); }
                    else
                    {
                        // das duas pontas reais do coletor (frente e trás) até as bocas
                        bool alto = v == "ducati_alto"; float fimD = v == "nenhuma" ? 7f : 5.5f;
                        if (alto)
                        {
                            l.Add(Tr(false, .029f, 2.8f, 3.8f, -.054f, .206f, .086f, -.041f, .2045f, -.010f, -.005f, .2042f, -.130f, .022f, .205f, -.196f)); l.Add(Tr(false, .029f, 2.8f, 3.8f, .0842f, .388f, -.2725f, .071f, .290f, -.264f, .044f, .210f, -.262f)); l.Add(Tr(false, .040f, 3.8f, 4.2f, .022f, .205f, -.196f, .058f, .210f, -.292f));
                            l.Add(Tr(false, .031f, 4.2f, 5.2f, .058f, .210f, -.292f, .114f, .302f, -.352f, .138f, .428f, -.385f, .139f, .542f, -.441f, .121f, .632f, -.480f)); l.Add(Tr(false, .026f, 5.2f, 5.5f, .121f, .632f, -.480f, .098f, .695f, -.503f, .066f, .748f, -.535f)); l.Add(Tr(false, .026f, 5.2f, 5.5f, .121f, .632f, -.480f, .050f, .676f, -.468f, -.044f, .706f, -.484f, -.066f, .748f, -.535f));
                            foreach (int s in new[] { 1, -1 }) l.Add(Tr(false, .045f, 5.6f, 7f, .066f * s, .748f, -.535f, .078f * s, .8346f, -.7585f));
                        }
                        else
                        {
                            l.Add(Tr(false, .029f, 2.8f, fimD, -.054f, .206f, .086f, -.058f, .2045f, -.010f, -.088f, .204f, -.155f, -.122f, .2055f, -.290f)); l.Add(Tr(false, .029f, 2.8f, fimD, .0842f, .388f, -.2725f, .0865f, .270f, -.2765f, .100f, .2125f, -.3115f, .1125f, .2053f, -.349f)); l.Add(Tr(false, .017f, 4f, 4.4f, -.098f, .2042f, -.190f, .010f, .202f, -.246f, .102f, .236f, -.286f));
                            foreach (int s in new[] { 1, -1 }) if (v == "nenhuma") l.Add(Tr(false, .029f, 6.4f, 7f, s > 0 ? .1125f : -.122f, .2055f, s > 0 ? -.349f : -.290f, s > 0 ? .1317f : -.145f, .2090f, s > 0 ? -.408f : -.3715f)); else l.Add(Tr(false, .048f, 5.6f, 7f, s > 0 ? .1125f : -.122f, .2055f, s > 0 ? -.349f : -.290f, s > 0 ? .179f : -.180f, .2160f, s > 0 ? -.5535f : -.4965f));
                        }
                    }
                    break;
                case 9:
                    // linha de centro medida no modelo (Tools/CG160/coletor.py); os outros sistemas saem da mesma porta do cabeçote
                    l.Add(Tr(false, .0165f, 0f, 2.6f, .049f, .5335f, .147f, .0596f, .5126f, .2053f, .0798f, .4637f, .2363f, .0974f, .4067f, .2285f, .1079f, .3554f, .1993f, .1204f, .2798f, .1512f, .1293f, .239f, .1083f));
                    if (orig) { l.Add(Tr(false, .0195f, 2.6f, 5.4f, .1293f, .239f, .1083f, .1365f, .2275f, .0349f, .1404f, .2309f, -.1f, .1443f, .2372f, -.2648f)); l.Add(Tr(false, .056f, 5.6f, 6.8f, .150f, .270f, -.36f, .176f, .365f, -.58f, .177f, .465f, -.82f)); l.Add(Tr(false, .009f, 6.8f, 7f, .1765f, .4745f, -.8324f, .1765f, .483f, -.8506f)); }
                    else if (v == "nenhuma") l.Add(Tr(false, .0159f, 2.6f, 7f, .1293f, .239f, .1083f, .1365f, .2275f, .0349f, .1403f, .23f, -.08f, .1422f, .2325f, -.15f, .144f, .235f, -.21f, .1475f, .24f, -.27f, .153f, .249f, -.32f));
                    else if (v == "cg160_curto") { l.Add(Tr(false, .0159f, 2.6f, 5.5f, .1293f, .239f, .1083f, .1365f, .2275f, .0349f, .141f, .227f, -.08f, .1525f, .224f, -.215f)); l.Add(Tr(false, .042f, 5.6f, 7f, .1525f, .224f, -.215f, .185f, .2653f, -.461f)); }
                    else { float L = v == "cg160_mini" ? .375f : .575f; var a = new Vector3(.1495f, .246f, -.29f); var e = (v == "cg160_mini" ? new Vector3(.036f, .19f, -.52f) : new Vector3(.03f, .205f, -.525f)).normalized; var b = a + e * L; l.Add(Tr(false, .0159f, 2.6f, 5.5f, .1293f, .239f, .1083f, .1365f, .2275f, .0349f, .1403f, .23f, -.08f, .1425f, .2325f, -.15f, a.x, a.y, a.z)); l.Add(Tr(false, v == "cg160_mini" ? .045f : .041f, 5.6f, 7f, a.x, a.y, a.z, b.x, b.y, b.z)); }
                    break;
            }
            return l;
        }
    }
}
