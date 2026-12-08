using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Corrige a proporção do piloto MotocaLoko (rig CC_Base_*): alonga braço, antebraço, coxa e canela só no eixo
    /// do comprimento de cada osso e encurta por igual a coluna (cintura/Spine01/Spine02) e um pouco o pescoço para
    /// manter a estatura. Cabeça, mãos, dedos, pés, larguras e espessuras ficam iguais.
    ///
    /// Equivale no Blender a "escala Y do osso com filhos sem herdar escala" + "Apply Pose as Rest Pose" + aplicar o
    /// modificador: cada vértice recebe a mistura (pelos pesos de pele) da deformação de cada osso, e a malha é
    /// religada na nova pose de descanso (bindposes novos). Grava no MESMO Mesh .asset (mesmo GUID, mesma quantidade e
    /// ordem de vértices, ossos, submeshes, UVs e blendshapes) e atualiza as posições de descanso dos ossos no prefab.
    ///
    /// Sempre parte do backup em ArtSources/MotocaLoko_original (reprodutível; "Restaurar original" desfaz).
    ///
    /// Uso (cópia de QA, com placa de vídeo para as fotos):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxProporcaoMotocaLoko.Batch
    ///             -kxSaida &lt;pasta das imagens e relatório&gt; [-kxSoMedir] [-kxRestaurar] -logFile &lt;log&gt;
    /// </summary>
    public static class KxProporcaoMotocaLoko
    {
        const string CaminhoMalha = "Assets/KxMotos/PG2Veiculos/Arte/Mesh/model_2.asset";
        const string CaminhoPrefab = "Assets/KxMotos/Resources/PG2Veiculos/MotocaLoko.prefab";
        const string PastaBackup = "ArtSources/MotocaLoko_original";
        // constante de Rider.cs (base da cabeça até a bola do pé em metros de jogo); só lida aqui, nunca editada
        const float HeadToBallAtual = 1.57f;

        // ------------------------------------------------------------------ alvos (metros de jogo, pessoa de ~1,75 m)
        // braço 0,30–0,32; antebraço 0,24–0,26; coxa 0,41–0,43; canela 0,40–0,42
        const float AlvoBraco = .310f, AlvoAntebraco = .250f, AlvoCoxa = .420f, AlvoCanela = .405f;
        // altura do ombro 1,42–1,45 (encurtando a coluna); estatura 1,75–1,78 (encurtando um pouco o pescoço)
        const float AlvoOmbro = 1.435f, AlvoEstatura = 1.772f;
        // o pescoço não encolhe mais que isto (o resto da estatura fica para a coluna)
        const float FatorMinimoPescoco = .80f;

        const string P = "CC_Base_";

        // ------------------------------------------------------------------ menus
        [MenuItem("KxMotos/Piloto/Proporção MotocaLoko/Medir")]
        static void MenuMedir() => Debug.Log(Relatorio("atual", Medir(out _)));

        [MenuItem("KxMotos/Piloto/Proporção MotocaLoko/Aplicar (parte do backup)")]
        static void MenuAplicar()
        {
            if (!EditorUtility.DisplayDialog("Proporção MotocaLoko",
                    "Restaura model_2.asset e o prefab a partir de " + PastaBackup + " e aplica a nova proporção. Continuar?",
                    "Aplicar", "Cancelar")) return;
            Executar(Path.GetFullPath("Logs/Proporcao"), fotografar: false);
        }

        [MenuItem("KxMotos/Piloto/Proporção MotocaLoko/Restaurar original")]
        static void MenuRestaurar() => Restaurar();

        // ------------------------------------------------------------------ batch
        public static void Batch()
        {
            int codigo = 0;
            try
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-kxSaida");
                string saida = Path.GetFullPath(i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/Proporcao");
                Directory.CreateDirectory(saida);
                if (Array.IndexOf(args, "-kxRestaurar") >= 0) Restaurar();
                else if (Array.IndexOf(args, "-kxSoMedir") >= 0)
                {
                    var m = Medir(out var hierarquia);
                    File.WriteAllText(Path.Combine(saida, "medidas_atual.txt"), Relatorio("atual", m) + "\n" + hierarquia);
                    Debug.Log(Relatorio("atual", m));
                }
                else Executar(saida, SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                codigo = 1;
            }
            EditorApplication.Exit(codigo);
        }

        // ------------------------------------------------------------------ fluxo completo
        static void Executar(string saida, bool fotografar)
        {
            Directory.CreateDirectory(saida);
            var inv = CultureInfo.InvariantCulture;
            Restaurar();
            var antes = Medir(out string hierarquia);
            File.WriteAllText(Path.Combine(saida, "hierarquia.txt"), hierarquia);
            if (fotografar) Fotografar(saida, "antes", antes.k);
            var assinaturaAntes = Assinatura(antes.k);

            var log = new StringBuilder();
            var fatores = Aplicar(antes, log);
            AdicionarFormaSentado(antes.k, log);

            // depois: com a MESMA escala de jogo de antes (HeadToBall novo), para cabeça e mãos ficarem do mesmo tamanho
            var depois = Medir(out _, antes.k);
            var depoisSemAjuste = Medir(out _);   // se HeadToBall continuar 1,57
            float headToBallNovo = depois.cabecaBolaBruta * antes.k;
            if (fotografar)
            {
                Fotografar(saida, "depois", antes.k);
                Comparar(saida);
            }
            var assinaturaDepois = Assinatura(antes.k);

            var rel = new StringBuilder();
            rel.AppendLine(Relatorio("antes", antes));
            rel.AppendLine(Relatorio("depois (HeadToBall " + headToBallNovo.ToString("F3", inv) + ")", depois));
            rel.AppendLine(Relatorio("depois se HeadToBall ficar 1,57", depoisSemAjuste));
            rel.AppendLine("Fatores aplicados (comprimento novo / antigo):");
            foreach (var kv in fatores) rel.AppendLine(string.Format(inv, "  {0,-10} {1:F4}", kv.Key, kv.Value));
            rel.AppendLine(string.Format(inv, "HeadToBall novo (mantém a escala do jogo e a cabeça/mãos do mesmo tamanho): {0:F4}", headToBallNovo));
            rel.AppendLine(Conferencias(antes, depois, assinaturaAntes, assinaturaDepois));
            rel.Append(log);
            File.WriteAllText(Path.Combine(saida, "relatorio.txt"), rel.ToString());
            Debug.Log(rel.ToString());
        }

        // ------------------------------------------------------------------ restaurar o original
        static void Restaurar()
        {
            string raiz = Path.GetDirectoryName(Application.dataPath);
            foreach (var (origem, destino) in new[] { ("model_2.asset", CaminhoMalha), ("MotocaLoko.prefab", CaminhoPrefab) })
            {
                string b = Path.Combine(raiz, PastaBackup, origem);
                if (!File.Exists(b)) throw new FileNotFoundException("Backup ausente: " + b);
                // só o arquivo de dados; o .meta (e o GUID) continua o do projeto
                File.Copy(b, Path.Combine(raiz, destino), true);
                AssetDatabase.ImportAsset(destino, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
            Resources.UnloadUnusedAssets();
        }

        // ------------------------------------------------------------------ medidas
        internal struct Medidas
        {
            public float k;                 // metros de jogo por unidade do prefab (HeadToBall / cabeça→bola)
            public float cabecaBolaBruta;   // mesma conta do Rider.cs, em unidades do prefab
            public float estatura, braco, antebraco, ombroPulso, coxa, canela, quadril, quadrilHip, ombro;
            public float larguraOmbros, larguraQuadril, cabecaAltura, pescoco, coluna;
        }

        sealed class Instancia : IDisposable
        {
            public GameObject raiz;
            public SkinnedMeshRenderer pele;
            public Mesh malha;
            public Dictionary<string, Transform> ossos;
            Vector3 pos0; Quaternion rot0;
            readonly bool doPrefab;

            public Instancia(bool editarPrefab)
            {
                doPrefab = editarPrefab;
                raiz = editarPrefab ? PrefabUtility.LoadPrefabContents(CaminhoPrefab)
                                    : Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefab));
                pos0 = raiz.transform.localPosition; rot0 = raiz.transform.localRotation;
                // como o Rider: o modelo entra sem rotação, na origem
                raiz.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                pele = raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.sharedMesh != null);
                malha = pele.sharedMesh;
                ossos = new Dictionary<string, Transform>();
                foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
                    if (!ossos.ContainsKey(t.name)) ossos[t.name] = t;
            }

            public Transform B(string n) => ossos.TryGetValue(P + n, out var t) ? t : throw new KeyNotFoundException(P + n);

            public void Salvar()
            {
                raiz.transform.localPosition = pos0; raiz.transform.localRotation = rot0;
                PrefabUtility.SaveAsPrefabAsset(raiz, CaminhoPrefab);
            }

            public void Dispose()
            {
                if (raiz == null) return;
                if (doPrefab) PrefabUtility.UnloadPrefabContents(raiz); else Object.DestroyImmediate(raiz);
                raiz = null;
            }
        }

        /// <summary>Vértices da pele no mundo, com o skinning linear real (todos os pesos por vértice).</summary>
        static Vector3[] PeleNoMundo(SkinnedMeshRenderer pele, Mesh m)
        {
            var v = m.vertices;
            var bp = m.bindposes;
            var bs = pele.bones;
            var mat = new Matrix4x4[bs.Length];
            for (int i = 0; i < bs.Length; i++) mat[i] = bs[i] != null ? bs[i].localToWorldMatrix * bp[i] : Matrix4x4.zero;
            var porVertice = m.GetBonesPerVertex();
            var pesos = m.GetAllBoneWeights();
            var r = new Vector3[v.Length];
            int k = 0;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 s = Vector3.zero;
                for (int j = 0; j < porVertice[i]; j++, k++)
                    s += pesos[k].weight * mat[pesos[k].boneIndex].MultiplyPoint3x4(v[i]);
                r[i] = s;
            }
            return r;
        }

        /// <param name="kFixo">escala de jogo a usar; 0 = a que o Rider calcularia com HeadToBall 1,57</param>
        static Medidas Medir(out string hierarquia, float kFixo = 0f)
        {
            using var inst = new Instancia(false);
            var mundo = PeleNoMundo(inst.pele, inst.malha);
            hierarquia = Hierarquia(inst);
            return MedirInstancia(inst, mundo, kFixo);
        }

        static Medidas MedirInstancia(Instancia inst, Vector3[] mundo, float kFixo = 0f)
        {
            Vector3 Pos(string n) => inst.B(n).position;
            float sola = mundo.Min(p => p.y), topo = mundo.Max(p => p.y);
            float bola = (Pos("L_ToeBase").y + Pos("R_ToeBase").y) * .5f;
            float h = Pos("Head").y - bola;   // a mesma conta do Rider.Setup
            float k = kFixo > 0f ? kFixo : HeadToBallAtual / h;
            float Media(string a, string b, Func<string, float> f) => (f("L_" + a) + f("R_" + a)) * .5f;
            float Seg(string a, string b) => ((Pos("L_" + a) - Pos("L_" + b)).magnitude + (Pos("R_" + a) - Pos("R_" + b)).magnitude) * .5f * k;
            return new Medidas
            {
                k = k,
                cabecaBolaBruta = h,
                estatura = (topo - sola) * k,
                braco = Seg("Upperarm", "Forearm"),
                antebraco = Seg("Forearm", "Hand"),
                ombroPulso = Seg("Upperarm", "Hand"),
                coxa = Seg("Thigh", "Calf"),
                canela = Seg("Calf", "Foot"),
                quadril = Media("Thigh", null, n => Pos(n).y - sola) * k,
                quadrilHip = (Pos("Hip").y - sola) * k,
                ombro = Media("Upperarm", null, n => Pos(n).y - sola) * k,
                larguraOmbros = (Pos("L_Upperarm") - Pos("R_Upperarm")).magnitude * k,
                larguraQuadril = (Pos("L_Thigh") - Pos("R_Thigh")).magnitude * k,
                cabecaAltura = (topo - Pos("Head").y) * k,
                pescoco = (Pos("Head") - Pos("NeckTwist01")).magnitude * k,
                coluna = (Pos("NeckTwist01") - Pos("Waist")).magnitude * k,
            };
        }

        static string Relatorio(string nome, Medidas m) => string.Format(CultureInfo.InvariantCulture,
            "[{0}] estatura {1:F3} | braço {2:F3} | antebraço {3:F3} | ombro→pulso {4:F3} | coxa {5:F3} | canela {6:F3} | " +
            "quadril (articulação) {7:F3} | quadril (CC_Base_Hip) {8:F3} | ombro {9:F3} | larg. ombros {10:F3} | larg. quadril {11:F3} | " +
            "cabeça (base→topo) {12:F3} | pescoço {13:F3} | coluna {14:F3} | cabeça→bola {15:F4} un × k {16:F4}",
            nome, m.estatura, m.braco, m.antebraco, m.ombroPulso, m.coxa, m.canela, m.quadril, m.quadrilHip, m.ombro,
            m.larguraOmbros, m.larguraQuadril, m.cabecaAltura, m.pescoco, m.coluna, m.cabecaBolaBruta, m.k);

        static string Hierarquia(Instancia inst)
        {
            var sb = new StringBuilder("Hierarquia (posição no mundo, unidades do prefab):\n");
            void Rec(Transform t, int d)
            {
                sb.Append(' ', d * 2).Append(t.name).Append(string.Format(CultureInfo.InvariantCulture,
                    "  ({0:F4}, {1:F4}, {2:F4}) escala {3}\n", t.position.x, t.position.y, t.position.z, t.lossyScale));
                foreach (Transform c in t) Rec(c, d + 1);
            }
            Rec(inst.raiz.transform, 0);
            // a pose do prefab é a mesma do bind? (se não for, a malha é religada na pose do prefab)
            var mundo = PeleNoMundo(inst.pele, inst.malha);
            var v = inst.malha.vertices;
            float erro = 0f;
            var l2w = inst.pele.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++) erro = Mathf.Max(erro, (l2w.MultiplyPoint3x4(v[i]) - mundo[i]).magnitude);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Diferença máxima pose do prefab × bind: {0:F6} un", erro));
            sb.AppendLine("Ossos da pele: " + string.Join(", ", inst.pele.bones.Select(b => b != null ? b.name : "null")));
            sb.AppendLine("Blendshapes: " + string.Join(", ", Enumerable.Range(0, inst.malha.blendShapeCount).Select(inst.malha.GetBlendShapeName)));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ deformação
        /// <summary>
        /// Deformação de um osso no mundo: translação herdada do pai + escala só ao longo do eixo do segmento, presa
        /// entre a cabeça (0) e o fim (L) do segmento. Fora do intervalo o ponto só acompanha (sem afinar nem esticar).
        /// </summary>
        sealed class Deformacao
        {
            public Vector3 delta;           // deslocamento da cabeça do segmento
            public bool estica;
            public Vector3 cabeca, eixo;    // cabeça e direção do segmento na pose original
            public float L, s;

            public Vector3 Aplicar(Vector3 p)
            {
                if (!estica) return p + delta;
                float proj = Mathf.Clamp(Vector3.Dot(p - cabeca, eixo), 0f, L);
                return p + delta + (s - 1f) * proj * eixo;
            }

            /// <summary>Parte linear (jacobiano) no ponto.</summary>
            public Matrix4x4 Jacobiano(Vector3 p)
            {
                var j = Matrix4x4.identity;
                if (!estica) return j;
                float proj = Vector3.Dot(p - cabeca, eixo);
                if (proj <= 0f || proj >= L) return j;
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        j[r, c] += (s - 1f) * eixo[r] * eixo[c];
                return j;
            }
        }

        sealed class Segmento
        {
            public string nome, osso, fim; public string[] extras;
            public Segmento(string nome, string osso, string fim, params string[] extras) { this.nome = nome; this.osso = osso; this.fim = fim; this.extras = extras; }
        }

        static readonly Segmento[] Segmentos =
        {
            new Segmento("braco", "Upperarm", "Forearm", "UpperarmTwist01", "UpperarmTwist02"),
            new Segmento("antebraco", "Forearm", "Hand", "ForearmTwist01", "ForearmTwist02"),
            new Segmento("coxa", "Thigh", "Calf", "ThighTwist01", "ThighTwist02"),
            new Segmento("canela", "Calf", "Foot", "CalfTwist01", "CalfTwist02"),
        };
        static readonly (string osso, string fim)[] Coluna = { ("Waist", "Spine01"), ("Spine01", "Spine02"), ("Spine02", "NeckTwist01") };
        static readonly (string osso, string fim)[] Pescoco = { ("NeckTwist01", "NeckTwist02"), ("NeckTwist02", "Head") };

        /// <summary>Calcula a deformação de cada transform (de cima para baixo), sem mexer em nada.</summary>
        static Dictionary<Transform, Deformacao> Planejar(Instancia inst, IDictionary<string, float> fatores, Vector3 global)
        {
            var defs = new Dictionary<Transform, Deformacao>();
            var esticados = new Dictionary<Transform, (Transform cabeca, Transform fim, float s)>();
            void Marcar(Transform osso, Transform fim, float s, IEnumerable<Transform> extras)
            {
                esticados[osso] = (osso, fim, s);
                foreach (var e in extras) esticados[e] = (osso, fim, s);
            }
            foreach (var lado in new[] { "L_", "R_" })
                foreach (var seg in Segmentos)
                    Marcar(inst.B(lado + seg.osso), inst.B(lado + seg.fim), fatores[seg.nome],
                        seg.extras.Where(e => inst.ossos.ContainsKey(P + lado + e)).Select(e => inst.B(lado + e)));
            foreach (var (o, f) in Coluna) Marcar(inst.B(o), inst.B(f), fatores["coluna"], Array.Empty<Transform>());
            foreach (var (o, f) in Pescoco) Marcar(inst.B(o), inst.B(f), fatores["pescoco"], Array.Empty<Transform>());

            Transform quadril = inst.B("Hip");
            foreach (var t in quadril.GetComponentsInChildren<Transform>(true))
            {
                Vector3 novo;
                if (t == quadril) novo = t.position + global;
                else novo = defs[t.parent].Aplicar(t.position);
                var d = new Deformacao { delta = novo - t.position };
                if (esticados.TryGetValue(t, out var e))
                {
                    if (e.cabeca != t)
                    {
                        // osso de torção: a mesma deformação do osso principal do segmento
                        defs[t] = defs[e.cabeca];
                        continue;
                    }
                    Vector3 eixo = e.fim.position - t.position;
                    d.estica = true; d.cabeca = t.position; d.L = eixo.magnitude; d.eixo = eixo / d.L; d.s = e.s;
                }
                defs[t] = d;
            }
            // ossos acima do quadril (root etc.) ficam parados; só a translação global
            foreach (var t in inst.raiz.GetComponentsInChildren<Transform>(true))
                if (!defs.ContainsKey(t))
                    defs[t] = new Deformacao();
            return defs;
        }

        /// <summary>Simula só as articulações (rápido) para achar os fatores de coluna e pescoço.</summary>
        static (float ombro, float estatura) Simular(Instancia inst, Medidas m, IDictionary<string, float> f)
        {
            var defs = Planejar(inst, f, Vector3.zero);
            Vector3 Novo(string n) { var t = inst.B(n); return defs[t.parent].Aplicar(t.position); }
            // a sola acompanha os pés; o topo acompanha a cabeça (malhas rígidas)
            float dSola = ((Novo("L_Foot") - inst.B("L_Foot").position).y + (Novo("R_Foot") - inst.B("R_Foot").position).y) * .5f;
            float dTopo = (Novo("Head") - inst.B("Head").position).y;
            float ombro = ((Novo("L_Upperarm").y + Novo("R_Upperarm").y) * .5f - (inst.B("L_Upperarm").position.y + inst.B("R_Upperarm").position.y) * .5f - dSola) * m.k + m.ombro;
            float estatura = m.estatura + (dTopo - dSola) * m.k;
            return (ombro, estatura);
        }

        static float Bissecao(Func<float, float> erro, float a, float b)
        {
            float ea = erro(a);
            for (int i = 0; i < 40; i++)
            {
                float c = (a + b) * .5f, ec = erro(c);
                if (Mathf.Sign(ec) == Mathf.Sign(ea)) { a = c; ea = ec; } else b = c;
            }
            return (a + b) * .5f;
        }

        static Dictionary<string, float> Aplicar(Medidas m, StringBuilder log)
        {
            var inv = CultureInfo.InvariantCulture;
            var f = new Dictionary<string, float>
            {
                ["braco"] = AlvoBraco / m.braco,
                ["antebraco"] = AlvoAntebraco / m.antebraco,
                ["coxa"] = AlvoCoxa / m.coxa,
                ["canela"] = AlvoCanela / m.canela,
                ["coluna"] = 1f,
                ["pescoco"] = 1f,
            };
            using (var inst = new Instancia(false))
            {
                // coluna: leva o ombro ao alvo; pescoço: leva a estatura ao alvo (até o limite); se o pescoço não
                // der conta, a coluna encolhe mais um pouco e o ombro fica mais baixo (registrado no relatório)
                f["coluna"] = Bissecao(s => { f["coluna"] = s; return Simular(inst, m, f).ombro - AlvoOmbro; }, .6f, 1.1f);
                f["pescoco"] = Bissecao(s => { f["pescoco"] = s; return Simular(inst, m, f).estatura - AlvoEstatura; }, .4f, 1.2f);
                if (f["pescoco"] < FatorMinimoPescoco)
                {
                    f["pescoco"] = FatorMinimoPescoco;
                    f["coluna"] = Bissecao(s => { f["coluna"] = s; return Simular(inst, m, f).estatura - AlvoEstatura; }, .6f, 1.1f);
                    log.AppendLine("Aviso: o pescoço chegou ao limite; a coluna encolheu além do alvo do ombro.");
                }
                var sim = Simular(inst, m, f);
                log.AppendLine(string.Format(inv, "Simulação: ombro {0:F3}, estatura {1:F3}", sim.ombro, sim.estatura));
            }

            using (var inst = new Instancia(true))
            {
                // pés no mesmo lugar em relação à origem do prefab: o corpo sobe o que as pernas cresceram
                var semGlobal = Planejar(inst, f, Vector3.zero);
                float dSola = (semGlobal[inst.B("L_Foot")].delta.y + semGlobal[inst.B("R_Foot")].delta.y) * .5f;
                var defs = Planejar(inst, f, new Vector3(0f, -dSola, 0f));
                log.AppendLine(string.Format(inv, "Corpo subiu {0:F4} un para a sola ficar no mesmo lugar.", -dSola));

                var malha = inst.malha;
                var pele = inst.pele;
                var ossos = pele.bones;
                var v = malha.vertices;
                var n = malha.normals;
                var tg = malha.tangents;
                var bp = malha.bindposes;
                // cópias: os NativeArray da malha deixam de valer quando ela é alterada
                var porVertice = malha.GetBonesPerVertex().ToArray();
                var pesos = malha.GetAllBoneWeights().ToArray();
                var paraMundo = new Matrix4x4[ossos.Length];
                for (int i = 0; i < ossos.Length; i++) paraMundo[i] = ossos[i].localToWorldMatrix * bp[i];
                Matrix4x4 w2l = pele.transform.worldToLocalMatrix;
                Matrix4x4 w2lLin = w2l; w2lLin.SetColumn(3, new Vector4(0, 0, 0, 1));

                // 1) vértices, normais, tangentes e a matriz linear de cada vértice (para os blendshapes)
                var nv = new Vector3[v.Length];
                var nn = n.Length == v.Length ? new Vector3[v.Length] : null;
                var nt = tg.Length == v.Length ? new Vector4[v.Length] : null;
                var A = new Matrix4x4[v.Length];
                int k = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 pos = Vector3.zero;
                    var lin = Matrix4x4.zero;
                    for (int j = 0; j < porVertice[i]; j++, k++)
                    {
                        float w = pesos[k].weight;
                        var M = paraMundo[pesos[k].boneIndex];
                        Vector3 p = M.MultiplyPoint3x4(v[i]);
                        var d = defs[ossos[pesos[k].boneIndex]];
                        pos += w * d.Aplicar(p);
                        var Ml = M; Ml.SetColumn(3, new Vector4(0, 0, 0, 1));
                        var J = d.Jacobiano(p) * Ml;
                        for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) lin[r, c] += w * J[r, c];
                    }
                    lin[3, 3] = 1f;
                    var a = w2lLin * lin;
                    A[i] = a;
                    nv[i] = w2l.MultiplyPoint3x4(pos);
                    if (nn != null) nn[i] = a.inverse.transpose.MultiplyVector(n[i]).normalized;
                    if (nt != null)
                    {
                        Vector3 t3 = a.MultiplyVector(tg[i]).normalized;
                        nt[i] = new Vector4(t3.x, t3.y, t3.z, tg[i].w);
                    }
                }

                // 2) blendshapes: deltas pela mesma parte linear (mesma ordem, nomes e pesos)
                var formas = new List<(string nome, List<(float peso, Vector3[] dv, Vector3[] dn, Vector3[] dt)> quadros)>();
                for (int s = 0; s < malha.blendShapeCount; s++)
                {
                    var quadros = new List<(float, Vector3[], Vector3[], Vector3[])>();
                    for (int q = 0; q < malha.GetBlendShapeFrameCount(s); q++)
                    {
                        var dv = new Vector3[v.Length]; var dn = new Vector3[v.Length]; var dt = new Vector3[v.Length];
                        malha.GetBlendShapeFrameVertices(s, q, dv, dn, dt);
                        for (int i = 0; i < v.Length; i++)
                        {
                            var a = A[i]; var it = a.inverse.transpose;
                            dv[i] = a.MultiplyVector(dv[i]);
                            if (nn != null) dn[i] = it.MultiplyVector(dn[i]) / Mathf.Max(1e-6f, it.MultiplyVector(n[i]).magnitude);
                            if (nt != null) dt[i] = a.MultiplyVector(dt[i]) / Mathf.Max(1e-6f, a.MultiplyVector(tg[i]).magnitude);
                        }
                        quadros.Add((malha.GetBlendShapeFrameWeight(s, q), dv, dn, dt));
                    }
                    formas.Add((malha.GetBlendShapeName(s), quadros));
                }

                // 3) ossos na nova pose de descanso (rotações e escalas iguais; só posição)
                Transform quadril = inst.B("Hip");
                var novas = new Dictionary<Transform, Vector3>();
                foreach (var t in quadril.GetComponentsInChildren<Transform>(true))
                    novas[t] = t == quadril ? t.position + defs[t].delta : defs[t.parent].Aplicar(t.position);
                foreach (var t in quadril.GetComponentsInChildren<Transform>(true)) t.position = novas[t];

                // 4) religa a malha na pose nova (como "Apply Pose as Rest Pose")
                var nbp = new Matrix4x4[ossos.Length];
                for (int i = 0; i < ossos.Length; i++) nbp[i] = ossos[i].worldToLocalMatrix * pele.transform.localToWorldMatrix;

                Undo.RegisterCompleteObjectUndo(malha, "Proporção MotocaLoko");
                malha.vertices = nv;
                if (nn != null) malha.normals = nn;
                if (nt != null) malha.tangents = nt;
                malha.bindposes = nbp;
                malha.ClearBlendShapes();
                foreach (var (nome, quadros) in formas)
                    foreach (var (peso, dv, dn, dt) in quadros)
                        malha.AddBlendShapeFrame(nome, peso, dv, nn != null ? dn : null, nt != null ? dt : null);
                malha.RecalculateBounds();
                // reaplica os pesos para o Unity refazer as caixas por osso (m_BonesAABB)
                var porVerticeCopia = new NativeArray<byte>(porVertice, Allocator.Temp);
                var pesosCopia = new NativeArray<BoneWeight1>(pesos, Allocator.Temp);
                malha.SetBoneWeights(porVerticeCopia, pesosCopia);
                porVerticeCopia.Dispose(); pesosCopia.Dispose();
                EditorUtility.SetDirty(malha);

                // 5) caixa da pele no prefab (relativa ao osso raiz)
                var mundoNovo = PeleNoMundo(pele, malha);
                Transform rb = pele.rootBone != null ? pele.rootBone : pele.transform;
                var caixa = new Bounds(rb.InverseTransformPoint(mundoNovo[0]), Vector3.zero);
                foreach (var p in mundoNovo) caixa.Encapsulate(rb.InverseTransformPoint(p));
                pele.localBounds = caixa;

                // conferência: a pele religada bate com a deformação planejada?
                float erro = 0f;
                for (int i = 0; i < nv.Length; i++) erro = Mathf.Max(erro, (pele.transform.localToWorldMatrix.MultiplyPoint3x4(nv[i]) - mundoNovo[i]).magnitude);
                log.AppendLine(string.Format(inv, "Conferência do religamento (pele × deformação): {0:F6} un", erro));

                inst.Salvar();
                AssetDatabase.SaveAssets();
            }
            AssetDatabase.Refresh();
            return f;
        }

        // ------------------------------------------------------------------ forma "sentado" das nádegas
        /// <summary>
        /// Blendshape corretivo KxSentado: na pose sentada de referência (pelve 12° para trás, coxas 32° abaixo da
        /// horizontal) o fundo das nádegas da malha (forma de pé, preso à pelve) fica 7–10 cm acima da dobra glútea,
        /// que é o ponto que toca o banco. O corretivo desce o fundo de cada coluna (grade de 1,5 cm em x/z, atrás das
        /// articulações do quadril) até o plano da dobra, com queda suave para cima, e converte o deslocamento desejado
        /// em delta de bind pela parte linear do skinning (δ = (Σ w·L)⁻¹·d). O Rider aplica 100 montado e 0 a pé.
        /// </summary>
        static void AdicionarFormaSentado(float k, StringBuilder log)
        {
            var inv = CultureInfo.InvariantCulture;
            const string Nome = "KxSentado";
            using var inst = new Instancia(false);
            var malha = inst.malha;
            var pele = inst.pele;
            var ossos = pele.bones;
            float un = 1f / k;   // metros de jogo → unidades do prefab

            // pose sentada de referência
            Vector3 F = Vector3.forward, R = Vector3.right;
            inst.B("Hip").rotation = Quaternion.AngleAxis(-12f, R) * inst.B("Hip").rotation;
            Vector3 coxa = new Vector3(0f, -Mathf.Sin(32f * Mathf.Deg2Rad), Mathf.Cos(32f * Mathf.Deg2Rad));
            foreach (var l in new[] { "L_", "R_" })
            {
                Transform th = inst.B(l + "Thigh");
                Vector3 dir = (inst.B(l + "Calf").position - th.position).normalized;
                th.rotation = Quaternion.FromToRotation(dir, coxa) * th.rotation;
            }
            Vector3 junta = (inst.B("L_Thigh").position + inst.B("R_Thigh").position) * .5f;

            var v = malha.vertices;
            var bp = malha.bindposes;
            var porVertice = malha.GetBonesPerVertex().ToArray();
            var pesos = malha.GetAllBoneWeights().ToArray();
            var M = new Matrix4x4[ossos.Length];
            for (int i = 0; i < ossos.Length; i++) M[i] = ossos[i].localToWorldMatrix * bp[i];
            var regiaoOssos = new HashSet<string> { P + "Hip", P + "Pelvis", P + "L_Thigh", P + "R_Thigh",
                P + "L_ThighTwist01", P + "R_ThighTwist01", P + "L_ThighTwist02", P + "R_ThighTwist02" };

            var sentado = new Vector3[v.Length];
            var lin = new Matrix4x4[v.Length];
            var naRegiao = new bool[v.Length];
            int kk = 0;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = Vector3.zero; var L = Matrix4x4.zero; float w = 0f;
                for (int j = 0; j < porVertice[i]; j++, kk++)
                {
                    var b = pesos[kk];
                    p += b.weight * M[b.boneIndex].MultiplyPoint3x4(v[i]);
                    for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) L[r, c] += b.weight * M[b.boneIndex][r, c];
                    if (regiaoOssos.Contains(ossos[b.boneIndex].name)) w += b.weight;
                }
                L[3, 3] = 1f;
                sentado[i] = p; lin[i] = L;
                Vector3 d = p - junta;
                naRegiao[i] = w > .9f && d.z < -.01f * un && d.y < .03f * un && Mathf.Abs(d.x) < .19f * un;
            }

            // plano da dobra glútea: o ponto mais baixo da região na pose sentada
            float plano = float.MaxValue;
            for (int i = 0; i < v.Length; i++) if (naRegiao[i]) plano = Mathf.Min(plano, sentado[i].y);
            float celula = .015f * un;
            var fundo = new Dictionary<(int, int), float>();
            (int, int) Celula(Vector3 p) => (Mathf.FloorToInt(p.x / celula), Mathf.FloorToInt(p.z / celula));
            for (int i = 0; i < v.Length; i++)
            {
                if (!naRegiao[i]) continue;
                var c = Celula(sentado[i]);
                fundo[c] = fundo.TryGetValue(c, out var f0) ? Mathf.Min(f0, sentado[i].y) : sentado[i].y;
            }
            // fundo suavizado: média dos vizinhos 3x3 (sem buracos entre colunas)
            var suave = new Dictionary<(int, int), float>();
            foreach (var kv in fundo)
            {
                float soma = 0f; int n = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (fundo.TryGetValue((kv.Key.Item1 + dx, kv.Key.Item2 + dz), out var f)) { soma += f; n++; }
                suave[kv.Key] = soma / n;
            }

            var dv = new Vector3[v.Length];
            int movidos = 0; float maior = 0f;
            for (int i = 0; i < v.Length; i++)
            {
                if (!naRegiao[i] || !suave.TryGetValue(Celula(sentado[i]), out var baixo)) continue;
                // perfil sentado: fundo plano até 7 cm atrás da articulação; dali para trás a nádega curva para cima
                // (sem isso o fundo de trás descia inteiro e a calça virava uma parede vertical)
                float atras = Mathf.Max(0f, -(sentado[i].z - junta.z) * k - .07f);
                float perfil = atras * atras * 12f * un;
                float vao = Mathf.Min(Mathf.Max(0f, baixo - (plano + perfil)), .09f * un);
                if (vao < .001f * un) continue;
                float altura = sentado[i].y - baixo;                    // acima do fundo da coluna
                float queda = 1f - Mathf.InverseLerp(.01f * un, vao + .04f * un, altura);
                // borda lateral e junto às articulações: entra suave
                Vector3 d = sentado[i] - junta;
                queda *= 1f - Mathf.InverseLerp(.15f * un, .19f * un, Mathf.Abs(d.x));
                queda *= Mathf.InverseLerp(-.01f * un, -.04f * un, d.z);
                if (queda <= 0f) continue;
                Vector3 desejado = new Vector3(0f, -vao * queda, 0f);
                dv[i] = lin[i].inverse.MultiplyVector(desejado);
                movidos++; maior = Mathf.Max(maior, vao * queda);
            }

            // grava como novo blendshape (os existentes ficam iguais, na mesma ordem)
            int existente = malha.GetBlendShapeIndex(Nome);
            if (existente >= 0) throw new InvalidOperationException("A malha já tem " + Nome + ": parta do backup.");
            malha.AddBlendShapeFrame(Nome, 100f, dv, null, null);
            EditorUtility.SetDirty(malha);
            AssetDatabase.SaveAssets();
            log.AppendLine(string.Format(inv, "Forma {0}: {1} vértices, maior descida {2:F1} mm (plano da dobra {3:F1} mm abaixo da articulação do quadril na pose sentada).",
                Nome, movidos, maior * k * 1000f, (junta.y - plano) * k * 1000f));
        }

        // ------------------------------------------------------------------ conferências (o que não pode mudar)
        sealed class AssinaturaCorpo
        {
            public float k;
            public Dictionary<string, Vector3> locaisMao = new Dictionary<string, Vector3>();   // ossos da mão/dedos na mão
            public Dictionary<string, Vector3> locaisPe = new Dictionary<string, Vector3>();    // ossos do pé no tornozelo
            // vértices presos 100% a um grupo rígido, no espaço do osso do grupo
            public Dictionary<string, Dictionary<int, Vector3>> rigidos = new Dictionary<string, Dictionary<int, Vector3>>();
            // vértices presos 100% a um segmento: distância ao eixo do segmento (espessura)
            public Dictionary<string, Dictionary<int, float>> raios = new Dictionary<string, Dictionary<int, float>>();
            public int vertices, submalhas, formas; public string ossosPele;
        }

        static bool Cabeca(string n) => n == P + "Head" || n.Contains("Facial") || n.Contains("Jaw") || n.Contains("Teeth") || n.Contains("Tongue") || n.Contains("Eye");
        static Func<string, bool> Mao(string l) => n => n.StartsWith(P + l) && (n.EndsWith("Hand") || n.Contains("Index") || n.Contains("Mid") || n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb"));
        static Func<string, bool> Pe(string l) => n => n.StartsWith(P + l) && (n.EndsWith("Foot") || n.Contains("Toe"));

        static AssinaturaCorpo Assinatura(float k)
        {
            using var inst = new Instancia(false);
            var a = new AssinaturaCorpo { k = k };
            var mundo = PeleNoMundo(inst.pele, inst.malha);
            var porVertice = inst.malha.GetBonesPerVertex().ToArray();
            var pesos = inst.malha.GetAllBoneWeights().ToArray();
            var nomes = inst.pele.bones.Select(b => b.name).ToArray();
            var inicio = new int[mundo.Length];
            for (int i = 1; i < mundo.Length; i++) inicio[i] = inicio[i - 1] + porVertice[i - 1];
            bool Todo(int i, Func<string, bool> grupo)
            {
                float s = 0f;
                for (int j = 0; j < porVertice[i]; j++) if (grupo(nomes[pesos[inicio[i] + j].boneIndex])) s += pesos[inicio[i] + j].weight;
                return s > .999f;
            }
            foreach (var l in new[] { "L_", "R_" })
            {
                foreach (var t in inst.B(l + "Hand").GetComponentsInChildren<Transform>(true)) a.locaisMao[t.name] = inst.B(l + "Hand").InverseTransformPoint(t.position);
                foreach (var t in inst.B(l + "Foot").GetComponentsInChildren<Transform>(true)) a.locaisPe[t.name] = inst.B(l + "Foot").InverseTransformPoint(t.position);
            }
            void Rigido(string nome, Transform osso, Func<string, bool> grupo)
            {
                var d = new Dictionary<int, Vector3>();
                for (int i = 0; i < mundo.Length; i++) if (Todo(i, grupo)) d[i] = osso.InverseTransformPoint(mundo[i]);
                a.rigidos[nome] = d;
            }
            Rigido("cabeça", inst.B("Head"), Cabeca);
            foreach (var l in new[] { "L_", "R_" })
            {
                Rigido("mão " + l[0], inst.B(l + "Hand"), Mao(l));
                Rigido("pé/tênis " + l[0], inst.B(l + "Foot"), Pe(l));
                foreach (var seg in Segmentos)
                {
                    var ossosSeg = new HashSet<string>(seg.extras.Select(e => P + l + e)) { P + l + seg.osso };
                    Vector3 c = inst.B(l + seg.osso).position, ax = (inst.B(l + seg.fim).position - c).normalized;
                    var d = new Dictionary<int, float>();
                    for (int i = 0; i < mundo.Length; i++)
                        if (Todo(i, ossosSeg.Contains)) d[i] = Vector3.ProjectOnPlane(mundo[i] - c, ax).magnitude;
                    a.raios[seg.nome + " " + l[0]] = d;
                }
            }
            a.vertices = inst.malha.vertexCount; a.submalhas = inst.malha.subMeshCount; a.formas = inst.malha.blendShapeCount;
            a.ossosPele = string.Join(",", nomes);
            return a;
        }

        static string Conferencias(Medidas antes, Medidas depois, AssinaturaCorpo a, AssinaturaCorpo d)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("Conferências (o que não pode mudar), em mm de jogo:\n");
            float Mm(float un) => un * a.k * 1000f;
            float Max(Dictionary<string, Vector3> x, Dictionary<string, Vector3> y) => x.Keys.Max(n => y.TryGetValue(n, out var q) ? (x[n] - q).magnitude : float.PositiveInfinity);
            sb.AppendLine(string.Format(inv, "  ossos da mão e dedos em relação à mão: maior diferença {0:F4} mm", Mm(Max(a.locaisMao, d.locaisMao))));
            sb.AppendLine(string.Format(inv, "  ossos do pé em relação ao tornozelo: maior diferença {0:F4} mm", Mm(Max(a.locaisPe, d.locaisPe))));
            foreach (var kv in a.rigidos)
            {
                var b = d.rigidos[kv.Key];
                float m = kv.Value.Keys.Max(i => b.TryGetValue(i, out var q) ? (kv.Value[i] - q).magnitude : float.PositiveInfinity);
                sb.AppendLine(string.Format(inv, "  {0}: {1} vértices presos só a ela, maior deslocamento no espaço do osso {2:F4} mm", kv.Key, kv.Value.Count, Mm(m)));
            }
            foreach (var kv in a.raios)
            {
                var b = d.raios[kv.Key];
                float m = kv.Value.Count == 0 ? 0f : kv.Value.Keys.Max(i => b.TryGetValue(i, out var q) ? Mathf.Abs(kv.Value[i] - q) : float.PositiveInfinity);
                sb.AppendLine(string.Format(inv, "  espessura {0}: {1} vértices, maior mudança da distância ao eixo {2:F4} mm", kv.Key, kv.Value.Count, Mm(m)));
            }
            sb.AppendLine(string.Format(inv, "  largura dos ombros {0:F4} → {1:F4} m; do quadril {2:F4} → {3:F4} m; cabeça (base→topo) {4:F4} → {5:F4} m",
                antes.larguraOmbros, depois.larguraOmbros, antes.larguraQuadril, depois.larguraQuadril, antes.cabecaAltura, depois.cabecaAltura));
            sb.AppendLine(string.Format(inv, "  vértices {0} → {1}; submalhas {2} → {3}; blendshapes {4} → {5}; ordem e nomes dos ossos iguais: {6}",
                a.vertices, d.vertices, a.submalhas, d.submalhas, a.formas, d.formas, a.ossosPele == d.ossosPele));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ fotos
        static void Fotografar(string saida, string prefixo, float k)
        {
            var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.45f, .45f, .5f);
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.type = LightType.Directional; luz.intensity = 1.2f; luz.shadows = LightShadows.None;
            luz.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.82f, .84f, .87f);
            cam.nearClipPlane = .01f; cam.farClipPlane = 20f; cam.allowMSAA = false; cam.enabled = false;

            using var inst = new Instancia(false);
            // escala de jogo fixa (a de antes; com o HeadToBall novo o jogo usa a mesma) e rosto/pés para +Z
            inst.raiz.transform.localScale *= k;
            Vector3 toes = Vector3.ProjectOnPlane(inst.B("L_ToeBase").position - inst.B("L_Foot").position + inst.B("R_ToeBase").position - inst.B("R_Foot").position, Vector3.up);
            inst.raiz.transform.rotation = Quaternion.FromToRotation(toes.normalized, Vector3.forward) * inst.raiz.transform.rotation;
            float sola = PeleNoMundo(inst.pele, inst.malha).Min(p => p.y);
            inst.raiz.transform.position -= Vector3.up * sola;
            var bones = inst.raiz.GetComponentsInChildren<Transform>(true);
            var descanso = bones.Select(b => b.localRotation).ToArray();
            void Repouso() { for (int i = 0; i < bones.Length; i++) bones[i].localRotation = descanso[i]; }
            void Girar(string osso, string filho, Vector3 para, float graus)
            {
                Transform t = inst.B(osso);
                Vector3 dir = (inst.B(filho).position - t.position).normalized;
                Vector3 eixo = Vector3.Cross(dir, para).normalized;
                t.rotation = Quaternion.AngleAxis(graus, eixo) * t.rotation;
            }

            var visual = new GameObject("PeleAssada");
            var mf = visual.AddComponent<MeshFilter>();
            var mr = visual.AddComponent<MeshRenderer>();
            mr.sharedMaterials = inst.pele.sharedMaterials;
            var assada = new Mesh();
            mf.sharedMesh = assada;
            inst.pele.enabled = false;

            void Foto(string nome, Vector3 alvo, Vector3 rumo, float tamanho, int largura, int altura)
            {
                inst.pele.BakeMesh(assada, true);
                visual.transform.SetPositionAndRotation(inst.pele.transform.position, inst.pele.transform.rotation);
                cam.transform.SetPositionAndRotation(alvo + rumo.normalized * 5f, Quaternion.LookRotation(-rumo.normalized, Vector3.up));
                cam.orthographicSize = tamanho; cam.aspect = (float)largura / altura;
                var rt = RenderTexture.GetTemporary(largura, altura, 24, RenderTextureFormat.ARGB32);
                var cpu = new Texture2D(largura, altura, TextureFormat.RGB24, false);
                var anterior = RenderTexture.active;
                try
                {
                    cam.targetTexture = rt;
                    if (GraphicsSettings.currentRenderPipeline == null) cam.Render();
                    else
                    {
                        var pedido = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                        RenderPipeline.SubmitRenderRequest(cam, pedido);
                    }
                    RenderTexture.active = rt;
                    cpu.ReadPixels(new Rect(0, 0, largura, altura), 0, 0, false);
                    cpu.Apply(false);
                    File.WriteAllBytes(Path.Combine(saida, $"{prefixo}_{nome}.png"), cpu.EncodeToPNG());
                }
                finally
                {
                    cam.targetTexture = null; RenderTexture.active = anterior;
                    RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(cpu);
                }
            }

            Vector3 F = Vector3.forward, U = Vector3.up, R = Vector3.right;
            // braço na horizontal, para o lado (para o close do cotovelo e para não tapar pernas e quadril)
            void BracoHorizontal(string l)
            {
                Transform up = inst.B(l + "Upperarm");
                Vector3 dir = (inst.B(l + "Forearm").position - up.position).normalized;
                up.rotation = Quaternion.FromToRotation(dir, l == "L_" ? -R : R) * up.rotation;
            }
            // corpo inteiro: alvo fixo e o mesmo enquadramento antes e depois, para comparar a altura
            Repouso();
            Foto("frente", new Vector3(0f, .92f, 0f), F, 1.0f, 800, 1000);
            Foto("lado", new Vector3(0f, .92f, 0f), -R, 1.0f, 800, 1000);

            // sentado: quadril e joelhos a 90°, tronco um pouco à frente, braços para a frente
            Repouso();
            foreach (var l in new[] { "L_", "R_" })
            {
                Girar(l + "Thigh", l + "Calf", F, 90f);
                Girar(l + "Calf", l + "Foot", -U, 90f);   // canela volta para baixo
                Girar(l + "Upperarm", l + "Forearm", F, 55f);
                Girar(l + "Forearm", l + "Hand", F, 30f);
            }
            Girar("Waist", "Spine01", F, 10f);
            Foto("sentado", inst.B("Hip").position + U * .2f, -R, .95f, 800, 900);
            Foto("sentado_frente", inst.B("Hip").position + U * .2f, F, .95f, 800, 900);

            // cotovelo 90° e 120° (braço esquerdo na horizontal, antebraço dobrando para a frente), visto de cima
            foreach (float g in new[] { 90f, 120f })
            {
                Repouso();
                BracoHorizontal("L_");
                Girar("L_Forearm", "L_Hand", F, g);
                Foto($"cotovelo_{g:F0}", inst.B("L_Forearm").position, U, .2f, 800, 800);
                Foto($"cotovelo_{g:F0}_frente", inst.B("L_Forearm").position, F, .2f, 800, 800);
            }
            // joelho 90° e 120° (perna esquerda), visto de lado
            foreach (float g in new[] { 90f, 120f })
            {
                Repouso(); BracoHorizontal("L_"); BracoHorizontal("R_");
                Girar("L_Calf", "L_Foot", -F, g);
                Foto($"joelho_{g:F0}", inst.B("L_Calf").position, -R, .25f, 800, 800);
            }
            // quadril 90° e 120° (coxa esquerda para a frente): de lado (glúteo) e de frente (virilha)
            foreach (float g in new[] { 90f, 120f })
            {
                Repouso(); BracoHorizontal("L_"); BracoHorizontal("R_");
                Girar("L_Thigh", "L_Calf", F, g);
                Foto($"quadril_{g:F0}", inst.B("L_Thigh").position, -R, .32f, 800, 800);
                Foto($"virilha_{g:F0}", inst.B("Pelvis").position, F, .32f, 800, 800);
            }
            // ombro: braço erguido para a frente (90°) e para cima (120°), visto de lado
            foreach (float g in new[] { 90f, 120f })
            {
                Repouso();
                Transform up = inst.B("L_Upperarm");
                Vector3 dir = (inst.B("L_Forearm").position - up.position).normalized;
                Vector3 alvo = Quaternion.AngleAxis(-g, R) * Vector3.down;   // de baixo para a frente/cima
                up.rotation = Quaternion.FromToRotation(dir, alvo) * up.rotation;
                Foto($"ombro_{g:F0}", up.position, -R, .3f, 800, 800);
            }
            Repouso();
            Object.DestroyImmediate(assada);
            Object.DestroyImmediate(visual);
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(luz.gameObject);
        }

        /// <summary>Junta antes (esquerda) e depois (direita) numa imagem só, com uma faixa no meio.</summary>
        static void Comparar(string saida)
        {
            foreach (var antes in Directory.GetFiles(saida, "antes_*.png"))
            {
                string nome = Path.GetFileName(antes).Substring("antes_".Length);
                string depois = Path.Combine(saida, "depois_" + nome);
                if (!File.Exists(depois)) continue;
                var a = new Texture2D(2, 2); a.LoadImage(File.ReadAllBytes(antes));
                var d = new Texture2D(2, 2); d.LoadImage(File.ReadAllBytes(depois));
                int faixa = 6, w = a.width + d.width + faixa, h = Mathf.Max(a.height, d.height);
                var c = new Texture2D(w, h, TextureFormat.RGB24, false);
                var fundo = new Color32[w * h];
                for (int i = 0; i < fundo.Length; i++) fundo[i] = new Color32(30, 30, 30, 255);
                c.SetPixels32(fundo);
                c.SetPixels(0, 0, a.width, a.height, a.GetPixels());
                c.SetPixels(a.width + faixa, 0, d.width, d.height, d.GetPixels());
                c.Apply(false);
                File.WriteAllBytes(Path.Combine(saida, "comparativo_" + nome), c.EncodeToPNG());
                Object.DestroyImmediate(a); Object.DestroyImmediate(d); Object.DestroyImmediate(c);
            }
        }
    }
}
