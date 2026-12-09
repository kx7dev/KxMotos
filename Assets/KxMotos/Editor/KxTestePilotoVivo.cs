using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Piloto com física real: moto ligada, Rigidbody solto, MotoController/Rider rodando sozinhos. O teste só
    /// injeta o comando (acelerar, curvar, frear, embreagem) e exporta a pose em momentos fixos de cada moto.
    /// Uso (cópia de QA): Unity -batchmode -nographics -projectPath ... -executeMethod KxMotos.EditorTools.KxTestePilotoVivo.Batch
    /// </summary>
    [InitializeOnLoad]
    public static class KxTestePilotoVivo
    {
        const string Chave = "kx.teste.piloto.vivo";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string[] argumentos = Environment.GetCommandLineArgs();
        static readonly bool cidade = Array.IndexOf(argumentos, "-kxCidadePiloto") >= 0;
        static readonly bool originais = Array.IndexOf(argumentos, "-kxOriginaisPiloto") >= 0;
        static readonly bool fotografar = Array.IndexOf(argumentos, "-kxFotoPiloto") >= 0;
        static readonly bool soRepouso = Array.IndexOf(argumentos, "-kxRepousoPiloto") >= 0;
        static readonly int[] motos = SelecionarMotos();
        // (segundo, nome) dos instantes exportados
        static readonly (float t, string nome)[] amostras =
        {
            (2.0f, "parado"), (6.0f, "acelerando"), (9.2f, "curva"), (10.4f, "curva_esquerda"),
            (10.8f, "freio_parcial"), (11.6f, "freando"), (13.2f, "embreagem"), (14.0f, "retomada")
        };
        static int indiceMoto = -1, proximaAmostra, ultimoQuadro = -1;
        static float inicio;
        static MotoController moto;
        static Rider piloto;
        static Camera cameraCaptura;
        static string saida;
        static bool exportarRig;
        static readonly StringBuilder log = new StringBuilder();

        static KxTestePilotoVivo()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = cidade;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            if (motos.Length == 0) throw new ArgumentException("Nenhuma moto válida selecionada para o ensaio.");
            if (fotografar && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("O ensaio visual precisa de um dispositivo gráfico ativo.");
            KxGame.ModoCidade = cidade;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static int[] SelecionarMotos()
        {
            var catalogo = Enumerable.Range(0, KxGame.MotoNomes.Length);
            if (Array.IndexOf(argumentos, "-kxAcervoPiloto") < 0)
                catalogo = catalogo.Where(KxGame.MotoDisponivel);
            int selecao = Array.IndexOf(argumentos, "-kxMotoPiloto");
            if (selecao >= 0)
            {
                if (selecao + 1 >= argumentos.Length) return Array.Empty<int>();
                var ids = argumentos[selecao + 1].Split(',');
                if (ids.Any(id => !int.TryParse(id, out _))) return Array.Empty<int>();
                var pedidas = ids.Select(int.Parse).ToHashSet();
                catalogo = catalogo.Where(pedidas.Contains);
            }
            return catalogo.ToArray();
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
                    int i = Array.IndexOf(args, "-kxSaida");
                    exportarRig = Array.IndexOf(args, "-kxRigMotoca") >= 0;
                    saida = Path.GetFullPath(i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/PilotoVivo");
                    Directory.CreateDirectory(saida);
                    Time.captureFramerate = 60;
                    log.AppendLine("moto;t;vel_kmh;marcha_ok;freio;embreagem;quadril_dy_mm;quadril_dz_mm;molejo_y_mm;molejo_z_mm;grau_deg;inclinacao_deg;esterco;suspensao_mm");
                }
                if (moto == null) { ProximaMoto(); return; }
                float t = Time.time - inicio;
                Comandar(t);
                // desvio do quadril em relação ao ponto de banco desta moto (espaço do chassi)
                var pelvis = (Transform)typeof(Rider).GetField("pelvis", Privado).GetValue(piloto);
                Vector3 hipAlvo = (Vector3)typeof(Rider).GetProperty("HipPoint", Privado).GetValue(piloto);
                Vector3 hipReal = moto.leanPivot.InverseTransformPoint(pelvis.position);
                var molejo = typeof(Rider).GetField("molejo", Privado)?.GetValue(piloto);
                Vector3 mq = molejo != null ? (Vector3)molejo.GetType().GetProperty("Quadril").GetValue(molejo) : Vector3.zero;
                if (Time.frameCount % 6 == 0)
                    log.AppendLine(FormattableString.Invariant(
                        $"{motos[indiceMoto]};{t:F2};{moto.SpeedKmh:F1};1;{moto.FrontBrake:F2};{moto.Clutch:F2};{(hipReal.y - hipAlvo.y) * 1000:F0};{(hipReal.z - hipAlvo.z) * 1000:F0};{mq.y * 1000:F0};{mq.z * 1000:F0};{moto.Wheelie:F2};{moto.Lean:F2};{moto.Steering:F3};{moto.MovimentoSuspensao * 1000f:F1}"));
                if (proximaAmostra < amostras.Length && t >= amostras[proximaAmostra].t)
                {
                    Exportar(amostras[proximaAmostra].nome);
                    proximaAmostra++;
                }
                if (proximaAmostra >= (soRepouso ? 1 : amostras.Length)) moto = null;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Finalizar(1);
            }
        }

        static void ProximaMoto()
        {
            indiceMoto++;
            if (indiceMoto >= motos.Length) { Finalizar(0); return; }
            int tipo = motos[indiceMoto];
            Call(KxGame.Instance, "MontarMoto", tipo);
            moto = KxGame.Instance.LocalMoto;
            piloto = Rider.Instance;
            if (moto == null || piloto == null) throw new InvalidOperationException($"Moto ou piloto ausente no índice {tipo}.");
            var montagem = moto.GetComponent<MotoMontagem>();
            if (montagem == null || montagem.Tipo != tipo)
                throw new InvalidOperationException($"A carga não montou o modelo solicitado {tipo}.");
            if (originais) montagem.RestaurarTudo();
            piloto.ForceRide();
            if (!cidade) moto.ResetTo(Vector3.up * .05f, Quaternion.identity);
            if (exportarRig && indiceMoto == 0)
                File.WriteAllText(Path.Combine(saida, "MotocaLoko_bind.json"), piloto.PeleMotocaBlenderEditor());
            if (exportarRig)
            {
                var pecas = new StringBuilder();
                foreach (var r in moto.leanPivot.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !r.forceRenderingOff)
                        pecas.AppendLine($"{r.name};{MotoOficinaPerfil.Caminho(r.transform, moto.leanPivot)}");
                File.WriteAllText(Path.Combine(saida, $"{tipo}_pecas.csv"), pecas.ToString());
            }
            moto.SetParked(false);
            moto.input.enabled = false;
            inicio = Time.time;
            proximaAmostra = 0;
        }

        static void Comandar(float t)
        {
            float th = 0f, br = 0f, rb = 0f, st = 0f, cl = 0f;
            if (t > 2.5f && t < 8f) th = moto.SpeedKmh < 55f ? .5f : .05f;
            if (t >= 8f && t < 10.5f) { th = moto.SpeedKmh < 55f ? .3f : .05f; st = t < 9.45f ? .45f : -.42f; }
            if (t >= 10.5f && t < 11f) br = .32f;
            if (t >= 11f && t < 12.5f) { br = 1f; rb = .5f; }
            if (t >= 12.5f && t < 13.4f) { cl = 1f; br = .4f; }
            if (t >= 13.4f) th = .42f;
            Set(moto.input, "Throttle", th);
            Set(moto.input, "Brake", br);
            Set(moto.input, "RearBrake", rb);
            Set(moto.input, "Steer", st);
            Set(moto.input, "Clutch", cl);
            Set(moto.input, "Body", 0f);
        }

        static void Set(object alvo, string prop, object valor)
        {
            var f = alvo.GetType().GetField($"<{prop}>k__BackingField", Privado);
            if (f != null) f.SetValue(alvo, valor);
            else alvo.GetType().GetProperty(prop, Privado).SetValue(alvo, valor);
        }

        static void Exportar(string estado)
        {
            int tipo = motos[indiceMoto];
            File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_rig.json"), piloto.PoseBlenderEditor());
            if (exportarRig)
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_rig_local.json"), piloto.RigNoChassiBlenderEditor());
            // tudo no espaço do chassi (leanPivot) para comparar com o banco sem a inclinação e a posição na pista
            Matrix4x4 paraChassi = moto.leanPivot.worldToLocalMatrix;
            var p = Path.Combine(saida, $"{tipo}_{estado}.obj");
            var antigo = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var temporaria = new Mesh();
            var ergonomia = moto.GetComponent<MotoErgonomia>();
            try
            {
                using var arquivo = new StreamWriter(p);
                int vertex = 1;
                var model = (Transform)typeof(Rider).GetField("model", Privado).GetValue(piloto);
                foreach (var conjunto in new[] { (nome: "moto", raiz: moto.leanPivot), (nome: "piloto", raiz: model) })
                    foreach (var rend in conjunto.raiz.GetComponentsInChildren<Renderer>())
                    {
                        if (!rend.enabled || rend.forceRenderingOff || rend is ParticleSystemRenderer) continue;
                        if (conjunto.nome == "moto" && rend.transform.IsChildOf(piloto.transform)) continue;
                        var lod = rend.GetComponentInParent<LODGroup>();
                        if (lod != null && Array.IndexOf(lod.GetLODs()[0].renderers, rend) < 0) continue;
                        Mesh mesh; Matrix4x4 paraMundo = rend.transform.localToWorldMatrix;
                        if (rend is SkinnedMeshRenderer skin)
                        {
                            skin.BakeMesh(temporaria, false); mesh = temporaria;
                            paraMundo = MatrizPeleNaCena(skin, temporaria);
                        }
                        else if (rend.TryGetComponent<MeshFilter>(out var filtro)) mesh = filtro.sharedMesh;
                        else continue;
                        if (mesh == null || !mesh.isReadable) continue;
                        arquivo.WriteLine($"o {conjunto.nome}_{rend.name.Replace(' ', '_')}");
                        Matrix4x4 m = paraChassi * paraMundo;
                        foreach (var v in mesh.vertices) { Vector3 w = m.MultiplyPoint3x4(v); arquivo.WriteLine($"v {w.x:R} {w.z:R} {w.y:R}"); }
                        for (int sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                            var tris = mesh.GetTriangles(sub);
                            for (int i = 0; i < tris.Length; i += 3)
                                arquivo.WriteLine($"f {tris[i] + vertex} {tris[i + 2] + vertex} {tris[i + 1] + vertex}");
                        }
                        vertex += mesh.vertexCount;
                    }
                // ossos no espaço do chassi
                var sb = new StringBuilder();
                var bones = (System.Collections.IList)typeof(Rider).GetField("bones", Privado).GetValue(piloto);
                foreach (Transform b in bones)
                {
                    Vector3 l = moto.leanPivot.InverseTransformPoint(b.position);
                    sb.AppendLine(FormattableString.Invariant($"{b.name};{l.x:F5};{l.y:F5};{l.z:F5}"));
                }
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_ossos.csv"), sb.ToString());
                // pele do quadril no espaço local do osso da pelve (para medir os pontos de apoio no banco)
                var pelve = (Transform)typeof(Rider).GetField("pelvis", Privado).GetValue(piloto);
                var pv = new StringBuilder();
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled || skin.sharedMesh == null) continue;
                    skin.BakeMesh(temporaria, false);
                    var mundo = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                    foreach (var v in temporaria.vertices)
                    {
                        Vector3 w = mundo.MultiplyPoint3x4(v);
                        if ((w - pelve.position).sqrMagnitude > .3f * .3f) continue;
                        Vector3 l = pelve.InverseTransformPoint(w), c = moto.leanPivot.InverseTransformPoint(w);
                        pv.AppendLine(FormattableString.Invariant($"{l.x:F5};{l.y:F5};{l.z:F5};{c.x:F5};{c.y:F5};{c.z:F5}"));
                    }
                }
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_pelve.csv"), pv.ToString());
                // pele perto do quadril com os pesos de cada osso (posição local em cada osso), para os pontos de apoio
                var ap = new StringBuilder();
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = skin.sharedMesh;
                    if (!skin.enabled || mesh == null || !mesh.isReadable) continue;
                    var verts = mesh.vertices; var pesos = mesh.boneWeights; var bp = mesh.bindposes; var bs = skin.bones;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var bw = pesos[i];
                        int[] id = { bw.boneIndex0, bw.boneIndex1, bw.boneIndex2, bw.boneIndex3 };
                        float[] wt = { bw.weight0, bw.weight1, bw.weight2, bw.weight3 };
                        Vector3 w = Vector3.zero; var loc = new Vector3[4];
                        for (int k = 0; k < 4; k++)
                        {
                            if (wt[k] <= 0f || bs[id[k]] == null) continue;
                            loc[k] = bp[id[k]].MultiplyPoint3x4(verts[i]);
                            w += wt[k] * bs[id[k]].localToWorldMatrix.MultiplyPoint3x4(loc[k]);
                        }
                        if ((w - pelve.position).sqrMagnitude > .40f * .40f) continue;
                        Vector3 c = moto.leanPivot.InverseTransformPoint(w);
                        var linha = new StringBuilder(FormattableString.Invariant($"{skin.name};{i};{c.x:F5};{c.y:F5};{c.z:F5}"));
                        for (int k = 0; k < 4; k++)
                            if (wt[k] > 0f && bs[id[k]] != null)
                                linha.Append(FormattableString.Invariant($";{bs[id[k]].name};{wt[k]:F4};{loc[k].x:F6};{loc[k].y:F6};{loc[k].z:F6}"));
                        ap.AppendLine(linha.ToString());
                    }
                }
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_apoio.csv"), ap.ToString());
                // linhas dos manetes no espaço do chassi (já com o curso do manete aplicado)
                var dir = piloto.LinhaManeteEditor(true); var esq = piloto.LinhaManeteEditor(false);
                var lin = new StringBuilder();
                foreach (var v in dir) { var l = moto.leanPivot.InverseTransformPoint(v); lin.AppendLine(FormattableString.Invariant($"D;{l.x:F5};{l.y:F5};{l.z:F5}")); }
                foreach (var v in esq) { var l = moto.leanPivot.InverseTransformPoint(v); lin.AppendLine(FormattableString.Invariant($"E;{l.x:F5};{l.y:F5};{l.z:F5}")); }
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_manetes.csv"), lin.ToString());
                var guias = new StringBuilder();
                void Guia(string nome, Vector3 mundo)
                {
                    var p = moto.leanPivot.InverseTransformPoint(mundo);
                    guias.AppendLine(FormattableString.Invariant($"{nome};{p.x:F5};{p.y:F5};{p.z:F5}"));
                }
                foreach (bool direita in new[] { false, true })
                {
                    piloto.ManoplaEditor(direita, out var centro, out var eixo, out float raio);
                    string lado = direita ? "D" : "E";
                    Guia($"manopla_{lado}", centro);
                    Guia($"eixo_{lado}", centro + eixo * .05f);
                    Guia($"raio_{lado}", centro + moto.leanPivot.up * raio);
                    Guia($"pedaleira_{lado}", ergonomia.Ponto(direita ? TipoContatoErgonomico.PePilotoDireito : TipoContatoErgonomico.PePilotoEsquerdo));
                    if (piloto.ApoioSolaMontadaEditor(direita, out var sola, out var apoio))
                    {
                        Guia($"sola_{lado}", sola);
                        Guia($"apoio_sola_{lado}", apoio);
                    }
                }
                File.WriteAllText(Path.Combine(saida, $"{tipo}_{estado}_contatos.csv"), guias.ToString());
            }
            finally { CultureInfo.CurrentCulture = antigo; Object.Destroy(temporaria); }
            float corr = (float)typeof(Rider).GetMethod("AssentoNoBanco", Privado).Invoke(piloto, new object[] { 0f });
            var leituraBanco = new object[] { Vector3.zero };
            bool temApoio = (bool)typeof(Rider).GetMethod("MedirApoioBanco", Privado).Invoke(piloto, leituraBanco);
            var folgas = (Vector3)leituraBanco[0] * 1000f;
            Debug.Log($"PilotoVivo: {tipo}/{estado} vel {moto.SpeedKmh:F1} km/h freio {moto.FrontBrake:F2} embreagem {moto.Clutch:F2} assento_agora {corr * 1000f:F1} mm manetes E/D {ergonomia.ManeteVinculadoEditor(false)}/{ergonomia.ManeteVinculadoEditor(true)} acelerador {ergonomia.AceleradorVinculadoEditor} glúteos/contorno {(temApoio ? folgas.ToString("F1") : "sem apoio medido")} mm");
            if (fotografar && (estado == "parado" || estado == "freando" || estado == "curva_esquerda"))
                Fotografar(tipo, estado);
        }

        // Alguns FBX montados herdaram a escala do esqueleto no BakeMesh.
        // Confere amostras com o skinning real antes de decidir se reaplica a escala do renderer.
        internal static Matrix4x4 MatrizPeleNaCena(SkinnedMeshRenderer pele, Mesh deformada)
        {
            Transform t = pele.transform;
            Matrix4x4 completa = t.localToWorldMatrix;
            if ((t.lossyScale - Vector3.one).sqrMagnitude < 1e-8f) return completa;

            var semEscala = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            Mesh origem = pele.sharedMesh;
            if (origem == null || !origem.isReadable || origem.vertexCount != deformada.vertexCount)
                return completa;
            var pesos = origem.boneWeights;
            var poses = origem.bindposes;
            var ossos = pele.bones;
            if (pesos.Length != origem.vertexCount || poses.Length == 0 || poses.Length != ossos.Length)
                return completa;

            var malhaOrigem = origem.vertices;
            var malhaPosada = deformada.vertices;
            var matrizes = new Matrix4x4[ossos.Length];
            for (int i = 0; i < ossos.Length; i++)
                if (ossos[i] != null) matrizes[i] = ossos[i].localToWorldMatrix * poses[i];

            float erroCompleta = 0f, erroSemEscala = 0f;
            int passo = Mathf.Max(1, malhaOrigem.Length / 24);
            for (int i = 0; i < malhaOrigem.Length; i += passo)
            {
                BoneWeight w = pesos[i];
                if (w.weight0 <= 0f || ossos[w.boneIndex0] == null) continue;
                Vector3 v = malhaOrigem[i];
                Vector3 esperada = matrizes[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0;
                if (w.weight1 > 0f) esperada += matrizes[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1;
                if (w.weight2 > 0f) esperada += matrizes[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2;
                if (w.weight3 > 0f) esperada += matrizes[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                erroCompleta += (completa.MultiplyPoint3x4(malhaPosada[i]) - esperada).sqrMagnitude;
                erroSemEscala += (semEscala.MultiplyPoint3x4(malhaPosada[i]) - esperada).sqrMagnitude;
            }
            return erroSemEscala < erroCompleta ? semEscala : completa;
        }

        static void Fotografar(int tipo, string estado)
        {
            if (cameraCaptura == null)
            {
                cameraCaptura = new GameObject("Câmera de verificação ergonômica").AddComponent<Camera>();
                if (Camera.main != null) cameraCaptura.CopyFrom(Camera.main);
                cameraCaptura.enabled = false;
                cameraCaptura.orthographic = true;
                cameraCaptura.nearClipPlane = .05f;
                cameraCaptura.farClipPlane = 100f;
                cameraCaptura.allowMSAA = false;
            }
            var vistas = new (string nome, Vector3 alvo, Vector3 rumo, float distancia)[]
            {
                ("lado", new Vector3(0f, .85f, .02f), new Vector3(1f, .10f, -.05f), 1.04f),
                ("traseira", new Vector3(0f, .84f, -.04f), new Vector3(-.79f, .23f, -.62f), 1.03f),
            };
            const int largura = 1024, altura = 768;
            var anterior = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(largura, altura, 24, RenderTextureFormat.ARGB32);
            var cpu = new Texture2D(largura, altura, TextureFormat.RGB24, false);
            try
            {
                cameraCaptura.aspect = (float)largura / altura;
                cameraCaptura.targetTexture = rt;
                Transform chassi = moto.leanPivot;
                foreach (var vista in vistas)
                {
                    Vector3 alvo = chassi.TransformPoint(vista.alvo);
                    Vector3 rumo = chassi.TransformDirection(vista.rumo.normalized);
                    cameraCaptura.transform.SetPositionAndRotation(alvo + rumo * 3.4f,
                        Quaternion.LookRotation(-rumo, Vector3.up));
                    cameraCaptura.orthographicSize = vista.distancia;
                    if (GraphicsSettings.currentRenderPipeline == null)
                    {
                        cameraCaptura.Render();
                    }
                    else
                    {
                        var pedido = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                        if (!RenderPipeline.SupportsRenderRequest(cameraCaptura, pedido))
                            throw new InvalidOperationException("O pipeline gráfico não aceita a captura isolada de câmera.");
                        RenderPipeline.SubmitRenderRequest(cameraCaptura, pedido);
                    }
                    RenderTexture.active = rt;
                    cpu.ReadPixels(new Rect(0, 0, largura, altura), 0, 0, false);
                    cpu.Apply(false);
                    File.WriteAllBytes(Path.Combine(saida, $"{tipo}_{estado}_{vista.nome}.png"), cpu.EncodeToPNG());
                }
            }
            finally
            {
                cameraCaptura.targetTexture = null;
                RenderTexture.active = anterior;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(cpu);
            }
        }

        static void Call(object objeto, string metodo, params object[] args) => objeto.GetType().GetMethod(metodo, Privado).Invoke(objeto, args);

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            try
            {
                if (saida != null) File.WriteAllText(Path.Combine(saida, "log.csv"), log.ToString());
            }
            catch (IOException ex)
            {
                Debug.LogException(ex);
                codigo = 1;
            }
            EditorApplication.Exit(codigo);
        }
    }
}
