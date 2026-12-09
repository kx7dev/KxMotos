using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    [InitializeOnLoad]
    public static class KxTesteErgonomia
    {
        const string Chave = "kx.teste.ergonomia";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly string[] estados = { "rodando", "parada", "aceleracao", "frenagem", "troca",
            "batente_esq", "batente_dir", "grau_inicio", "grau", "quebra_esq", "quebra_dir", "grau_descida",
            "salto", "pouso", "rl", "re", "desmontando", "montando", "levantando", "reerguendo" };
        static readonly CultureInfo invariant = CultureInfo.InvariantCulture;
        static readonly StringBuilder resultados = new StringBuilder();
        static readonly List<(MotoMontagem.Slot slot, string id)> pecas = new List<(MotoMontagem.Slot, string)>();
        static int tipo = -1, estado, quadro, ultimoQuadro = -1, falhas, total, indicePeca, amostrasPecas;
        static MotoController moto;
        static MotoMontagem montagem;
        static Rider piloto, garupa;
        static string saida;
        static readonly int motoAlvo = LerMotoAlvo();
        static readonly bool incluirAcervo = Array.IndexOf(Environment.GetCommandLineArgs(), "-kxAcervoPiloto") >= 0;
        static readonly bool exportarEstresse = Array.IndexOf(Environment.GetCommandLineArgs(), "-kxMalhasEstressePiloto") >= 0;
        static readonly bool bancadaMaos = Array.IndexOf(Environment.GetCommandLineArgs(), "-kxBancadaMaos") >= 0;

        static int LerMotoAlvo()
        {
            var args = Environment.GetCommandLineArgs();
            int posicao = Array.IndexOf(args, "-kxMotoErgonomia");
            return posicao >= 0 && posicao + 1 < args.Length && int.TryParse(args[posicao + 1], out int indice)
                ? indice : -1;
        }

        static KxTesteErgonomia()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            if (bancadaMaos)
            {
                const string fonte = "Assets/KxMotos/Resources/Piloto/source/Mozo_x.fbx";
                var importador = (ModelImporter)AssetImporter.GetAtPath(fonte);
                if (!importador.isReadable)
                {
                    importador.isReadable = true;
                    importador.SaveAndReimport();
                }
            }
            PlayerSettings.companyName = "KxMotos QA local";
            PlayerSettings.productName = "Matriz de ergonomia";
            KxGame.ModoCidade = false;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null) return;
                if (saida == null)
                {
                    var args = Environment.GetCommandLineArgs();
                    int destino = Array.IndexOf(args, "-kxSaida");
                    saida = Path.GetFullPath(destino >= 0 && destino + 1 < args.Length ? args[destino + 1] : "Logs/Ergonomia");
                    Directory.CreateDirectory(saida);
                    Time.captureFramerate = 60;
                    KxOnline.TestarPacotesErgonomia();
                    resultados.AppendLine("moto;estado;ocupante;lado;pulso_m;tornozelo_m;flex_joelho;flex_cotovelo;resultado");
                }
                if (moto == null) ProximaMoto();
                if (moto == null) return;
                if (estado == estados.Length)
                {
                    ValidarPecas();
                    return;
                }
                string nome = estados[estado];
                if (quadro == 0) Configurar(nome, 0);
                if (nome == "re" || nome == "desmontando" || nome == "montando" || nome == "levantando" || nome == "reerguendo")
                    Configurar(nome, (quadro + 1) / 24f);
                Call(piloto, "FixedUpdate");
                Call(garupa, "FixedUpdate");
                Call(piloto, "LateUpdate");
                Call(garupa, "LateUpdate");
                if (++quadro < 24) return;
                Analisar(piloto, nome, false);
                Analisar(garupa, nome, true);
                if (exportarEstresse || nome == "rodando" || nome == "grau" || nome == "quebra_esq" || nome == "frenagem")
                    Exportar(nome);
                if (bancadaMaos && nome == "frenagem")
                {
                    ExportarPeleDaBancada();
                    Finalizar(0);
                    return;
                }
                estado++;
                quadro = 0;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Finalizar(1);
            }
        }

        static void ProximaMoto()
        {
            if (garupa != null) Object.Destroy(garupa.gameObject);
            do { tipo++; } while (tipo < KxGame.MotoNomes.Length &&
                (!incluirAcervo && !KxGame.MotoDisponivel(tipo) || motoAlvo >= 0 && tipo != motoAlvo));
            if (tipo >= KxGame.MotoNomes.Length)
            {
                Finalizar(falhas == 0 ? 0 : 1);
                return;
            }
            Call(KxGame.Instance, "MontarMoto", tipo);
            moto = KxGame.Instance.LocalMoto;
            piloto = Rider.Instance;
            if (moto == null || piloto == null) throw new InvalidOperationException($"Moto ou piloto ausente no índice {tipo}.");
            piloto.ForceRide();
            piloto.enabled = false;
            moto.enabled = false;
            moto.input.enabled = false;
            moto.GetComponent<Rigidbody>().isKinematic = true;
            moto.ResetTo(Vector3.up * .035f, Quaternion.identity);
            moto.SetParked(false);
            montagem = moto.GetComponent<MotoMontagem>();
            montagem.RestaurarTudo();
            garupa = Rider.CreateRemote(moto.leanPivot, moto);
            if (garupa == null || !UsaMotocaLoko(piloto) || !UsaMotocaLoko(garupa))
                throw new InvalidOperationException($"MotocaLoko ausente no piloto ou no garupa da moto {tipo}.");
            if (exportarEstresse && !File.Exists(Path.Combine(saida, "MotocaLoko_bind.json")))
                File.WriteAllText(Path.Combine(saida, "MotocaLoko_bind.json"), piloto.PeleMotocaBlenderEditor());
            garupa.SetPillion(moto);
            garupa.enabled = false;
            pecas.Clear();
            foreach (var slot in montagem.Slots)
                foreach (var variante in slot.variantes)
                    if (variante.id != "original" && montagem.Compativel(slot, variante.id))
                        pecas.Add((slot, variante.id));
            estado = quadro = indicePeca = 0;
            string erros = KxErgonomiaEditor.Validar(moto.GetComponent<MotoErgonomia>());
            var ergonomia = moto.GetComponent<MotoErgonomia>();
            if (!ergonomia.ManeteVinculadoEditor(false) || !ergonomia.ManeteVinculadoEditor(true))
            {
                falhas++;
                Debug.LogError($"Vínculo dos manetes da moto {tipo}: esquerda {ergonomia.ManeteVinculadoEditor(false)}, direita {ergonomia.ManeteVinculadoEditor(true)}.");
            }
            if (!ergonomia.AceleradorVinculadoEditor)
            {
                falhas++;
                Debug.LogError($"Vínculo do acelerador ausente na moto {tipo}.");
            }
            if (erros.Length > 0) { falhas++; Debug.LogError($"{tipo}: {erros}"); }
        }

        static void Configurar(string nome, float u)
        {
            float wh = 0f, lean = 0f, steer = 0f, speed = 11f, freio = 0f, tras = 0f, throttle = 0f, arfagem = 0f;
            bool chao = true;
            if (nome == "parada") speed = 0f;
            if (nome == "aceleracao") throttle = 1f;
            if (nome == "frenagem") { freio = 1f; tras = .7f; }
            if (nome == "batente_esq" || nome == "batente_dir") { steer = nome == "batente_esq" ? -1f : 1f; speed = 3f; }
            if (nome == "grau_inicio") { wh = 22f; arfagem = 75f; throttle = .85f; }
            if (nome == "grau") { wh = 68f; throttle = .4f; }
            if (nome == "quebra_esq" || nome == "quebra_dir")
            {
                wh = 61f; lean = nome == "quebra_esq" ? -39f : 39f; steer = -Mathf.Sign(lean);
            }
            if (nome == "grau_descida") { wh = 28f; tras = .8f; arfagem = -90f; }
            if (nome == "salto") { wh = 12f; chao = false; }
            if (nome == "pouso") { wh = 4f; arfagem = -35f; }
            if (nome == "rl") { wh = -25f; freio = .9f; }
            if (nome == "re") { speed = -.9f; }
            Set(moto, "grounded", chao);
            Set(moto, "wheelie", wh);
            Set(moto, "wheelieVel", arfagem * Mathf.Deg2Rad);
            Set(moto, "lean", lean);
            Set(moto, "steer", steer);
            Set(moto, "forwardSpeed", speed);
            Set(moto, "throttle", throttle);
            Set(moto, "brake", freio);
            Set(moto, "rearBrake", tras);
            Set(moto, "shiftTimer", nome == "troca" ? .1f : 0f);
            Set(moto, "sentidoCambio", nome == "troca" ? (sbyte)1 : (sbyte)0);
            Set(moto, "reverseTimer", nome == "re" ? .2f : 0f);
            moto.leanPivot.localRotation = Quaternion.Euler(-wh, 0f, -lean);
            if (moto.steerPivot != null)
                moto.steerPivot.localRotation = Quaternion.AngleAxis(steer * moto.batenteDirecao, moto.steerAxis);
            string state = nome == "desmontando" ? "Dismounting" : nome == "montando" ? "Mounting"
                : nome == "levantando" ? "GettingUp" : nome == "reerguendo" ? "PickingUp" : "Riding";
            FieldInfo field = typeof(Rider).GetField("state", Privado);
            field.SetValue(piloto, Enum.Parse(field.FieldType, state));
            Set(piloto, "tl", nome == "montando" ? 1f - u : u);
            Set(piloto, "gt", u);
            Set(piloto, "pt", u);
        }

        static void ValidarPecas()
        {
            if (indicePeca >= pecas.Count)
            {
                Object.Destroy(garupa.gameObject);
                garupa = null;
                moto = null;
                return;
            }
            if (quadro == 0)
            {
                Configurar("rodando", 0);
                var (slot, id) = pecas[indicePeca];
                montagem.CancelarPrevia();
                montagem.Prever(slot, id);
                if (slot.exibida != id) throw new InvalidOperationException($"Peça não exibida: {tipo}/{slot.tipo}/{id}");
            }
            Call(piloto, "LateUpdate");
            Call(garupa, "LateUpdate");
            if (++quadro < 16) return;
            var atual = pecas[indicePeca++];
            Analisar(piloto, atual.slot.tipo + "/" + atual.id, false);
            Analisar(garupa, atual.slot.tipo + "/" + atual.id, true);
            amostrasPecas++;
            quadro = 0;
        }

        static void Analisar(Rider pessoa, string nome, bool passageiro)
        {
            bool transicao = nome == "desmontando" || nome == "montando" || nome == "levantando" || nome == "reerguendo";
            foreach (string lado in new[] { "L", "R" })
            {
                var mao = Osso(pessoa, "hand" + lado);
                var alvoMao = passageiro ? Osso(pessoa, "pillionGrab" + lado).position
                    : (Vector3)typeof(Rider).GetField("alvoPulso" + lado, Privado).GetValue(pessoa);
                var pe = Osso(pessoa, "foot" + lado);
                var args = new object[] { moto, passageiro, lado == "L" ? -1f : 1f, null, null };
                typeof(Rider).GetMethod("AlvoPe", Privado).Invoke(pessoa, args);
                float pulso = Vector3.Distance(mao.position, alvoMao);
                float tornozelo = Vector3.Distance(pe.position, (Vector3)args[3]);
                float joelho = Flexao(pessoa, "thigh", "calf", "foot", lado);
                float cotovelo = Flexao(pessoa, "up", "lo", "hand", lado);
                bool medirPe = !(!passageiro && (transicao || nome == "re" || nome == "parada" && lado == "L"));
                bool medirMao = passageiro || !transicao;
                bool ok = float.IsFinite(pulso + tornozelo + joelho + cotovelo)
                    && (!medirMao || pulso < .025f) && (!medirPe || tornozelo < .015f)
                    && joelho < 165f && cotovelo < 165f;
                total++;
                if (!ok) falhas++;
                resultados.AppendLine(FormattableString.Invariant(
                    $"{tipo};{nome};{(passageiro ? "garupa" : "piloto")};{lado};{pulso:F5};{tornozelo:F5};{joelho:F2};{cotovelo:F2};{(ok ? "OK" : "FALHA")}"));
            }
        }

        static float Flexao(Rider r, string a, string b, string c, string lado)
        {
            var meio = Osso(r, b + lado).position;
            return 180f - Vector3.Angle(Osso(r, a + lado).position - meio, Osso(r, c + lado).position - meio);
        }

        static void Exportar(string estado)
        {
            if (exportarEstresse)
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_rig_local.json"), piloto.RigNoChassiBlenderEditor());
            if (motoAlvo == tipo && (estado == "rodando" || estado == "frenagem"))
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_rig.json"), piloto.PoseBlenderEditor());
            if (estado == "rodando")
            {
                var linha = new LinhasManetes { alturaBase = moto.leanPivot.position.y,
                    esquerda = piloto.LinhaManeteEditor(false), direita = piloto.LinhaManeteEditor(true) };
                piloto.ManoplaEditor(out linha.centroManopla, out linha.eixoManopla, out linha.raioManopla);
                piloto.ManoplaEditor(false, out linha.centroManoplaEsquerda, out linha.eixoManoplaEsquerda, out linha.raioManoplaEsquerda);
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}.json"), JsonUtility.ToJson(linha, true));
            }
            var p = Path.Combine(saida, $"{tipo}_{estado}.obj");
            using var arquivo = new StreamWriter(p);
            int vertex = 1;
            var temporaria = new Mesh();
            Matrix4x4 referencial = exportarEstresse ? moto.leanPivot.worldToLocalMatrix : Matrix4x4.identity;
            var conjuntos = new[]
            {
                (nome: "moto", raiz: moto.leanPivot),
                (nome: "piloto", raiz: Osso(piloto, "model")),
                (nome: "garupa", raiz: Osso(garupa, "model"))
            };
            var antigo = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = invariant;
            try
            {
                foreach (var conjunto in conjuntos)
                {
                    if (exportarEstresse && conjunto.nome == "garupa") continue;
                    foreach (var rend in conjunto.raiz.GetComponentsInChildren<Renderer>())
                    {
                        if (!rend.enabled || rend.forceRenderingOff || rend is ParticleSystemRenderer) continue;
                        if (conjunto.nome == "moto" && (rend.transform.IsChildOf(piloto.transform) || rend.transform.IsChildOf(garupa.transform))) continue;
                        var lod = rend.GetComponentInParent<LODGroup>();
                        if (lod != null && Array.IndexOf(lod.GetLODs()[0].renderers, rend) < 0) continue;
                        Mesh mesh;
                        Matrix4x4 paraMundo = rend.transform.localToWorldMatrix;
                        if (rend is SkinnedMeshRenderer skin)
                        {
                            skin.BakeMesh(temporaria, false);
                            mesh = temporaria;
                            paraMundo = KxTestePilotoVivo.MatrizPeleNaCena(skin, temporaria);
                        }
                        else if (rend.TryGetComponent<MeshFilter>(out var filtro)) mesh = filtro.sharedMesh;
                        else continue;
                        if (mesh == null || !mesh.isReadable) continue;
                        arquivo.WriteLine($"o {conjunto.nome}_{rend.name.Replace(' ', '_')}");
                        var verts = mesh.vertices;
                        Matrix4x4 paraExportacao = referencial * paraMundo;
                        foreach (var v in verts)
                        {
                            Vector3 w = paraExportacao.MultiplyPoint3x4(v);
                            arquivo.WriteLine($"v {w.x:R} {w.z:R} {w.y:R}");
                        }
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                            var tris = mesh.GetTriangles(sub);
                            for (int i = 0; i < tris.Length; i += 3)
                                arquivo.WriteLine($"f {tris[i] + vertex} {tris[i + 2] + vertex} {tris[i + 1] + vertex}");
                        }
                        vertex += verts.Length;
                    }
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = antigo;
                Object.Destroy(temporaria);
            }
        }

        static void ExportarPeleDaBancada()
        {
            using var arquivo = new BinaryWriter(File.Create(Path.Combine(saida, $"{tipo}_frenagem_pele.bin")));
            var peles = Array.FindAll(Osso(piloto, "model").GetComponentsInChildren<SkinnedMeshRenderer>(),
                skin => skin.enabled && skin.sharedMesh != null);
            arquivo.Write(peles.Length);
            var avaliada = new Mesh();
            try
            {
                foreach (var skin in peles)
                {
                    skin.BakeMesh(avaliada, false);
                    var vertices = avaliada.vertices;
                    var pesos = skin.sharedMesh.boneWeights;
                    var ossos = skin.bones;
                    if (pesos.Length != vertices.Length)
                        throw new InvalidOperationException($"Pesos incompatíveis na malha {skin.name}.");
                    arquivo.Write(skin.name);
                    arquivo.Write(ossos.Length);
                    foreach (var osso in ossos) arquivo.Write(osso != null ? osso.name : "");
                    arquivo.Write(vertices.Length);
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 p = skin.transform.TransformPoint(vertices[i]);
                        arquivo.Write(p.x); arquivo.Write(p.z); arquivo.Write(p.y);
                        BoneWeight peso = pesos[i];
                        arquivo.Write(peso.boneIndex0); arquivo.Write(peso.weight0);
                        arquivo.Write(peso.boneIndex1); arquivo.Write(peso.weight1);
                        arquivo.Write(peso.boneIndex2); arquivo.Write(peso.weight2);
                        arquivo.Write(peso.boneIndex3); arquivo.Write(peso.weight3);
                    }
                    var indices = avaliada.triangles;
                    arquivo.Write(indices.Length / 3);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        arquivo.Write(indices[i]);
                        arquivo.Write(indices[i + 2]);
                        arquivo.Write(indices[i + 1]);
                    }
                }
            }
            finally { Object.Destroy(avaliada); }
        }

        static bool UsaMotocaLoko(Rider ocupante)
            => (bool)typeof(Rider).GetField("rigPG2", Privado).GetValue(ocupante);

        static Transform Osso(Rider r, string campo) => (Transform)typeof(Rider).GetField(campo, Privado).GetValue(r);
        [Serializable] sealed class LinhasManetes
        {
            public float alturaBase, raioManopla;
            public Vector3[] esquerda, direita;
            public Vector3 centroManopla, eixoManopla;
            public Vector3 centroManoplaEsquerda, eixoManoplaEsquerda;
            public float raioManoplaEsquerda;
        }
        static void Set(object objeto, string campo, object valor) => objeto.GetType().GetField(campo, Privado).SetValue(objeto, valor);
        static void Call(object objeto, string metodo, params object[] args) => objeto.GetType().GetMethod(metodo, Privado).Invoke(objeto, args);

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            if (saida != null) File.WriteAllText(Path.Combine(saida, "matriz.csv"), resultados.ToString());
            Debug.Log($"Ergonomia: {total} pares de membros, {amostrasPecas} trocas de peças, {falhas} falhas.");
            EditorApplication.Exit(codigo);
        }
    }
}
