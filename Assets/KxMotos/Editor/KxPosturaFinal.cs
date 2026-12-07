using System;
using System.Collections.Generic;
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
    /// Ensaio da postura do piloto nas 9 motos: para cada estado (parado, rodando, aceleração, frenagem, esterço
    /// total, grau, salto, pouso, suspensão comprimida e peça de oficina trocada) mede, no referencial do chassi,
    /// o contato dos glúteos contra o banco medido, ângulos do tronco/coxa/joelho/cotovelo, folga joelho–moto,
    /// pé–pedaleira, pulso–manopla, dedos–manete e penetrações da pele na moto (&gt;1 cm), e fotografa com a câmera
    /// do jogo. Rode SEM -nographics, numa cópia de QA:
    /// Unity -batchmode -projectPath &lt;copia_QA&gt; -executeMethod KxMotos.EditorTools.KxPosturaFinal.Batch
    ///       -kxSaida &lt;pasta&gt; [-kxMotoPostura 0,5,8] [-kxSemFotos]
    /// A moto fica cinemática (como no KxTesteErgonomia); a mola inercial do piloto recebe velocidades
    /// sintéticas de cada manobra, então aceleração, freada e pouso produzem a resposta dinâmica do corpo.
    /// </summary>
    [InitializeOnLoad]
    public static class KxPosturaFinal
    {
        const string Chave = "kx.teste.postura.final";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string[] todosEstados = { "parado", "rodando", "aceleracao", "frenagem", "esterco_esq", "esterco_dir",
            "grau", "salto", "pouso", "suspensao", "manetes", "oficina" };
        static readonly string[] args = Environment.GetCommandLineArgs();
        static readonly string[] estados = LerEstados();
        static readonly bool semFotos = Array.IndexOf(args, "-kxSemFotos") >= 0;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static readonly StringBuilder csv = new StringBuilder();
        static readonly StringBuilder pen = new StringBuilder();
        static int[] motos;
        static int indiceMoto = -1, estado, quadro, ultimoQuadro = -1;
        static MotoController moto;
        static MotoMontagem montagem;
        static Rider piloto;
        static string saida, pecaTrocada = "";
        static Camera cam;

        static KxPosturaFinal()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = false;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static string[] LerEstados()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-kxEstadosPostura");
            return i >= 0 && i + 1 < a.Length ? a[i + 1].Split(',') : todosEstados;
        }

        static int[] LerMotos()
        {
            int i = Array.IndexOf(args, "-kxMotoPostura");
            if (i >= 0 && i + 1 < args.Length) return args[i + 1].Split(',').Select(int.Parse).ToArray();
            return Enumerable.Range(0, Mathf.Min(9, KxGame.MotoNomes.Length)).ToArray();
        }

        static int Quadros(string nome) => nome switch { "pouso" => 38, "suspensao" => 36, "oficina" => 30, _ => 45 };

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null) return;
                if (saida == null)
                {
                    int d = Array.IndexOf(args, "-kxSaida");
                    saida = Path.GetFullPath(d >= 0 && d + 1 < args.Length ? args[d + 1] : "Logs/PosturaFinal");
                    Directory.CreateDirectory(saida);
                    Time.captureFramerate = 60;
                    motos = LerMotos();
                    csv.AppendLine("moto;nome;estado;categoria;gluteo_z;banco_frente_z;bolso_z;rampa_z;gluteo_atras_borda_cm;gluteo_frente_rampa_cm;"
                        + "folga_gluteo_mm;residuo_assento_mm;tronco_deg;tronco_alvo;coxa_E_deg;coxa_D_deg;joelho_flex_E;joelho_flex_D;"
                        + "cotovelo_flex_E;cotovelo_flex_D;joelho_moto_E_mm;joelho_moto_D_mm;pe_pedaleira_E_mm;pe_pedaleira_D_mm;"
                        + "sola_alvo_E_mm;sola_alvo_D_mm;pulso_E_mm;pulso_D_mm;dedos_manete_E_mm;dedos_manete_D_mm;penetracoes_1cm;peca;"
                        + "contorno_folga_mm;contorno_x;contorno_y;contorno_z;quadril_y;quadril_z;joelho_y;joelho_z;tornozelo_y;tornozelo_z;"
                        + "ombro_x;ombro_y;ombro_z;manopla_x;manopla_y;manopla_z;braco_m;joelho_x_E;joelho_x_D;moto_meia_largura_E;moto_meia_largura_D");
                    pen.AppendLine("moto;estado;regiao;peca;vertices;prof_max_mm;x;y;z");
                }
                if (moto == null) { ProximaMoto(); return; }
                string nome = estados[estado];
                if (quadro == 0) Iniciar(nome);
                Configurar(nome, quadro);
                Molejo(nome, quadro);
                Call(piloto, "LateUpdate");
                if (++quadro < Quadros(nome)) return;
                Medir(nome);
                if (!semFotos) Fotografar(nome);
                estado++;
                quadro = 0;
                if (estado >= estados.Length) { montagem.CancelarPrevia(); moto = null; }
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
            AplicarAjustesFicha(tipo);
            Call(KxGame.Instance, "MontarMoto", tipo);
            moto = KxGame.Instance.LocalMoto;
            piloto = Rider.Instance;
            if (moto == null || piloto == null) throw new InvalidOperationException($"Moto ou piloto ausente no índice {tipo}.");
            montagem = moto.GetComponent<MotoMontagem>();
            if (montagem == null || montagem.Tipo != tipo) throw new InvalidOperationException($"A carga não montou a moto {tipo}.");
            piloto.ForceRide();
            piloto.enabled = false;
            moto.enabled = false;
            moto.input.enabled = false;
            moto.GetComponent<Rigidbody>().isKinematic = true;
            moto.ResetTo(Vector3.up * .035f, Quaternion.identity);
            moto.SetParked(false);
            montagem.RestaurarTudo();
            estado = quadro = 0;
            pecaTrocada = "";
            if (indiceMoto == 0) MedirCorpo();
            {
                var gR = Osso("gripR").position; var gL = Osso("gripL").position;
                foreach (var r in moto.leanPivot.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !r.transform.IsChildOf(piloto.transform) && (r.bounds.size.magnitude < .12f)
                        && (r.bounds.SqrDistance(gR) < .01f || r.bounds.SqrDistance(gL) < .01f))
                        Debug.Log($"PosturaPerto {tipo}: {r.name} malha {(r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? r.GetType().Name)} tam {r.bounds.size.magnitude:F3}");
            }
            if (tipo == 1 && moto.steerPivot != null)
                Debug.Log("PosturaCG renderers direção: " + string.Join(", ", moto.steerPivot.GetComponentsInChildren<Renderer>(true).Select(r => r.name)));
        }

        /// <summary>Proporções do rig já escalado, na pose de descanso (bind), no referencial do chassi.</summary>
        static void MedirCorpo()
        {
            var bones = (System.Collections.IList)typeof(Rider).GetField("bones", Privado).GetValue(piloto);
            var rest = (List<Quaternion>)typeof(Rider).GetField("rest", Privado).GetValue(piloto);
            var restPos = (List<Vector3>)typeof(Rider).GetField("restPos", Privado).GetValue(piloto);
            var model = Osso("model");
            var rot0 = model.localRotation;
            model.localRotation = (Quaternion)typeof(Rider).GetField("modelLocal0", Privado).GetValue(piloto);
            for (int i = 0; i < bones.Count; i++) { var b = (Transform)bones[i]; b.localRotation = rest[i]; b.localPosition = restPos[i]; }
            var up = moto.leanPivot.up;
            float topo = float.MinValue, sola = float.MaxValue;
            var tmp = new Mesh();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || skin.sharedMesh == null) continue;
                skin.BakeMesh(tmp, false);
                var m = KxTestePilotoVivo.MatrizPeleNaCena(skin, tmp);
                foreach (var v in tmp.vertices) { float h = Vector3.Dot(m.MultiplyPoint3x4(v), up); topo = Mathf.Max(topo, h); sola = Mathf.Min(sola, h); }
            }
            Object.Destroy(tmp);
            float D(string a, string b) => Vector3.Distance(Osso(a).position, Osso(b).position);
            float H(string a) => Vector3.Dot(Osso(a).position, up) - sola;
            var linhas = new (string, float)[]
            {
                ("estatura_m", topo - sola), ("escala_model", model.lossyScale.x),
                ("ombro_pulso_E", D("upL", "loL") + D("loL", "handL")), ("braco_E", D("upL", "loL")),
                ("antebraco_E", D("loL", "handL")), ("coxa_E", D("thighL", "calfL")), ("canela_E", D("calfL", "footL")),
                ("altura_ombro", H("upL")), ("altura_quadril", H("thighL")), ("altura_cabeca_osso", H("head")),
                ("altura_bola_pe", H("ballL")), ("largura_ombros", D("upL", "upR")),
            };
            string txt = string.Join(System.Environment.NewLine, linhas.Select(l => l.Item1 + ";" + l.Item2.ToString("F3", inv)));
            File.WriteAllText(Path.Combine(saida, "corpo.csv"), txt);
            Debug.Log("PosturaCorpo: " + txt);
            model.localRotation = rot0;
        }

        /// <summary>Calibração: -kxFicha "5:recuoGluteos=0.16;troncoAlvo=40|6:troncoAlvo=30" muda a ficha só neste ensaio.</summary>
        static void AplicarAjustesFicha(int tipo)
        {
            int i = Array.IndexOf(args, "-kxFicha");
            var ficha = ErgonomiaFichas.De(tipo);
            if (i < 0 || i + 1 >= args.Length || ficha == null) return;
            foreach (var bloco in args[i + 1].Split('|'))
            {
                var partes = bloco.Split(':');
                if (partes.Length != 2 || int.Parse(partes[0]) != tipo) continue;
                foreach (var par in partes[1].Split(';'))
                {
                    var kv = par.Split('=');
                    typeof(FichaErgonomica).GetField(kv[0]).SetValue(ficha, float.Parse(kv[1], inv));
                    Debug.Log($"PosturaFinal: ficha {tipo} {kv[0]} = {kv[1]}");
                }
            }
        }

        static void Iniciar(string nome)
        {
            if (nome != "oficina") return;
            montagem.CancelarPrevia();
            foreach (var tipoSlot in new[] { MotoSlot.Escape, MotoSlot.Rabeta, MotoSlot.Frente, MotoSlot.Bolha })
            {
                var slot = montagem.Encontrar(tipoSlot);
                if (slot == null) continue;
                var v = slot.variantes.FirstOrDefault(x => x.id != "original" && montagem.Compativel(slot, x.id));
                if (v == null) continue;
                montagem.Prever(slot, v.id);
                pecaTrocada = $"{tipoSlot}/{v.id}";
                break;
            }
        }

        static void Configurar(string nome, int q)
        {
            float wh = 0f, lean = 0f, steer = 0f, speed = 11f, freio = 0f, tras = 0f, throttle = .25f, arfagem = 0f;
            bool chao = true;
            switch (nome)
            {
                case "parado": speed = 0f; throttle = 0f; break;
                case "aceleracao": throttle = 1f; speed = 14f; break;
                case "frenagem": freio = 1f; tras = .7f; throttle = 0f; speed = 15f; break;
                case "esterco_esq": steer = -1f; speed = 1.5f; throttle = .1f; break;
                case "esterco_dir": steer = 1f; speed = 1.5f; throttle = .1f; break;
                case "grau": wh = 62f; throttle = .45f; speed = 9f; break;
                case "salto": wh = 8f; chao = false; throttle = .3f; speed = 12f; break;
                case "pouso": chao = q >= 30; wh = chao ? 2f : 8f; arfagem = chao ? -20f : 0f; speed = 12f; break;
                case "suspensao": speed = 10f; break;
                case "manetes": freio = 1f; tras = 1f; throttle = 0f; speed = 4f; break;
            }
            Set(moto, "grounded", chao);
            Set(moto, "wheelie", wh);
            Set(moto, "wheelieVel", arfagem * Mathf.Deg2Rad);
            Set(moto, "lean", lean);
            Set(moto, "steer", steer);
            Set(moto, "forwardSpeed", speed);
            Set(moto, "throttle", throttle);
            Set(moto, "brake", freio);
            Set(moto, "rearBrake", tras);
            Set(moto, "shiftTimer", 0f);
            Set(moto, "sentidoCambio", (sbyte)0);
            Set(moto, "reverseTimer", 0f);
            if (nome == "manetes") Set(moto, "clutch", 1f);
            moto.leanPivot.localRotation = Quaternion.Euler(-wh, 0f, -lean);
            if (moto.steerPivot != null)
                moto.steerPivot.localRotation = Quaternion.AngleAxis(steer * moto.batenteDirecao, moto.steerAxis);
            var campo = typeof(Rider).GetField("state", Privado);
            campo.SetValue(piloto, Enum.Parse(campo.FieldType, "Riding"));
        }

        /// <summary>Velocidades sintéticas para a mola inercial do piloto (MolejoPG2), no mundo.</summary>
        static void Molejo(string nome, int q)
        {
            float t = q / 60f;
            Vector3 v = Vector3.forward * 11f;
            bool chao = true;
            switch (nome)
            {
                case "parado": v = Vector3.zero; break;
                case "aceleracao": v = Vector3.forward * (8f + 6f * t); break;
                case "frenagem": v = Vector3.forward * Mathf.Max(0f, 22f - 9f * t); break;
                case "esterco_esq": case "esterco_dir": v = Vector3.forward * 1.5f; break;
                case "grau": v = Vector3.forward * 9f; break;
                case "salto": chao = false; v = new Vector3(0f, 2f - 9.8f * t, 12f); break;
                case "pouso": chao = q >= 30; v = chao ? Vector3.forward * 12f : new Vector3(0f, -9.8f * t, 12f); break;
                case "suspensao": v = q < 30 ? new Vector3(0f, -2.5f, 10f) : Vector3.forward * 10f; break;
            }
            var molejo = typeof(Rider).GetField("molejo", Privado).GetValue(piloto);
            molejo.GetType().GetMethod("Amostrar").Invoke(molejo, new object[] { v, Quaternion.identity, chao, Vector3.up, 1f / 60f });
        }

        // ------------------------------------------------------------------ medidas
        static Transform Osso(string campo) => (Transform)typeof(Rider).GetField(campo, Privado).GetValue(piloto);
        static Vector3 C(Vector3 mundo) => moto.leanPivot.InverseTransformPoint(mundo);

        static float Flexao(string a, string b, string c, string lado)
        {
            var meio = Osso(b + lado).position;
            return 180f - Vector3.Angle(Osso(a + lado).position - meio, Osso(c + lado).position - meio);
        }

        static string F(float v, string fmt = "F1") => float.IsFinite(v) ? v.ToString(fmt, inv) : "NaN";

        static void Medir(string nome)
        {
            int tipo = motos[indiceMoto];
            var ficha = ErgonomiaFichas.De(tipo);
            var banco = ErgonomiaFichas.Banco(tipo);
            bool temGluteo = piloto.CentroGluteosEditor(out var gluteo, out float folga);
            float residuo = (float)typeof(Rider).GetMethod("AssentoNoBanco", Privado).Invoke(piloto, new object[] { 0f }) * 1000f;
            // tronco: quadril até a base do pescoço, no plano de simetria do chassi, a partir do "para cima" do chassi
            Vector3 tr = C(Osso("neck").position) - C(Osso("pelvis").position);
            float tronco = Mathf.Atan2(tr.z, tr.y) * Mathf.Rad2Deg;
            float Coxa(string lado)
            {
                Vector3 d = C(Osso("calf" + lado).position) - C(Osso("thigh" + lado).position);
                return Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            }
            var ergonomia = moto.GetComponent<MotoErgonomia>();
            float PePedaleira(bool direita)
            {
                if (!piloto.ApoioSolaMontadaEditor(direita, out var sola, out _)) return float.NaN;
                var peg = ergonomia.Ponto(direita ? TipoContatoErgonomico.PePilotoDireito : TipoContatoErgonomico.PePilotoEsquerdo);
                return Vector3.Distance(C(sola), C(peg)) * 1000f;
            }
            float SolaAlvo(bool direita)
            {
                if (!piloto.ApoioSolaMontadaEditor(direita, out var sola, out var apoio)) return float.NaN;
                return Vector3.Distance(sola, apoio) * 1000f;
            }
            float Pulso(string lado) => Vector3.Distance(Osso("hand" + lado).position,
                (Vector3)typeof(Rider).GetField("alvoPulso" + lado, Privado).GetValue(piloto)) * 1000f;
            float Dedos(bool direita)
            {
                var linha = piloto.LinhaManeteEditor(direita);
                if (linha == null || linha.Length < 2 || linha[0] == linha[1]) return float.NaN;
                var dedos = (List<Transform[]>)typeof(Rider).GetField(direita ? "fingersR" : "fingersL", Privado).GetValue(piloto);
                float menor = float.PositiveInfinity;
                for (int f = 0; f < 2 && f < dedos.Count; f++)   // indicador e médio
                {
                    // polpa da ponta: a falange distal tem ~2,2 cm além da junta _03
                    var j3 = dedos[f][2].position; var j2 = dedos[f][1].position;
                    var ponta = j3 + (j3 - j2).normalized * .016f;
                    for (int i = 0; i + 1 < linha.Length; i++)
                        menor = Mathf.Min(menor, DistSegmento(ponta, linha[i], linha[i + 1]));
                }
                return menor * 1000f;
            }
            var malha = new MalhaMoto(moto, piloto);
            var pele = PeleNoChassi();
            float joelhoE = malha.FolgaRegiao(pele, C(Osso("calfL").position), .075f);
            float joelhoD = malha.FolgaRegiao(pele, C(Osso("calfR").position), .075f);
            var penetracoes = malha.Penetracoes(pele, .01f);
            int totalPen = 0;
            foreach (var p in penetracoes)
            {
                totalPen += p.n;
                pen.AppendLine(FormattableString.Invariant(
                    $"{tipo};{nome};{p.regiao};{p.peca};{p.n};{p.prof * 1000f:F1};{p.centro.x:F3};{p.centro.y:F3};{p.centro.z:F3}"));
            }
            csv.AppendLine(string.Join(";", new[]
            {
                tipo.ToString(), ficha?.nome ?? "?", nome, ficha?.categoria.ToString() ?? "?",
                temGluteo ? F(gluteo.z, "F3") : "NaN", F(banco.zFrente, "F3"), F(banco.zBolso, "F3"), F(banco.zRampa, "F3"),
                temGluteo ? F((banco.zFrente - gluteo.z) * 100f) : "NaN", temGluteo ? F((gluteo.z - banco.zRampa) * 100f) : "NaN",
                F(folga * 1000f), F(residuo), F(tronco), F(ficha?.troncoAlvo ?? float.NaN),
                F(Coxa("L")), F(Coxa("R")), F(Flexao("thigh", "calf", "foot", "L")), F(Flexao("thigh", "calf", "foot", "R")),
                F(Flexao("up", "lo", "hand", "L")), F(Flexao("up", "lo", "hand", "R")),
                F(joelhoE * 1000f), F(joelhoD * 1000f), F(PePedaleira(false)), F(PePedaleira(true)),
                F(SolaAlvo(false)), F(SolaAlvo(true)), F(Pulso("L")), F(Pulso("R")), F(Dedos(false)), F(Dedos(true)),
                totalPen.ToString(), nome == "oficina" ? pecaTrocada : "",
                Extras(), F(C(Osso("calfL").position).x, "F3"), F(C(Osso("calfR").position).x, "F3"),
                F(malha.MeiaLargura(C(Osso("calfL").position)), "F3"), F(malha.MeiaLargura(C(Osso("calfR").position)), "F3")
            }));
            Debug.Log($"PosturaFinal: {tipo}/{nome} gluteo_z {gluteo.z:F3} tronco {tronco:F1} coxa {Coxa("L"):F1}/{Coxa("R"):F1} penetracoes {totalPen}");
        }

        static string Extras()
        {
            piloto.AmostraCriticaEditor(2, out var contorno, out float folgaContorno);
            Vector3 q = C(Osso("thighL").position), j = C(Osso("calfL").position), t = C(Osso("footL").position);
            Vector3 o = C(Osso("upL").position), m = C(Osso("gripL").position);
            float braco = Vector3.Distance(Osso("upL").position, Osso("loL").position) + Vector3.Distance(Osso("loL").position, Osso("handL").position);
            return string.Join(";", new[] { F(folgaContorno * 1000f), F(contorno.x, "F3"), F(contorno.y, "F3"), F(contorno.z, "F3"),
                F(q.y, "F3"), F(q.z, "F3"), F(j.y, "F3"), F(j.z, "F3"), F(t.y, "F3"), F(t.z, "F3"),
                F(o.x, "F3"), F(o.y, "F3"), F(o.z, "F3"), F(m.x, "F3"), F(m.y, "F3"), F(m.z, "F3"), F(braco, "F3") });
        }

        static float DistSegmento(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>Pele do piloto avaliada, no chassi, com normal e região do corpo de cada vértice.</summary>
        sealed class Pele { public Vector3[] v, n; public string[] regiao; }

        static string Regiao(string osso)
        {
            if (osso.EndsWith("_Pelvis") || osso.EndsWith("_Hip")) return "quadril";
            if (System.Text.RegularExpressions.Regex.IsMatch(osso, "_(Thigh|Calf|KneeShare)")) return "perna";
            if (System.Text.RegularExpressions.Regex.IsMatch(osso, @"_(Foot|ToeBase|\w+Toe\d)")) return "tenis";
            if (System.Text.RegularExpressions.Regex.IsMatch(osso, @"_(Thumb|Index|Mid|Ring|Pinky)\d$")) return "dedos";
            if (System.Text.RegularExpressions.Regex.IsMatch(osso, "_(Hand|Forearm)")) return "mao_antebraco";
            return "tronco_cabeca";
        }

        static Pele PeleNoChassi()
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var rs = new List<string>();
            var model = Osso("model");
            var tmp = new Mesh();
            try
            {
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled || skin.sharedMesh == null) continue;
                    skin.BakeMesh(tmp, false);
                    var m = moto.leanPivot.worldToLocalMatrix * KxTestePilotoVivo.MatrizPeleNaCena(skin, tmp);
                    var verts = tmp.vertices; var norms = tmp.normals;
                    var pesos = skin.sharedMesh.boneWeights; var ossos = skin.bones;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        vs.Add(m.MultiplyPoint3x4(verts[i]));
                        ns.Add(i < norms.Length ? m.MultiplyVector(norms[i]).normalized : Vector3.zero);
                        var w = i < pesos.Length ? pesos[i] : default;
                        var b = w.boneIndex0 < ossos.Length && ossos[w.boneIndex0] != null ? ossos[w.boneIndex0].name : "";
                        rs.Add(Regiao(b));
                    }
                }
            }
            finally { Object.Destroy(tmp); }
            return new Pele { v = vs.ToArray(), n = ns.ToArray(), regiao = rs.ToArray() };
        }

        /// <summary>Triângulos da moto no chassi, numa grade de 5 cm, para folgas e penetrações da pele.</summary>
        sealed class MalhaMoto
        {
            const float Celula = .05f;
            readonly List<Vector3> a = new List<Vector3>(), b = new List<Vector3>(), c = new List<Vector3>(), nt = new List<Vector3>();
            readonly List<string> peca = new List<string>();
            readonly Dictionary<long, List<int>> grade = new Dictionary<long, List<int>>();

            static long Chave(int x, int y, int z) => ((long)(x + 4096) << 42) | ((long)(y + 4096) << 21) | (long)(z + 4096);

            public MalhaMoto(MotoController m, Rider r)
            {
                var limite = new Bounds(new Vector3(0f, .8f, 0f), new Vector3(1.4f, 1.8f, 2.0f));
                foreach (var rend in m.leanPivot.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!rend.enabled || rend.forceRenderingOff || rend.transform.IsChildOf(r.transform)) continue;
                    if (!rend.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    var lod = rend.GetComponentInParent<LODGroup>();
                    if (lod != null && Array.IndexOf(lod.GetLODs()[0].renderers, rend) < 0) continue;
                    var mat = m.leanPivot.worldToLocalMatrix * rend.transform.localToWorldMatrix;
                    bool espelhada = mat.determinant < 0f;
                    var verts = mf.sharedMesh.vertices;
                    var p = new Vector3[verts.Length];
                    for (int i = 0; i < verts.Length; i++) p[i] = mat.MultiplyPoint3x4(verts[i]);
                    var mesh = mf.sharedMesh;
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                        var tris = mesh.GetTriangles(sub);
                        for (int i = 0; i < tris.Length; i += 3)
                        {
                            Vector3 pa = p[tris[i]], pb = p[tris[i + 1]], pc = p[tris[i + 2]];
                            var caixa = new Bounds(pa, Vector3.zero); caixa.Encapsulate(pb); caixa.Encapsulate(pc);
                            if (!caixa.Intersects(limite)) continue;
                            Vector3 n = Vector3.Cross(pb - pa, pc - pa);
                            if (n.sqrMagnitude < 1e-14f) continue;
                            n = (espelhada ? -n : n).normalized;
                            int id = a.Count;
                            a.Add(pa); b.Add(pb); c.Add(pc); nt.Add(n); peca.Add(rend.name);
                            Vector3Int lo = Celula3(caixa.min), hi = Celula3(caixa.max);
                            if ((hi - lo).sqrMagnitude > 400) continue;   // triângulos enormes (chão, sombras) ficam fora
                            for (int x = lo.x; x <= hi.x; x++)
                                for (int y = lo.y; y <= hi.y; y++)
                                    for (int z = lo.z; z <= hi.z; z++)
                                    {
                                        long k = Chave(x, y, z);
                                        if (!grade.TryGetValue(k, out var lista)) grade[k] = lista = new List<int>();
                                        lista.Add(id);
                                    }
                        }
                    }
                }
            }

            static Vector3Int Celula3(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / Celula), Mathf.FloorToInt(p.y / Celula), Mathf.FloorToInt(p.z / Celula));

            /// <summary>Triângulo mais próximo dentro de 1 célula; distância assinada pela normal do triângulo.</summary>
            public bool MaisProximo(Vector3 p, out int tri, out float dist, out float sinal)
            {
                tri = -1; dist = float.PositiveInfinity; sinal = 1f;
                var cel = Celula3(p);
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                        {
                            if (!grade.TryGetValue(Chave(cel.x + x, cel.y + y, cel.z + z), out var lista)) continue;
                            foreach (int i in lista)
                            {
                                Vector3 q = PontoTriangulo(p, a[i], b[i], c[i]);
                                float d = (p - q).sqrMagnitude;
                                if (d < dist) { dist = d; tri = i; sinal = Vector3.Dot(p - q, nt[i]) >= 0f ? 1f : -1f; }
                            }
                        }
                dist = Mathf.Sqrt(dist);
                return tri >= 0;
            }

            /// <summary>Meia-largura (|x| máx.) da moto na altura/posição do joelho, do lado dele, por dentro do joelho.</summary>
            public float MeiaLargura(Vector3 joelho)
            {
                float lado = Mathf.Sign(joelho.x), melhor = 0f;
                for (int i = 0; i < a.Count; i++)
                    foreach (var p in new[] { a[i], b[i], c[i] })
                    {
                        if (Mathf.Abs(p.y - joelho.y) > .04f || Mathf.Abs(p.z - joelho.z) > .06f) continue;
                        if (p.x * lado <= 0f || p.x * lado >= Mathf.Abs(joelho.x)) continue;
                        melhor = Mathf.Max(melhor, p.x * lado);
                    }
                return melhor;
            }

            /// <summary>Menor folga (m) entre a pele num raio do joelho e a moto; negativa se a pele entrou.</summary>
            public float FolgaRegiao(Pele pele, Vector3 centro, float raio)
            {
                float menor = float.PositiveInfinity;
                for (int i = 0; i < pele.v.Length; i++)
                {
                    if ((pele.v[i] - centro).sqrMagnitude > raio * raio) continue;
                    if (!MaisProximo(pele.v[i], out int t, out float d, out float s)) continue;
                    bool dentro = s < 0f && Vector3.Dot(pele.n[i], nt[t]) < 0f;
                    menor = Mathf.Min(menor, dentro ? -d : d);
                }
                return menor;
            }

            public List<(string regiao, string peca, int n, float prof, Vector3 centro)> Penetracoes(Pele pele, float limite)
            {
                var grupos = new Dictionary<(string, string), (int n, float prof, Vector3 soma)>();
                for (int i = 0; i < pele.v.Length; i++)
                {
                    if (!MaisProximo(pele.v[i], out int t, out float d, out float s)) continue;
                    if (s >= 0f || d < limite || d > Celula || Vector3.Dot(pele.n[i], nt[t]) > -.2f) continue;
                    var k = (pele.regiao[i], peca[t]);
                    grupos.TryGetValue(k, out var g);
                    grupos[k] = (g.n + 1, Mathf.Max(g.prof, d), g.soma + pele.v[i]);
                }
                return grupos.Select(g => (g.Key.Item1, g.Key.Item2, g.Value.n, g.Value.prof, g.Value.soma / g.Value.n))
                    .Where(g => g.n >= 3).ToList();
            }

            static Vector3 PontoTriangulo(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 ab = b - a, ac = c - a, ap = p - a;
                float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
                if (d1 <= 0f && d2 <= 0f) return a;
                Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
                if (d3 >= 0f && d4 <= d3) return b;
                float vc = d1 * d4 - d3 * d2;
                if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
                Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
                if (d6 >= 0f && d5 <= d6) return c;
                float vb = d5 * d2 - d1 * d6;
                if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
                float va = d3 * d6 - d5 * d4;
                if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6));
                float den = 1f / (va + vb + vc);
                return a + ab * (vb * den) + ac * (vc * den);
            }
        }

        // ------------------------------------------------------------------ fotos
        static void Fotografar(string nome)
        {
            int tipo = motos[indiceMoto];
            if (cam == null)
            {
                cam = new GameObject("Câmera da postura").AddComponent<Camera>();
                if (Camera.main != null) cam.CopyFrom(Camera.main);
                cam.enabled = false;
                cam.nearClipPlane = .03f;
                cam.farClipPlane = 200f;
                cam.allowMSAA = true;
            }
            var ch = moto.leanPivot;
            piloto.CentroGluteosEditor(out var gl, out _);
            Vector3 pegL = ch.InverseTransformPoint(moto.GetComponent<MotoErgonomia>().Ponto(TipoContatoErgonomico.PePilotoEsquerdo));
            Vector3 pegR = ch.InverseTransformPoint(moto.GetComponent<MotoErgonomia>().Ponto(TipoContatoErgonomico.PePilotoDireito));
            Vector3 grip = ch.InverseTransformPoint((Osso("gripL").position + Osso("gripR").position) * .5f);
            // (nome, alvo no chassi, direção da câmera a partir do alvo, tamanho ortográfico ou 0 = perspectiva do jogo)
            var vistas = new List<(string n, Vector3 alvo, Vector3 rumo, float tam, Vector3 cima)>
            {
                ("jogo", new Vector3(0f, .95f, .05f), new Vector3(-.50f, .36f, -.79f), 0f, Vector3.up),
                ("lado", new Vector3(0f, .80f, .0f), new Vector3(-1f, .02f, 0f), .95f, Vector3.up),
            };
            if (nome == "parado" || nome == "rodando" || nome == "grau")
            {
                vistas.Add(("tres_quartos", new Vector3(0f, .85f, .05f), new Vector3(-.75f, .25f, .62f), .95f, Vector3.up));
                vistas.Add(("frente", new Vector3(0f, .85f, .0f), new Vector3(0f, .05f, 1f), .9f, Vector3.up));
                vistas.Add(("cima", new Vector3(0f, .9f, .0f), new Vector3(0f, 1f, -.02f), .95f, Vector3.forward));
                vistas.Add(("close_quadril", gl + new Vector3(0f, .07f, .06f), new Vector3(-1f, 0f, 0f), .26f, Vector3.up));
                vistas.Add(("close_maos", grip + new Vector3(0f, .02f, -.04f), new Vector3(-.15f, .75f, -.65f), .36f, Vector3.up));
                vistas.Add(("close_pe_esq", pegL + new Vector3(0f, .10f, .05f), new Vector3(-1f, .15f, 0f), .24f, Vector3.up));
                vistas.Add(("close_pe_dir", pegR + new Vector3(0f, .10f, .05f), new Vector3(1f, .15f, 0f), .24f, Vector3.up));
            }
            if (nome == "frenagem" || nome == "aceleracao" || nome == "manetes")
            {
                Vector3 gE = ch.InverseTransformPoint(Osso("gripL").position), gD = ch.InverseTransformPoint(Osso("gripR").position);
                vistas.Add(("close_mao_esq", gE + new Vector3(0f, .02f, -.02f), new Vector3(-.55f, .55f, .2f), .13f, Vector3.up));
                vistas.Add(("close_mao_dir", gD + new Vector3(0f, .02f, -.02f), new Vector3(.55f, .55f, .2f), .13f, Vector3.up));
                vistas.Add(("close_pe_esq", pegL + new Vector3(0f, .10f, .05f), new Vector3(-1f, .15f, 0f), .24f, Vector3.up));
                vistas.Add(("close_pe_dir", pegR + new Vector3(0f, .10f, .05f), new Vector3(1f, .15f, 0f), .24f, Vector3.up));
            }
            const int largura = 960, altura = 720;
            var anterior = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(largura, altura, 24, RenderTextureFormat.ARGB32);
            var cpu = new Texture2D(largura, altura, TextureFormat.RGB24, false);
            string pasta = Path.Combine(saida, "fotos");
            Directory.CreateDirectory(pasta);
            try
            {
                cam.aspect = (float)largura / altura;
                cam.targetTexture = rt;
                foreach (var v in vistas)
                {
                    Vector3 alvo = ch.TransformPoint(v.alvo);
                    Vector3 rumo = ch.TransformDirection(v.rumo.normalized);
                    Vector3 cima = ch.TransformDirection(v.cima);
                    if (v.tam > 0f)
                    {
                        cam.orthographic = true;
                        cam.orthographicSize = v.tam;
                        cam.transform.SetPositionAndRotation(alvo + rumo * 4f, Quaternion.LookRotation(-rumo, cima));
                    }
                    else
                    {
                        cam.orthographic = false;
                        cam.fieldOfView = 42f;
                        cam.transform.SetPositionAndRotation(alvo + rumo * 3.1f, Quaternion.LookRotation(-rumo, cima));
                    }
                    if (GraphicsSettings.currentRenderPipeline == null) cam.Render();
                    else
                    {
                        var pedido = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                        if (!RenderPipeline.SupportsRenderRequest(cam, pedido))
                            throw new InvalidOperationException("O pipeline não aceita a captura isolada de câmera.");
                        RenderPipeline.SubmitRenderRequest(cam, pedido);
                    }
                    RenderTexture.active = rt;
                    cpu.ReadPixels(new Rect(0, 0, largura, altura), 0, 0, false);
                    cpu.Apply(false);
                    File.WriteAllBytes(Path.Combine(pasta, $"{tipo}_{nome}_{v.n}.png"), cpu.EncodeToPNG());
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = anterior;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(cpu);
            }
        }

        static void Set(object objeto, string campo, object valor) => objeto.GetType().GetField(campo, Privado).SetValue(objeto, valor);
        static void Call(object objeto, string metodo, params object[] a) => objeto.GetType().GetMethod(metodo, Privado).Invoke(objeto, a);

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            try
            {
                if (saida != null)
                {
                    File.WriteAllText(Path.Combine(saida, "postura.csv"), csv.ToString(), new UTF8Encoding(false));
                    File.WriteAllText(Path.Combine(saida, "penetracoes.csv"), pen.ToString(), new UTF8Encoding(false));
                }
            }
            catch (IOException ex) { Debug.LogException(ex); codigo = 1; }
            EditorApplication.Exit(codigo);
        }
    }
}
