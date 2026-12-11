using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Assa as superfícies ópticas das motos (faróis, setas, lanternas) com o JOGO rodando: recorta a própria lente de
    /// cada conjunto (por material + caixa em mm no LeanPivot), afasta 0,3 mm e grava em Resources/Optica uma malha com a
    /// posição em milímetros da lâmpada no UV0, mais a ficha (Resources/Optica/lampadas.json) com a matriz
    /// objeto→lâmpada e a superfície z(x,y) da lente. Repete para as frentes e rabetas alternativas da oficina.
    /// Uso (cópia de QA): -executeMethod KxMotos.EditorTools.KxOpticaMedir.Batch [-kxMotos 5]
    /// </summary>
    [InitializeOnLoad]
    public static class KxOpticaMedir
    {
        const string Chave = "kx.optica.medir", ChaveFim = "kx.optica.medir.fim", Pasta = "Assets/KxMotos/Resources/Optica";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        sealed class Spec
        {
            public int moto, lado; public string nome, layout, peca; public string[] mats; public Vector3 a, b; public int sentido = 1; public float nMin = -.2f;
            /// <summary>Lente projetada sobre a carcaça: cantos em mm (dentro-baixo, fora-baixo, fora-cima, dentro-cima), lado direito; deslocE = quanto o lado esquerdo do modelo fica mais para fora.</summary>
            public Vector2[] quad; public float deslocE;
            /// <summary>Contorno convexo livre (em vez dos quatro cantos) e o meio da lâmpada, em mm: lanterna da XJ6, cujo modelo tem cascas sobrepostas.</summary>
            public Vector2[] contorno; public Vector2 centro; public string variante = "", slot = "";
        }
        static Spec S(int moto, string nome, string layout, int sentido, int lado, string mats, float x0, float x1, float y0, float y1, float z0, float z1, float nMin = -.2f, string peca = null) =>
            new Spec { moto = moto, nome = nome, layout = layout, sentido = sentido, lado = lado, mats = mats.Split('|'), a = new Vector3(x0, y0, z0), b = new Vector3(x1, y1, z1), nMin = nMin, peca = peca };

        static Spec P(int moto, string nome, string layout, int lado, string peca, float deslocE, string slot, string variante, params float[] q) =>
            new Spec { moto = moto, nome = nome, layout = layout, lado = lado, mats = new string[0], peca = peca, deslocE = deslocE, slot = slot, variante = variante,
                       quad = new[] { new Vector2(q[0], q[1]), new Vector2(q[2], q[3]), new Vector2(q[4], q[5]), new Vector2(q[6], q[7]) } };

        static Spec C(int moto, string nome, string layout, int sentido, string peca, float cx, float cy, params float[] q)
        {
            var c = new Vector2[q.Length / 2]; for (int i = 0; i < c.Length; i++) c[i] = new Vector2(q[i * 2], q[i * 2 + 1]);
            return new Spec { moto = moto, nome = nome, layout = layout, sentido = sentido, mats = new string[0], peca = peca, centro = new Vector2(cx, cy), contorno = c, quad = new[] { c[0], c[0], c[0], c[0] } };
        }

        // caixas em mm no LeanPivot (ArtSources/Iluminacao/levantamento)
        static readonly Spec[] Lista =
        {
            S(0, "farol", "XJ6_FAROL", 1, 0, "vidrofarol", -145, 145, 715, 975, 500, 760),
            S(0, "seta_fe", "SETA_LAMPADA", 1, -1, "vidrofarol", -265, -175, 930, 990, 480, 560),
            S(0, "seta_fd", "SETA_LAMPADA", 1, 1, "vidrofarol", 175, 265, 930, 990, 480, 560),
            C(0, "lanterna", "XJ6_LANT", -1, "chassis", 6, 860, -39,903.5f, 6,906.5f, 51,903.5f, 59,901, 64.5f,893, 65.5f,883, 64,869, 58,842.5f, 13,829.5f, -1,829.5f, -46,842.5f, -52,869, -53.5f,883, -52.5f,893, -47,901),
            S(0, "seta_te", "SETA_LAMPADA", -1, -1, "xj6", -190, -100, 600, 830, -1150, -780, .05f, "parabarro"),
            S(0, "seta_td", "SETA_LAMPADA", -1, 1, "xj6", 112, 200, 600, 830, -1150, -780, .05f, "parabarro"),
            S(3, "farol", "CB500X_FAROL", 1, 0, "glassfarol", -120, 120, 880, 1060, 500, 700),
            S(3, "seta_fe", "SETA_HONDA", 1, -1, "glasspisca", -250, -165, 1010, 1060, 470, 510),
            S(3, "seta_fd", "SETA_HONDA", 1, 1, "glasspisca", 165, 250, 1010, 1060, 470, 510),
            S(3, "lanterna", "CB500X_LANT", -1, 0, "glassfarol", -75, 75, 850, 935, -980, -890),
            S(3, "seta_te", "SETA_HONDA", -1, -1, "glasspisca", -320, -60, 600, 1000, -1250, -700),
            S(3, "seta_td", "SETA_HONDA", -1, 1, "glasspisca", 60, 320, 600, 1000, -1250, -700),
            S(4, "farol", "TWISTER_FAROL", 1, 0, "translucido_incolor", -105, 110, 705, 885, 560, 690),
            S(4, "farol", "H4", 1, 0, "vidro óptico", -150, 150, 660, 1000, 430, 800),   // frentes alternativas da oficina
            S(4, "setam_e", "SETA_LAMPADA", 1, -1, "vidro óptico", -200, -90, 660, 1000, 400, 800),   // setas próprias do farol redondo
            S(4, "setam_d", "SETA_LAMPADA", 1, 1, "vidro óptico", 90, 200, 660, 1000, 400, 800),
            S(4, "seta_fe", "SETA_HONDA", 1, -1, "translucido_incolor", -170, -80, 945, 1000, 470, 520),
            S(4, "seta_fd", "SETA_HONDA", 1, 1, "translucido_incolor", 80, 170, 945, 1000, 470, 520),
            S(4, "lanterna", "TWISTER_LANT", -1, 0, "lanterna", -65, 65, 815, 890, -830, -740),
            S(4, "seta_te", "SETA_HONDA", -1, -1, "translucido_incolor", -180, -85, 705, 765, -950, -890),
            S(4, "seta_td", "SETA_HONDA", -1, 1, "translucido_incolor", 85, 180, 705, 765, -950, -890),
            S(5, "farol_e", "BMW_FAROL", 1, -1, "vidro", -215, -60, 728, 860, 680, 850),
            S(5, "farol_d", "BMW_FAROL", 1, 1, "vidro", 45, 200, 728, 860, 680, 850),
            // seta no relevo moldado embaixo da capa do retrovisor (no modelo real também fica ali)
            P(5, "seta_fe", "SETA_FITA", -1, "retrov", 12f, "", "", 314f, 1119.5f, 388f, 1136f, 394f, 1152.5f, 314f, 1125.5f),
            P(5, "seta_fd", "SETA_FITA", 1, "retrov", 12f, "", "", 314f, 1119.5f, 388f, 1136f, 394f, 1152.5f, 314f, 1125.5f),
            S(5, "tras_e", "BMW_TRAS", -1, -1, "luzdefreio", -180, -70, 915, 950, -965, -930),
            S(5, "tras_d", "BMW_TRAS", -1, 1, "luzdefreio", 70, 180, 915, 950, -965, -930),
            S(5, "refletor", "REFL", -1, 0, "luzdefreio", -50, 52, 895, 930, -970, -950),
            S(6, "farol", "MV_FAROL", 1, 0, "glass_b", -115, 115, 735, 960, 480, 720),
            S(6, "seta_fe", "SETA_LED", 1, -1, "glass_b", -305, -220, 700, 735, 360, 430),
            S(6, "seta_fd", "SETA_LED", 1, 1, "glass_b", 220, 305, 700, 735, 360, 430),
            S(6, "tras", "MV_TRAS", -1, 0, "glass_b", -195, 195, 795, 905, -750, -540),
            S(7, "farol", "AFRICA_FAROL", 1, 0, "lente", -170, 170, 1000, 1135, 600, 710),
            // módulos de curva da oficina: nos painéis embaixo dos faróis, onde a Adventure Sports tem os dela
            P(7, "curva_e", "CURVA", -1, "frente", 0f, "LuzFarol", "curva", 47f, 984.5f, 86f, 984.5f, 93f, 1003f, 54f, 1004.5f),
            P(7, "curva_d", "CURVA", 1, "frente", 0f, "LuzFarol", "curva", 47f, 984.5f, 86f, 984.5f, 93f, 1003f, 54f, 1004.5f),
            S(7, "seta_fe", "SETA_HONDA", 1, -1, "farois", -330, -230, 1175, 1220, 510, 545),
            S(7, "seta_fd", "SETA_HONDA", 1, 1, "farois", 230, 330, 1175, 1220, 510, 545),
            S(7, "lanterna", "AFRICA_LANT", -1, 0, "farois", -75, 75, 950, 1020, -1050, -910),
            S(7, "refletor", "REFL", -1, 0, "farois", -55, 55, 885, 915, -990, -970),
            S(7, "seta_te", "SETA_HONDA", -1, -1, "farois", -215, -110, 890, 935, -970, -930),
            S(7, "seta_td", "SETA_HONDA", -1, 1, "farois", 110, 215, 890, 935, -970, -930),
            S(8, "farol", "DUCATI_FAROL", 1, 0, "glass_500ox", -150, 150, 710, 820, 610, 780),
            S(8, "seta_fe", "SETA_DUCATI", 1, -1, "glass_500ox", -280, -200, 890, 930, 455, 510),
            S(8, "seta_fd", "SETA_DUCATI", 1, 1, "glass_500ox", 200, 285, 890, 930, 455, 510),
            S(8, "tras", "DUCATI_TRAS", -1, 0, "glass_500ox", -135, 137, 855, 1010, -705, -530),
            S(9, "farol", "CG160_FAROL", 1, 0, "cg_vidro_farol", -90, 95, 765, 935, 490, 605),
            S(9, "seta_fe", "CG160_SETA", 1, -1, "cg_vidro_pisca", -240, -135, 915, 985, 465, 510),
            S(9, "seta_fd", "CG160_SETA", 1, 1, "cg_vidro_pisca", 135, 240, 915, 985, 465, 510),
            S(9, "lanterna", "CG160_LANT", -1, 0, "cg_lanterna_lente", -80, 85, 825, 900, -965, -895),
            S(9, "seta_te", "CG160_SETA", -1, -1, "cg_vidro_pisca", -190, -60, 690, 765, -975, -880),
            S(9, "seta_td", "CG160_SETA", -1, 1, "cg_vidro_pisca", 60, 190, 690, 765, -975, -880),
            S(9, "refletor", "REFL", -1, 0, "cg_refletor", -60, 65, 690, 790, -1060, -930),
        };

        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        static bool soProjetadas;   // -kxSoProjetadas: mantém as lentes já assadas e refaz só as projetadas na carcaça
        static int motoIdx, ultimoQuadro = -1, espera, etapa = -2, varIdx, quadros;
        static float t0;
        static List<(MotoSlot? slot, string id)> variantes;
        static readonly StringBuilder rel = new StringBuilder();
        static readonly List<KxIluminacaoMoto.Lampada> fichas = new List<KxIluminacaoMoto.Lampada>();

        static KxOpticaMedir()
        {
            if (SessionState.GetInt(ChaveFim, -1) >= 0) { EditorApplication.delayCall += Encerrar; return; }
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = true;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = true;
            Directory.CreateDirectory("Logs/Visual"); Directory.CreateDirectory(Pasta);
            Args();
            KxFotoPrimeiraPessoa.GuardarPrefs(ArquivoPrefs());
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2);
            PlayerPrefs.SetInt("kx_moto", motos[0]);
            for (int k = 0; k < 12; k++) PlayerPrefs.SetFloat("kx_rabeta_gasta_" + k, 0f);   // rabeta inteira (o valor salvo volta no fim)
            PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_optica.txt");
        static void Args()
        {
            var a = Environment.GetCommandLineArgs();
            soProjetadas = Array.IndexOf(a, "-kxSoProjetadas") >= 0;
            int i = Array.IndexOf(a, "-kxMotos");
            if (i >= 0 && i + 1 < a.Length) motos = a[i + 1].Split(',').Select(s => int.Parse(s, inv)).ToArray();
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (espera == 0)
                {
                    Args(); KxIluminacaoMoto.Desligado = true;
                    // motos que não foram pedidas agora mantêm o que já estava assado
                    string antigo = Pasta + "/lampadas.json";
                    if (File.Exists(antigo)) fichas.AddRange(JsonUtility.FromJson<KxIluminacaoMoto.ListaLampadas>(File.ReadAllText(antigo)).lampadas.Where(l => !motos.Contains(l.moto) || soProjetadas && !Lista.Any(q => q.quad != null && q.moto == l.moto && q.nome == l.nome)));
                }
                if (++espera < 60) return;
                if (motoIdx >= motos.Length) { Finalizar(0); return; }
                Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static void Passo()
        {
            int alvo = motos[motoIdx]; var g = KxGame.Instance;
            if (g.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo)
            {
                if (etapa != -1) { g.TrocarMoto(alvo); etapa = -1; t0 = Time.time; }
                if (Time.time - t0 > 20f) { rel.AppendLine($"{alvo}: não trocou"); motoIdx++; etapa = -2; }
                return;
            }
            var m = g.LocalMoto; var mont = m.GetComponent<MotoMontagem>();
            if (etapa < 0)
            {
                foreach (var l in m.GetComponentsInChildren<KxIluminacaoMoto>()) UnityEngine.Object.DestroyImmediate(l);
                m.input.enabled = false;
                variantes = new List<(MotoSlot?, string)> { (null, "original") };
                if (mont != null)
                    foreach (var t in new[] { MotoSlot.Frente, MotoSlot.Rabeta })
                    {
                        var s = mont.Encontrar(t); if (s == null) continue;
                        foreach (var v in s.variantes) if (v.id != "original" && v.id != "nenhuma") variantes.Add((t, v.id));
                    }
                varIdx = 0; quadros = 0; etapa = 0; t0 = Time.time; Vestir(mont); return;
            }
            if (Time.time - t0 < 2f || ++quadros < 5) return;
            Assar(m, mont, alvo);
            if (++varIdx >= variantes.Count) { mont?.CancelarPrevia(); motoIdx++; etapa = -2; return; }
            Vestir(mont); quadros = 0;
        }

        static void Vestir(MotoMontagem mont)
        {
            if (mont == null) return;
            foreach (var t in new[] { MotoSlot.Frente, MotoSlot.Rabeta, MotoSlot.Placa })
            {
                var s = mont.Encontrar(t); if (s == null) continue;
                mont.Prever(s, variantes[varIdx].slot == t ? variantes[varIdx].id : "original");
            }
        }

        static void Assar(MotoController m, MotoMontagem mont, int alvo)
        {
            var (slotV, idV) = variantes[varIdx];
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var objVar = slotV != null ? mont.Encontrar(slotV.Value).objeto : null;
            if (slotV != null && objVar == null) { rel.AppendLine($"{alvo} {slotV}/{idV}: sem objeto"); return; }
            var rs = (objVar != null ? objVar.GetComponentsInChildren<Renderer>() : m.GetComponentsInChildren<Renderer>())
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && (Rider.Instance == null || !r.transform.IsChildOf(Rider.Instance.transform))).ToArray();
            if (objVar != null && idV.StartsWith("frente_"))
                foreach (var r in rs)
                {
                    var c = lp.InverseTransformPoint(r.bounds.center) * 1000f;
                    rel.AppendLine($"   {idV}: {r.name} [{string.Join(",", r.sharedMaterials.Select(x => x != null ? x.name : "-"))}] centro {c:F0} tam {r.bounds.size * 1000f:F0}");
                }
            foreach (var s in Lista)
            {
                if (s.moto != alvo || s.layout == "H4" && slotV == null || s.nome.StartsWith("setam") && idV != "frente_bolinha") continue;
                if (soProjetadas && s.quad == null) continue;
                int partes = 0;
                if (s.quad != null)
                {
                    if (slotV == null) rel.AppendLine($"{alvo} {s.nome} (projetada): {(Projetar(lp, rs, s) ? "ok" : "FALHOU")}");
                    continue;
                }
                foreach (var r in rs)
                {
                    if (s.peca != null && !r.name.ToLowerInvariant().Contains(s.peca)) continue;
                    if (AssarPeca(m, mont, lp, r, s, slotV, idV, partes)) partes++;
                }
                if (slotV == null || partes > 0) rel.AppendLine($"{alvo} {s.nome} [{idV}]: {partes} parte(s)");
            }
        }

        /// <summary>Lente nova sobre a carcaça do modelo: raios de frente acham a superfície, um polinômio a alisa e a lente fica
        /// 0,4 mm para fora do ponto mais saliente, no contorno pedido.</summary>
        static bool Projetar(Transform lp, Renderer[] rs, Spec s)
        {
            const int NX = 18, NY = 8;
            Vector2 Canto(int i) { var c = s.quad[i]; return s.lado > 0 ? c : new Vector2(-c.x - s.deslocE, c.y); }
            float sz = s.sentido; var meio = s.contorno != null ? s.centro : (Canto(0) + Canto(1) + Canto(2) + Canto(3)) / 4f;
            Renderer alvo = null; Vector3[] v = null; int[] t = null; float zAlvo = -1e9f;
            foreach (var r in rs)
            {
                if (!(r is MeshRenderer) || !MotoOficinaPerfil.Caminho(r.transform, lp).ToLowerInvariant().Contains(s.peca)) continue;
                var me = r.GetComponent<MeshFilter>()?.sharedMesh; if (me == null) continue;
                var M0 = lp.worldToLocalMatrix * r.transform.localToWorldMatrix; var vv = me.vertices.Select(q => M0.MultiplyPoint3x4(q) * 1000f).ToArray(); var tt = me.triangles;
                foreach (int q in Enumerable.Range(0, vv.Length)) vv[q].z *= sz;   // atrás, "para fora" é -z
                float z = Frente(vv, tt, meio); if (z > zAlvo) { zAlvo = z; alvo = r; v = vv; t = tt; }
            }
            if (alvo == null || zAlvo < -1e8f) return false;
            var pts = new List<Vector3>(); bool falhou = false; const int NB = 60, NR = 12;
            void Ponto(Vector2 p) { float z = Frente(v, t, p); if (z < zAlvo - 60f) { falhou = true; z = zAlvo; } pts.Add(new Vector3(p.x, p.y, z)); }
            if (s.contorno != null)
            {
                // anéis do meio até o contorno, com a borda dividida por comprimento
                var b = s.contorno; float total = 0f; for (int i = 0; i < b.Length; i++) total += Vector2.Distance(b[i], b[(i + 1) % b.Length]);
                Vector2 Borda(float d) { for (int i = 0; i < b.Length; i++) { float l = Vector2.Distance(b[i], b[(i + 1) % b.Length]); if (d <= l || i == b.Length - 1) return Vector2.Lerp(b[i], b[(i + 1) % b.Length], d / l); d -= l; } return b[0]; }
                Ponto(meio); for (int j = 1; j <= NR; j++) for (int i = 0; i < NB; i++) Ponto(Vector2.Lerp(meio, Borda(total * i / NB), j / (float)NR));
            }
            else for (int j = 0; j <= NY; j++)
                for (int i = 0; i <= NX; i++)
                {
                    var p = Vector2.Lerp(Vector2.Lerp(Canto(0), Canto(1), i / (float)NX), Vector2.Lerp(Canto(3), Canto(2), i / (float)NX), j / (float)NY);
                    Ponto(p);
                }
            if (falhou) rel.AppendLine("   " + s.nome + ": parte do contorno ficou fora da carcaça");
            // superfície lisa z = a + bx + cy + dx² + exy + fy² acima de todos os pontos
            var c0 = new Vector2(meio.x, meio.y);
            var A = new double[6, 7]; double[] B(Vector3 q) { double x = (q.x - c0.x) / 50, y = (q.y - c0.y) / 50; return new[] { 1, x, y, x * x, x * y, y * y }; }
            foreach (var q in pts) { var f = B(q); for (int a = 0; a < 6; a++) { for (int b = 0; b < 6; b++) A[a, b] += f[a] * f[b]; A[a, 6] += f[a] * q.z; } A[0, 0] += 0; }
            for (int a = 0; a < 6; a++) A[a, a] += 1e-6;
            for (int c = 0; c < 6; c++) { int pv = c; for (int l = c + 1; l < 6; l++) if (Math.Abs(A[l, c]) > Math.Abs(A[pv, c])) pv = l; for (int k = 0; k < 7; k++) (A[c, k], A[pv, k]) = (A[pv, k], A[c, k]); for (int l = 0; l < 6; l++) if (l != c) { double g = A[l, c] / A[c, c]; for (int k = c; k < 7; k++) A[l, k] -= g * A[c, k]; } }
            var co = new double[6]; for (int a = 0; a < 6; a++) co[a] = A[a, 6] / A[a, a];
            float Liso(Vector3 q) { var f = B(q); double z = 0; for (int a = 0; a < 6; a++) z += co[a] * f[a]; return (float)z; }
            float folga = pts.Max(q => q.z - Liso(q)) + .4f; float fundo = pts.Min(q => q.z - Liso(q));
            for (int i = 0; i < pts.Count; i++) pts[i] = new Vector3(pts[i].x, pts[i].y, Liso(pts[i]) + folga);

            // eixo x da lâmpada ao longo da peça, para fora da moto
            for (int i = 0; i < pts.Count; i++) pts[i] = new Vector3(pts[i].x, pts[i].y, pts[i].z * sz);
            var eixo = s.contorno != null ? Vector2.right : ((s.quad[1] + s.quad[2]) - (s.quad[0] + s.quad[3])).normalized; float ang = Mathf.Atan2(eixo.y, eixo.x) * Mathf.Rad2Deg; if (Mathf.Abs(ang) < 4f) ang = 0f;
            var origem = new Vector3(c0.x, c0.y, pts.Max(q => q.z * sz) * sz); var escala = new Vector3(s.lado == 0 ? 1f : s.lado, 1f, sz);
            var G = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -ang)) * Matrix4x4.Scale(escala) * Matrix4x4.Translate(-origem);
            var pai = alvo.transform; var M = G * Matrix4x4.Scale(Vector3.one * 1000f) * lp.worldToLocalMatrix * pai.localToWorldMatrix; var Mi = M.inverse;
            var mm = pts.Select(q => G.MultiplyPoint3x4(q)).ToList(); var idx = new List<int>();
            if (s.contorno != null) { for (int i = 0; i < NB; i++) { int b = 1 + (i + 1) % NB; idx.AddRange(new[] { 0, 1 + i, b }); for (int j = 1; j < NR; j++) { int k = 1 + (j - 1) * NB; idx.AddRange(new[] { k + i, k + NB + i, k + (i + 1) % NB, k + (i + 1) % NB, k + NB + i, k + NB + (i + 1) % NB }); } } }
            else for (int j = 0; j < NY; j++) for (int i = 0; i < NX; i++) { int a = j * (NX + 1) + i, b = a + 1, c = a + NX + 1, d = c + 1; idx.AddRange(new[] { a, c, b, b, c, d }); }
            // grade construída olhando de frente; confere a mão no espaço do pai pela normal
            var vs = mm.Select(q => Mi.MultiplyPoint3x4(q)).ToArray();
            var malha = new Mesh { name = $"lamp{s.moto:00}_{s.nome}" }; malha.SetVertices(vs);
            var n0 = Vector3.Cross(vs[idx[1]] - vs[idx[0]], vs[idx[2]] - vs[idx[0]]) * 1e6f;
            if (Vector3.Dot(lp.InverseTransformDirection(pai.TransformDirection(n0.normalized)), Vector3.forward * sz) < 0f) for (int k = 0; k < idx.Count; k += 3) (idx[k + 1], idx[k + 2]) = (idx[k + 2], idx[k + 1]);
            malha.SetUVs(0, mm); malha.SetTriangles(idx, 0); malha.RecalculateNormals(); malha.RecalculateBounds();
            string arq = $"{Pasta}/{malha.name}.asset"; string nomeMalha = malha.name; var existente = AssetDatabase.LoadAssetAtPath<Mesh>(arq);
            if (existente != null) { EditorUtility.CopySerialized(malha, existente); EditorUtility.SetDirty(existente); } else AssetDatabase.CreateAsset(malha, arq);
            var (l0, l1, erro) = Ajustar(mm, idx, s.lado == 0); int sub = 0; var mesh = alvo.GetComponent<MeshFilter>().sharedMesh;
            var tam = new Vector3(mm.Max(q => q.x) - mm.Min(q => q.x), mm.Max(q => q.y) - mm.Min(q => q.y), mm.Max(q => q.z) - mm.Min(q => q.z));
            if (s.layout == "SETA_FITA") tam.y = Vector2.Distance((s.quad[0] + s.quad[1]) / 2f, (s.quad[2] + s.quad[3]) / 2f);
            fichas.Add(new KxIluminacaoMoto.Lampada
            {
                moto = s.moto, nome = s.nome, layout = s.layout, slot = s.slot, variante = s.variante, sentido = s.sentido, lado = s.lado, parte = 0,
                pai = MotoOficinaPerfil.Caminho(pai, lp), fonte = MotoOficinaPerfil.Caminho(pai, lp), malha = nomeMalha, sub = sub, tris = (int)mesh.GetIndexCount(sub) / 3,
                m0 = M.GetRow(0), m1 = M.GetRow(1), m2 = M.GetRow(2), l0 = l0, l1 = l1, centro = origem / 1000f, tamanho = tam,
            });
            rel.AppendLine($"  {nomeMalha}: sobre {alvo.name}, centro {origem:F0}, {tam:F1} mm, giro {ang:0.0}°, relevo coberto {folga - fundo:0.0} mm, erro {erro:0.0} mm");
            return !falhou;
        }
        // z mais à frente da malha no ponto (x, y), em mm
        static float Frente(Vector3[] v, int[] t, Vector2 p)
        {
            float melhor = -1e9f;
            for (int k = 0; k < t.Length; k += 3)
            {
                Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-7f) continue;
                float u = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d, w = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d, q = 1f - u - w;
                if (u < -1e-4f || w < -1e-4f || q < -1e-4f) continue;
                melhor = Mathf.Max(melhor, u * a.z + w * b.z + q * c.z);
            }
            return melhor;
        }

        static bool AssarPeca(MotoController m, MotoMontagem mont, Transform lp, Renderer r, Spec s, MotoSlot? slotV, string idV, int parte)
        {
            Mesh mesh; Matrix4x4 mundo; Transform pai = r.transform;
            if (r is MeshRenderer) { mesh = r.GetComponent<MeshFilter>()?.sharedMesh; mundo = r.transform.localToWorldMatrix; }
            else if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null) { mesh = new Mesh(); sk.BakeMesh(mesh, true); mundo = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale); }
            else return false;
            if (mesh == null) return false;
            var mats = r.sharedMaterials;
            if (!mats.Any(x => x != null && s.mats.Any(k => x.name.ToLowerInvariant().Contains(k)))) return false;
            var v = mesh.vertices; var n = mesh.normals;
            if (n.Length != v.Length) { mesh = UnityEngine.Object.Instantiate(mesh); mesh.RecalculateNormals(); n = mesh.normals; }
            // espelhada (escala negativa): a ordem dos triângulos inverte
            bool espelho = mundo.determinant < 0f;
            var pl = new Vector3[v.Length]; var nl = new Vector3[v.Length];
            var nm = mundo.inverse.transpose;
            for (int i = 0; i < v.Length; i++)
            {
                pl[i] = lp.InverseTransformPoint(mundo.MultiplyPoint3x4(v[i])) * 1000f;
                nl[i] = lp.InverseTransformDirection(nm.MultiplyVector(n[i]).normalized).normalized;
            }
            var usados = new List<int>(); int subLente = -1;
            for (int sm = 0; sm < mesh.subMeshCount && sm < mats.Length; sm++)
            {
                if (mats[sm] == null || !s.mats.Any(k => mats[sm].name.ToLowerInvariant().Contains(k))) continue;
                var t = mesh.GetTriangles(sm);
                for (int j = 0; j < t.Length; j += 3)
                {
                    Vector3 A = pl[t[j]], B = pl[t[j + 1]], C = pl[t[j + 2]], c = (A + B + C) / 3f;
                    if (idV == "frente_bolinha" && s.layout == "H4" && Mathf.Abs(c.x) > 90f) continue;
                    if (c.x < s.a.x || c.y < s.a.y || c.z < s.a.z || c.x > s.b.x || c.y > s.b.y || c.z > s.b.z) continue;
                    var nt = Vector3.Cross(B - A, C - A).normalized * (espelho ? -1f : 1f);
                    if (nt.z * s.sentido < s.nMin) continue;
                    if (subLente < 0) subLente = sm;
                    if (espelho) { usados.Add(t[j]); usados.Add(t[j + 2]); usados.Add(t[j + 1]); } else { usados.Add(t[j]); usados.Add(t[j + 1]); usados.Add(t[j + 2]); }
                }
            }
            if (usados.Count < 6) return false;

            // peça com ossos: a lente anda com o osso que mais pesa nela
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh.boneWeights.Length == v.Length && smr.bones.Length > 0)
            {
                var bw = smr.sharedMesh.boneWeights; var soma = new Dictionary<int, float>();
                foreach (int i in usados) { soma.TryGetValue(bw[i].boneIndex0, out float w); soma[bw[i].boneIndex0] = w + bw[i].weight0; }
                int osso = soma.OrderByDescending(k => k.Value).First().Key;
                if (osso < smr.bones.Length && smr.bones[osso] != null) pai = smr.bones[osso];
            }

            var mapa = new Dictionary<int, int>(); var idx = new List<int>(); var ps = new List<Vector3>(); var ns = new List<Vector3>();
            var bd = new Bounds(pl[usados[0]], Vector3.zero);
            foreach (int i in usados)
            {
                if (!mapa.TryGetValue(i, out int k)) { k = ps.Count; mapa[i] = k; ps.Add(pl[i]); ns.Add(nl[i]); bd.Encapsulate(pl[i]); }
                idx.Add(k);
            }
            int lado = s.lado == 0 ? 1 : s.lado;
            // origem no centro da caixa da peça; na simétrica, o meio da moto
            var origem = new Vector3(s.lado == 0 ? (Mathf.Abs(bd.center.x) < 9f ? bd.center.x : 0f) : bd.center.x, bd.center.y, s.sentido > 0 ? bd.max.z : bd.min.z);
            if (s.nome == "lanterna" && s.moto == 0) origem.x = 6f;   // o modelo da XJ6 é 6 mm deslocado
            var escala = new Vector3(lado, 1f, s.sentido);

            // objeto(pai) → lâmpada (mm)
            var M = Matrix4x4.Scale(escala) * Matrix4x4.Translate(-origem) * Matrix4x4.Scale(Vector3.one * 1000f) * lp.worldToLocalMatrix * pai.localToWorldMatrix;
            var Mi = M.inverse;
            var vs = new Vector3[ps.Count]; var nsO = new Vector3[ps.Count]; var mm = new List<Vector3>(ps.Count);
            for (int i = 0; i < ps.Count; i++)
            {
                var q = Vector3.Scale(ps[i] + ns[i] * .3f - origem, escala); mm.Add(q);
                vs[i] = Mi.MultiplyPoint3x4(q);
                nsO[i] = (Mi.MultiplyVector(Vector3.Scale(ns[i], escala)) * 1e5f).normalized;   // peça em cm: sem isso o vetor some no arredondamento
            }
            // a ordem dos triângulos no espaço do pai: mesma mão do LeanPivot, salvo pai espelhado
            if ((lp.worldToLocalMatrix * pai.localToWorldMatrix).determinant < 0f) for (int j = 0; j < idx.Count; j += 3) { int x = idx[j + 1]; idx[j + 1] = idx[j + 2]; idx[j + 2] = x; }

            string nomeMalha = $"lamp{s.moto:00}_{s.nome}" + (slotV != null ? "_" + idV : "") + (parte > 0 ? "_" + parte : "");
            var saida = new Mesh { name = nomeMalha };
            saida.SetVertices(vs); saida.SetNormals(nsO); saida.SetUVs(0, mm); saida.SetTriangles(idx, 0); saida.RecalculateBounds();
            string arq = $"{Pasta}/{nomeMalha}.asset";
            var existente = AssetDatabase.LoadAssetAtPath<Mesh>(arq);
            if (existente != null) { EditorUtility.CopySerialized(saida, existente); EditorUtility.SetDirty(existente); }
            else AssetDatabase.CreateAsset(saida, arq);

            var (l0, l1, erro) = Ajustar(mm, idx, s.lado == 0);
            string slot = "";
            foreach (var t in new[] { MotoSlot.Frente, MotoSlot.Rabeta, MotoSlot.Retrovisores, MotoSlot.Placa }) if (mont != null && mont.Pertence(r, t)) slot = t.ToString();
            if (slotV != null) slot = slotV.ToString();
            // o vidro do farol da Twister não faz parte do encaixe "Frente" do modelo, mas sai junto com a máscara original
            if (s.moto == 4 && s.nome == "farol") slot = "Frente";
            fichas.Add(new KxIluminacaoMoto.Lampada
            {
                moto = s.moto, nome = s.nome, layout = s.layout, slot = slot, variante = slot == "" ? "" : idV, sentido = s.sentido, lado = s.lado, parte = parte,
                pai = MotoOficinaPerfil.Caminho(pai, lp), fonte = MotoOficinaPerfil.Caminho(r.transform, lp), malha = nomeMalha, sub = subLente, tris = (int)mesh.GetIndexCount(subLente) / 3,
                m0 = M.GetRow(0), m1 = M.GetRow(1), m2 = M.GetRow(2), l0 = l0, l1 = l1, centro = origem / 1000f, tamanho = bd.size,
            });
            rel.AppendLine($"  {nomeMalha}: {r.name} pai={pai.name} slot={slot} {idx.Count / 3} tri, centro {bd.center:F0}, tam {bd.size:F0}, erro da superfície {erro:0.0} mm");
            return true;
        }

        // z(x,y) da lente por mínimos quadrados: 1, x, y, x², xy, y², x³ (x em módulo nas simétricas)
        static (Vector4, Vector4, float) Ajustar(List<Vector3> p, List<int> idx, bool simetrica)
        {
            const int N = 7; const double E = 100.0;
            var A = new double[N, N + 1];
            double[] Base(double x, double y) { x = (simetrica ? Math.Abs(x) : x) / E; y /= E; return new[] { 1, x, y, x * x, x * y, y * y, x * x * x }; }
            void Soma(Vector3 q, double w) { var f = Base(q.x, q.y); for (int i = 0; i < N; i++) { for (int j = 0; j < N; j++) A[i, j] += w * f[i] * f[j]; A[i, N] += w * f[i] * q.z; } }
            // só a casca de fora conta: a lente tem face interna e abas laterais que não são a superfície vista de frente
            var fora = new Dictionary<Vector2Int, float>();
            var am = new List<(Vector3 q, double w)>();
            for (int j = 0; j < idx.Count; j += 3)
            {
                Vector3 a = p[idx[j]], b = p[idx[j + 1]], c = p[idx[j + 2]];
                double w = Math.Abs(Vector3.Cross(b - a, c - a).z) / 2.0;
                int div = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / 4f), 1, 30);
                for (int u = 0; u < div; u++) for (int v = 0; v < div - u; v++)
                {
                    var q = a + (b - a) * ((u + .33f) / div) + (c - a) * ((v + .33f) / div);
                    am.Add((q, w / (div * div)));
                    var ce = new Vector2Int(Mathf.FloorToInt(q.x / 4f), Mathf.FloorToInt(q.y / 4f));
                    if (!fora.TryGetValue(ce, out float z) || q.z > z) fora[ce] = q.z;
                }
            }
            am.RemoveAll(q => q.q.z < fora[new Vector2Int(Mathf.FloorToInt(q.q.x / 4f), Mathf.FloorToInt(q.q.y / 4f))] - 8f);
            foreach (var (q, w) in am) Soma(q, w);
            double traco = 0; for (int i = 0; i < N; i++) traco += A[i, i];
            for (int i = 1; i < N; i++) A[i, i] += traco * 1e-7;
            for (int i = 0; i < N; i++)
            {
                int piv = i; for (int k = i + 1; k < N; k++) if (Math.Abs(A[k, i]) > Math.Abs(A[piv, i])) piv = k;
                for (int j = 0; j <= N; j++) { double t = A[i, j]; A[i, j] = A[piv, j]; A[piv, j] = t; }
                for (int k = 0; k < N; k++) { if (k == i) continue; double f = A[k, i] / A[i, i]; for (int j = i; j <= N; j++) A[k, j] -= f * A[i, j]; }
            }
            var s = new double[N]; for (int i = 0; i < N; i++) s[i] = A[i, N] / A[i, i];
            float erro = 0f; foreach (var (q, _) in am) { var f = Base(q.x, q.y); double z = 0; for (int i = 0; i < N; i++) z += s[i] * f[i]; erro = Mathf.Max(erro, Mathf.Abs((float)z - q.z)); }
            return (new Vector4((float)s[0], (float)(s[1] / E), (float)(s[2] / E), (float)(s[3] / E / E)),
                    new Vector4((float)(s[4] / E / E), (float)(s[5] / E / E), (float)(s[6] / E / E / E), simetrica ? 1f : 0f), erro);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            if (codigo == 0)
            {
                File.WriteAllText(Pasta + "/lampadas.json", JsonUtility.ToJson(new KxIluminacaoMoto.ListaLampadas { lampadas = fichas.OrderBy(f => f.moto).ToArray() }, true));
                GarantirMaterial();
                AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            }
            File.WriteAllText("Logs/Visual/optica_medir.txt", rel.ToString());
            SessionState.SetInt(ChaveFim, codigo);
            EditorApplication.playModeStateChanged += AoMudarPlay;
            EditorApplication.ExitPlaymode();
        }

        static void GarantirMaterial()
        {
            string arq = Pasta + "/kx_optica.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(arq) != null) return;
            var sh = Shader.Find("KxMotos/Optica");
            if (sh == null) throw new Exception("shader KxMotos/Optica não encontrado");
            AssetDatabase.CreateAsset(new Material(sh) { name = "kx_optica" }, arq);
        }

        static void AoMudarPlay(PlayModeStateChange e) { if (e == PlayModeStateChange.EnteredEditMode) Encerrar(); }
        static void Encerrar()
        {
            int codigo = SessionState.GetInt(ChaveFim, -1);
            if (codigo < 0) return;
            SessionState.EraseInt(ChaveFim);
            EditorApplication.playModeStateChanged -= AoMudarPlay;
            KxFotoPrimeiraPessoa.DevolverPrefs(ArquivoPrefs());
            EditorApplication.Exit(codigo);
        }
    }
}
