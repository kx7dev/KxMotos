using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Honda CG 160 Fan 2025 (tipo 9). Medidas do próprio modelo já em escala real (Tools/CG160/preparar.py e medir.py) e do
    /// manual do proprietário D2203-MAN-1332. Documentação: docs/cg160/CG160.md.
    /// </summary>
    public static class MotoCG160
    {
        public const int Tipo = 9;

        public static MotoSpec Ficha => new MotoSpec
        {
            Nome = "Honda CG 160 Fan 2025", Pasta = "MotoCG160", Escala = 1f,
            RodaFrente = "Roda_diant_borracha", RodaTras = "Roda_tras_borracha", Pneu = "cg_borracha_pneu",
            GiraFrente = new[] { "Roda_diant_aro", "Roda_diant_disco" }, GiraTras = new[] { "Roda_tras_aro", "Roda_tras_coroa" },
            EixoFrente = new Vector3(0f, .3079f, .6551f), EixoTras = new Vector3(0f, .3068f, -.6562f),
            Direcao = new[]
            {
                "Guidao", "Guidao_comandos", "Punho_direito", "Punho_esquerdo", "Manete_freio", "Manete_embreagem", "Mesa", "Garfo_tubos", "Garfo_inferior",
                "Paralama_diant", "Cabo_freio", "Cabos_direcao", "Retrovisor_dir", "Retrovisor_esq", "Frente", "Frente_abas", "Farol_carcaca", "Farol_refletor", "Farol_vidro",
                "Painel", "Painel_vidro", "Painel_gravura", "cg_tela", "Seta_frente_dir", "Seta_frente_esq", "Seta_vidro_frente_dir", "Seta_vidro_frente_esq", "Seta_lampada_frente_dir", "Seta_lampada_frente_esq"
            },
            ColunaEm = new Vector3(0f, .8f, .34412f), ColunaEixo = new Vector3(0f, .88634f, -.46304f),   // cáster 27°35' e trail de 107 mm (manual, p. 110)
            Quadril = new Vector3(0f, .925f, -.300f), Pe = new Vector3(.222f, .305f, -.092f), PontaPedaleira = new Vector3(.260f, .290f, -.096f),
            Manopla = new Vector3(.27149f, 1.04194f, .20458f), ManoplaEsq = new Vector3(-.27180f, 1.04187f, .19833f),
            EixoManopla = new Vector3(.91457f, -.04765f, -.40162f), EixoManoplaEsq = new Vector3(-.91485f, -.04816f, -.40091f),
            PontaGuidao = new Vector3(.3307f, 1.0389f, .1786f), LateralMotor = new Vector3(.180f, .40f, 0f), Alca = new Vector3(.165f, .885f, -.78f), Rabeta = new Vector3(0f, .492f, -1.045f),
            QuadrilGarupa = new Vector3(0f, .958f, -.625f), PeGarupa = new Vector3(.195f, .452f, -.430f), AlcaGarupa = new Vector3(.160f, .905f, -.760f),
            Escape = new Vector3(.1765f, .4830f, -.8506f), EscapeDir = new Vector3(0f, .42305f, -.90611f),
            Pintura = new[] { "Pintura_cg" },
            CorFabrica = "Azul Perolizado", MaoManete = new Vector3(.01f, .068f, .009f),
            Maos = new MaosFicha
            {
                raioManopla = .0136f, raioManete = .0062f,
                maneteDir = new[] { new Vector3(-.0559f, .0669f, -.0079f), new Vector3(-.0152f, .0707f, -.0087f), new Vector3(.0250f, .0905f, -.0120f) },
                maneteEsq = new[] { new Vector3(-.0513f, .0618f, -.0105f), new Vector3(-.0196f, .0735f, -.0125f), new Vector3(.0200f, .1000f, -.0140f) },
                giroDir = new Vector3(12f, 0f, 0f), giroEsq = new Vector3(12f, 15f, 0f), deslocDir = new Vector2(.02f, 0f), deslocEsq = new Vector2(.02f, .015f), dedosDir = 2, dedosEsq = 3
            },
            Balanca = new[] { "Balanca_braco", "Balanca_freio", "Corrente" }, PivoBalanca = new Vector3(0f, .167f, 1.5346f)
        };

        /// <summary>
        /// Ficha de física. Do manual: 162,7 cm³, 57,3 × 63,096 mm, 14,4 cv a 8.000 rpm e 1,41 kgf.m a 6.750 rpm (gasolina), lenta 1.400 rpm, câmbio 2,785 / 1,695 /
        /// 1,300 / 1,066 / 0,916, primária 3,136, final 44/15, curso 135/106 mm, 119 kg a seco, 14 L. Calibração do jogo: massa rodando (fluidos e
        /// piloto de 75 kg), centro de massa, aderência, arrasto, inércias, molas, pontos intermediários do torque e o corte.
        /// Corte de 9.500 rpm: a Honda não publica; é o começo da faixa vermelha impressa no painel (entre 9 e 10 mil).
        /// </summary>
        public static MotoFisica Fisica() => new MotoFisica
        {
            Nome = "Honda CG 160 Fan 2025",
            Massa = 206f, GripMu = .97f, CgAltura = .60f, CgTras = .605f,
            CursoFrente = .135f, CursoTras = .106f, FrequenciaFrente = 2.35f, FrequenciaTras = 2.75f, Agilidade = 1.15f,
            FreioDiantG = .74f, FreioTrasG = .33f, Cbs = .35f, DragCdA = .42f,
            RaioGiro = .42f, AmortGrau = 1.75f, InerciaMotor = .026f, EmbreagemNm = 46f,
            Idle = 1400f, LentaFria = 350f, Corte = 9500f, EngBrakeK = .90f,
            Torque = new[] { new Vector2(1400f, 9.2f), new Vector2(2500f, 11.0f), new Vector2(4000f, 12.5f), new Vector2(5500f, 13.4f), new Vector2(6750f, 13.83f),
                             new Vector2(8000f, 12.64f), new Vector2(8800f, 10.9f), new Vector2(9500f, 8.9f) },
            Marchas = new[] { 2.785f, 1.695f, 1.300f, 1.066f, .916f }, Primaria = 3.136f, Final = 44f / 15f,
            ExplosoesPorVolta = .5f, CilAmp = new[] { 1f }, ColetorSeg = .0046f, ColetorMix = .27f, Grito = 0f, Admissao = .68f, Aspereza = .78f, PipocoNivel = 0f,
            ProtecaoVento = .06f, CoroaDentes = 44, ArrefecimentoLiquido = false, Abs = false
        };

        /// <summary>Peças da CG que se mexem além de rodas, garfo e balança: amortecedores, flexível do freio e cavalete.</summary>
        public static void PecasVivas(MotoController m) => (m.GetComponent<MotoCG160Pecas>() ?? m.gameObject.AddComponent<MotoCG160Pecas>()).Montar(m);
    }

    /// <summary>
    /// Amortecedores duplos que comprimem de verdade (o olhal de baixo anda com a balança, o de cima fica no quadro e a mola encurta
    /// entre os dois), flexível do freio entre o garfo e a mesa, e cavalete lateral que abre com a moto estacionada.
    /// Tudo por ossos na GPU: por quadro só mudam quatro transforms.
    /// </summary>
    [DefaultExecutionOrder(130)]   // depois da balança (MotoController) e do curso do garfo (MotoCursoVisual, 110)
    public sealed class MotoCG160Pecas : MonoBehaviour
    {
        sealed class Amortecedor { public Transform baixo, cima, braco; public Vector3 olhalBaixo, olhalCima; public Vector3 repouso; }
        readonly List<Amortecedor> amortecedores = new List<Amortecedor>();
        readonly List<Object> criados = new List<Object>();
        MotoController moto; Transform cavalete, modelo; Vector3 charneira, dirAberto; float abertura = -1f; int tipo = -1;
        // pontos medidos no modelo (LeanPivot): centros dos olhais e da charneira do cavalete
        static readonly Vector3 OlhalBaixo = new Vector3(.1038f, .3535f, -.6297f), OlhalCima = new Vector3(.0985f, .6900f, -.4485f);
        static readonly Vector3 Charneira = new Vector3(-.131f, .2565f, -.108f), PontaPe = new Vector3(-.290f, .094f, -.122f);

        public int Amortecedores => amortecedores.Count;
        public float CompressaoAmortecedor { get { float c = 0f; foreach (var a in amortecedores) if (a.baixo != null) c = Mathf.Max(c, a.repouso.magnitude - (a.cima.position - a.baixo.position).magnitude); return c; } }
        public bool CavaleteAberto => abertura > .5f;

        public void Limpar()
        {
            foreach (var o in criados) if (o != null) Destroy(o);
            criados.Clear(); amortecedores.Clear(); cavalete = null; abertura = -1f;
        }
        void OnDestroy() => Limpar();

        public void Montar(MotoController m)
        {
            Limpar(); moto = m; tipo = m.tipoModelo; if (tipo != MotoCG160.Tipo) return;
            var lean = m.leanPivot;
            foreach (var r in lean.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Amortecedor_dir" || r.name == "Amortecedor_esq") Amortecer(r, r.name == "Amortecedor_dir" ? 1f : -1f);
                else if (r.name == "Cabo_freio") Flexivel(r);
                else if (r.name == "Cavalete") { cavalete = r.transform; modelo = cavalete.parent; posCavalete = cavalete.localPosition; rotCavalete = cavalete.localRotation; }
            }
        }
        Vector3 posCavalete; Quaternion rotCavalete;

        Transform Osso(string nome, Transform pai, Vector3 noLean)
        {
            var t = new GameObject(nome).transform; t.SetParent(pai, false); t.SetPositionAndRotation(moto.leanPivot.TransformPoint(noLean), moto.leanPivot.rotation); criados.Add(t.gameObject); return t;
        }

        void Pele(MeshRenderer r, Mesh malha, Transform a, Transform b)
        {
            var g = new GameObject(r.name + "_vivo") { layer = r.gameObject.layer }; g.transform.SetParent(r.transform, false);
            var lw = r.transform.localToWorldMatrix; malha.bindposes = new[] { a.worldToLocalMatrix * lw, b.worldToLocalMatrix * lw };
            var s = g.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = malha; s.bones = new[] { a, b }; s.rootBone = a; s.quality = SkinQuality.Bone2; s.updateWhenOffscreen = true;
            s.sharedMaterials = r.sharedMaterials; s.shadowCastingMode = r.shadowCastingMode; s.receiveShadows = r.receiveShadows; r.forceRenderingOff = true;
            g.AddComponent<CaboFlexivel>().Configurar(r, s, malha); criados.Add(g);   // visibilidade, pintura e materiais seguem a peça original
        }

        void Amortecer(MeshRenderer r, float lado)
        {
            var src = r.GetComponent<MeshFilter>().sharedMesh; if (src == null || !src.isReadable) return;
            var lean = moto.leanPivot; var braco = moto.BalancaTras; if (braco == null) return;
            Vector3 b = OlhalBaixo, c = OlhalCima; b.x *= lado; c.x *= lado;
            var baixo = Osso(r.name + "_baixo", lean, b); var cima = Osso(r.name + "_cima", lean, c);
            var M = lean.worldToLocalMatrix * r.transform.localToWorldMatrix; var v = src.vertices; var eixo = c - b; float L = eixo.magnitude; eixo /= L;
            var malha = Instantiate(src); malha.name = src.name + "_curso"; var pesos = new BoneWeight[v.Length]; var ilha = Ilhas(v, src.triangles);
            var faixa = new Dictionary<int, Vector2>(); var t = new float[v.Length]; var raio = new Dictionary<int, float>();
            for (int i = 0; i < v.Length; i++)
            {
                var q = M.MultiplyPoint3x4(v[i]) - b; t[i] = Vector3.Dot(q, eixo); float d = (q - eixo * t[i]).magnitude; int k = ilha[i];
                faixa[k] = faixa.TryGetValue(k, out var f) ? new Vector2(Mathf.Min(f.x, t[i]), Mathf.Max(f.y, t[i])) : new Vector2(t[i], t[i]); raio[k] = raio.TryGetValue(k, out var e) ? Mathf.Max(e, d) : d;
            }
            for (int i = 0; i < v.Length; i++)
            {
                var f = faixa[ilha[i]]; float w;   // peso do olhal de cima
                bool mola = f.y - f.x > .18f && raio[ilha[i]] > .019f;
                if (mola) w = Mathf.InverseLerp(f.x + .006f, f.y - .006f, t[i]);
                else w = (f.x + f.y) * .5f > L * .72f ? 1f : 0f;
                pesos[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - w, boneIndex1 = 1, weight1 = w };
            }
            malha.boneWeights = pesos; Pele(r, malha, baixo, cima);
            amortecedores.Add(new Amortecedor { baixo = baixo, cima = cima, braco = braco, olhalBaixo = braco.InverseTransformPoint(baixo.position), olhalCima = c, repouso = c - b });
        }

        void Flexivel(MeshRenderer r)
        {
            var src = r.GetComponent<MeshFilter>().sharedMesh; Transform garfo = null; if (src == null || !src.isReadable || moto.steerPivot == null) return;
            foreach (var x in moto.steerPivot.GetComponentsInChildren<MeshRenderer>(true)) if (x.name == "Garfo_inferior") garfo = x.transform; if (garfo == null) return;
            var ponto = new Vector3(.09f, .6f, .5f); var baixo = Osso("Cabo_freio_garfo", garfo, ponto); var cima = Osso("Cabo_freio_mesa", moto.steerPivot, ponto);
            var M = moto.leanPivot.worldToLocalMatrix * r.transform.localToWorldMatrix; var v = src.vertices; var pesos = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++) { float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.47f, .70f, M.MultiplyPoint3x4(v[i]).y)); pesos[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - w, boneIndex1 = 1, weight1 = w }; }
            var malha = Instantiate(src); malha.name = src.name + "_flex"; malha.boneWeights = pesos; Pele(r, malha, baixo, cima);
        }

        static int[] Ilhas(Vector3[] v, int[] tri)
        {
            var pai = new int[v.Length]; var mapa = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < pai.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 20000f); if (mapa.TryGetValue(k, out int j)) pai[i] = j; else { pai[i] = i; mapa[k] = i; } }
            int R(int i) { while (pai[i] != i) { pai[i] = pai[pai[i]]; i = pai[i]; } return i; }
            for (int i = 0; i < tri.Length; i += 3) { pai[R(tri[i + 1])] = R(tri[i]); pai[R(tri[i + 2])] = R(tri[i]); }
            for (int i = 0; i < pai.Length; i++) pai[i] = R(i); return pai;
        }

        void LateUpdate()
        {
            if (moto == null || moto.tipoModelo != tipo) { if (amortecedores.Count > 0) Limpar(); return; }
            if (tipo != MotoCG160.Tipo) return;
            var lean = moto.leanPivot;
            foreach (var a in amortecedores)
            {
                if (a.baixo == null || a.cima == null || a.braco == null) continue;
                Vector3 b = a.braco.TransformPoint(a.olhalBaixo), c = lean.TransformPoint(a.olhalCima);
                var giro = Quaternion.FromToRotation(lean.TransformDirection(a.repouso), c - b) * lean.rotation; a.baixo.SetPositionAndRotation(b, giro); a.cima.SetPositionAndRotation(c, giro);
            }
            if (cavalete == null) return;
            float alvo = moto.Parked ? 1f : 0f; if (abertura < 0f) abertura = alvo; else if (Mathf.Approximately(abertura, alvo)) { if (cavaletePosto) return; }
            abertura = Mathf.MoveTowards(abertura, alvo, Time.deltaTime * 3.2f); cavaletePosto = Mathf.Approximately(abertura, alvo);
            // aberto: o pé desce até o chão com a moto inclinada no descanso (kickstandLean); recolhido: deitado para trás, junto do quadro
            Vector3 modeloDir = PontaPe - Charneira; float comp = modeloDir.magnitude, inc = moto.kickstandLean * Mathf.Deg2Rad; float melhor = 0f, erro = 9f;
            for (int g = 10; g <= 50; g++) { float x = Charneira.x - comp * Mathf.Sin(g * Mathf.Deg2Rad), y = Charneira.y - comp * Mathf.Cos(g * Mathf.Deg2Rad), e = Mathf.Abs(y * Mathf.Cos(inc) + x * Mathf.Sin(inc)); if (e < erro) { erro = e; melhor = g * Mathf.Deg2Rad; } }
            var aberto = Quaternion.FromToRotation(modeloDir, new Vector3(-Mathf.Sin(melhor), -Mathf.Cos(melhor), .10f)); var fechado = Quaternion.FromToRotation(modeloDir, new Vector3(-.06f, -.05f, -1f));
            var q = Quaternion.Slerp(fechado, aberto, Mathf.SmoothStep(0f, 1f, abertura));
            cavalete.localPosition = posCavalete; cavalete.localRotation = rotCavalete;
            var P = lean.worldToLocalMatrix * cavalete.localToWorldMatrix; var giroL = Matrix4x4.Translate(Charneira) * Matrix4x4.Rotate(q) * Matrix4x4.Translate(-Charneira) * P;
            cavalete.SetPositionAndRotation(lean.TransformPoint(giroL.GetColumn(3)), lean.rotation * Quaternion.LookRotation(giroL.GetColumn(2), giroL.GetColumn(1)));
        }
        bool cavaletePosto;
    }
}
