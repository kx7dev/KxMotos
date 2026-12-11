using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Compara o retarget com a animação original do Mixamo, osso a osso. Cada FBX de Art/Locomocao é importado de novo como
    /// Generic numa pasta temporária da cópia de QA (curvas cruas, sem retarget) e tocado ao lado do clipe Humanoid no Avatar do
    /// Rider. A malha dos dois é a mesma (MotocaLoko, 7410 vértices, mesma pose de descanso), então a rotação da PELE em relação
    /// ao descanso (R · R0⁻¹) tem de ser igual nos dois: a diferença é o erro do retarget.
    /// </summary>
    static class KxOriginaisMixamo
    {
        public const string PastaTmp = "Assets/KxMotos/_OriginaisMixamoTmp";
        const string Arte = "Assets/KxMotos/Art/Locomocao";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        /// <summary>Osso do Mixamo, osso do MotocaLoko, osso seguinte no Mixamo (direção do membro; null = só rotação total).</summary>
        public static readonly (string mix, string cc, string ponta)[] Pares = CriarPares();

        static (string, string, string)[] CriarPares()
        {
            var l = new List<(string, string, string)>
            {
                ("Hips", "CC_Base_Hip", "Spine"), ("Spine2", "CC_Base_Spine02", "Neck"), ("Head", "CC_Base_Head", "HeadTop_End"),
            };
            foreach (var (m, c) in new[] { ("Left", "L"), ("Right", "R") })
            {
                l.Add((m + "UpLeg", "CC_Base_" + c + "_Thigh", m + "Leg"));
                l.Add((m + "Leg", "CC_Base_" + c + "_Calf", m + "Foot"));
                l.Add((m + "Foot", "CC_Base_" + c + "_Foot", m + "ToeBase"));
                l.Add((m + "ToeBase", "CC_Base_" + c + "_ToeBase", m + "Toe_End"));
                l.Add((m + "Arm", "CC_Base_" + c + "_Upperarm", m + "ForeArm"));
                l.Add((m + "ForeArm", "CC_Base_" + c + "_Forearm", m + "Hand"));
                l.Add((m + "Hand", "CC_Base_" + c + "_Hand", m + "HandMiddle1"));
            }
            return l.ToArray();
        }

        /// <summary>Antes do Play (só na cópia de QA): importa os originais como Generic.</summary>
        public static void Preparar()
        {
            Directory.CreateDirectory(PastaTmp);
            bool novo = false;
            foreach (string f in Directory.GetFiles(Arte, "*.fbx"))
            {
                string d = PastaTmp + "/" + Path.GetFileName(f);
                if (File.Exists(d) && File.GetLastWriteTimeUtc(d) >= File.GetLastWriteTimeUtc(f)) continue;
                File.Copy(f, d, true); File.SetLastWriteTimeUtc(d, File.GetLastWriteTimeUtc(f)); novo = true;
            }
            if (novo) AssetDatabase.Refresh();
            foreach (string f in Directory.GetFiles(PastaTmp, "*.fbx"))
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
                if (imp.animationType == ModelImporterAnimationType.Generic && imp.animationCompression == ModelImporterAnimationCompression.Off) continue;
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                imp.animationCompression = ModelImporterAnimationCompression.Off;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.isReadable = true;
                imp.SaveAndReimport();
            }
        }

        static Dictionary<string, Quaternion> descanso;
        static Dictionary<string, Vector3> descansoPos;

        /// <summary>Pose de descanso da pele no Mixamo (bindposes de um FBX com malha), no espaço da raiz.</summary>
        static void CarregarDescanso()
        {
            if (descanso != null) return;
            descanso = new Dictionary<string, Quaternion>(); descansoPos = new Dictionary<string, Vector3>();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(PastaTmp + "/IdleVariant.fbx");
            var s = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < s.bones.Length; i++)
            {
                Matrix4x4 m = s.transform.localToWorldMatrix * s.sharedMesh.bindposes[i].inverse;
                string n = s.bones[i].name.Replace("mixamorig:", "");
                descanso[n] = m.rotation; descansoPos[n] = m.GetColumn(3);
            }
            foreach (var (mix, _, ponta) in Pares)
                if (!descansoPos.ContainsKey(ponta))
                {
                    // ponta sem pele: filho do osso, na posição local do arquivo
                    var t = go.GetComponentsInChildren<Transform>(true).First(x => x.name == "mixamorig:" + ponta);
                    descansoPos[ponta] = descansoPos[mix] + descanso[mix] * t.localPosition;
                }
        }

        public sealed class Original
        {
            public GameObject go; public AnimationClip clip; public Dictionary<string, Transform> t; public float inicio, duracao, fase; public bool laco;
            public void Amostrar(float u)
            {
                float x = laco ? Mathf.Repeat(u + fase, 1f) : Mathf.Clamp01(u);
                clip.SampleAnimation(go, inicio + x * duracao);
            }
            /// <summary>Rotação da pele do osso em relação ao descanso, no espaço da raiz do clipe.</summary>
            public Quaternion Pele(string mix) => t[mix].rotation * Quaternion.Inverse(descanso[mix]);
            public Vector3 Pos(string mix) => t[mix].position;
        }

        public static Vector3 DirecaoDescanso(string mix, string ponta) => (descansoPos[ponta] - descansoPos[mix]).normalized;

        public static Original Carregar(string arquivo)
        {
            CarregarDescanso();
            string p = PastaTmp + "/" + arquivo + ".fbx";
            var pre = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (pre == null) return null;
            var o = new Original { go = Object.Instantiate(pre) };
            o.go.name = "Original " + arquivo;
            o.go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var r in o.go.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var a in o.go.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
            o.clip = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
            o.t = new Dictionary<string, Transform>();
            foreach (var x in o.go.GetComponentsInChildren<Transform>(true)) o.t[x.name.Replace("mixamorig:", "")] = x;
            var imp = (ModelImporter)AssetImporter.GetAtPath(Arte + "/" + arquivo + ".fbx");
            var c0 = imp.clipAnimations[0];
            o.inicio = c0.firstFrame / 30f; o.duracao = (c0.lastFrame - c0.firstFrame) / 30f; o.laco = c0.loopTime; o.fase = c0.cycleOffset;
            return o;
        }

        static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        /// <summary>Erro de cada clipe no Avatar do Rider. Devolve o texto e grava retarget.csv.</summary>
        public static string Comparar(Transform modeloRider, Avatar avatar, string saida, List<string> problemas)
        {
            CarregarDescanso();
            var r = new StringBuilder();
            var csv = new StringBuilder("clipe;u;osso;direcao;rolamento;total" + Environment.NewLine);
            var prefab = Resources.Load<GameObject>(MotoImportadaPG2.Pasta + "MotocaLoko");
            var alvo = Object.Instantiate(prefab);
            alvo.name = modeloRider.name;
            alvo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            alvo.transform.localScale = Vector3.one;
            var ossos = new Dictionary<string, Transform>();
            foreach (var t in alvo.GetComponentsInChildren<Transform>(true)) ossos[t.name] = t;
            var repouso = ossos.ToDictionary(k => k.Key, k => k.Value.rotation);
            var an = alvo.GetComponent<Animator>(); if (an == null) an = alvo.AddComponent<Animator>();
            an.avatar = avatar; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind();
            var torcoes = TorcaoMembro.Criar(n => ossos.TryGetValue(n, out var x) ? x : null, Vector3.right);
            // pele de verdade (auxiliares) contra o rolamento do osso original, e o quanto o original dobra fora do plano
            var pele = new Dictionary<string, List<float>>();
            void Pele(string nome, float v) { if (!pele.TryGetValue(nome, out var l)) pele[nome] = l = new List<float>(); l.Add(v); }
            float piorPerna = 0f, piorPe = 0f; string piorNome = "";
            r.AppendLine("RETARGET x ORIGINAL (graus; média / máximo no clipe) — direção do membro, e rolamento em torno dele");
            foreach (string arq in Directory.GetFiles(Arte, "*.fbx").Select(Path.GetFileNameWithoutExtension))
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(Arte + "/" + arq + ".fbx");
                if (arq == "Vault" || arq == "Climb" || imp.clipAnimations.Length == 0) continue;
                var clipe = AssetDatabase.LoadAllAssetsAtPath(Arte + "/" + arq + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
                var o = Carregar(arq);
                var g = PlayableGraph.Create("retarget " + arq);
                g.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var cp = AnimationClipPlayable.Create(g, clipe);
                cp.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(g, "s", an).SetSourcePlayable(cp);
                g.Play();
                var soma = new Dictionary<string, (float d, float dm, float w, float wm, float yaw, float yawM)>();
                const int N = 24;
                // giro mais rápido (graus por 1/60 s) no original e no jogo: diz se um osso ligeiro é da animação ou defeito
                var rapido = new Dictionary<string, (Quaternion o, Quaternion a, float mo, float ma)>();
                for (int i = 0; i <= (int)(clipe.length * 60f); i++)
                {
                    float u = Mathf.Min(.9999f, i / (clipe.length * 60f));
                    cp.SetTime(u * clipe.length); g.Evaluate(0f); o.Amostrar(u);
                    foreach (string mix in new[] { "LeftToeBase", "RightToeBase", "LeftFoot", "RightFoot", "LeftHand", "RightHand" })
                    {
                        string cc = Pares.First(p => p.mix == mix).cc;
                        Quaternion qo = o.t[mix].rotation, qa = ossos[cc].rotation;
                        if (rapido.TryGetValue(mix, out var v)) rapido[mix] = (qo, qa, Mathf.Max(v.mo, Quaternion.Angle(v.o, qo)), Mathf.Max(v.ma, Quaternion.Angle(v.a, qa)));
                        else rapido[mix] = (qo, qa, 0f, 0f);
                    }
                }
                for (int i = 0; i < N; i++)
                {
                    float u = (i + .5f) / N;
                    // o cycleOffset já está dentro do clipe Humanoid (o tempo 0 é o contato do pé esquerdo)
                    cp.SetTime(u * clipe.length); g.Evaluate(0f);
                    o.Amostrar(u);
                    Quaternion desvira = Quaternion.identity;
                    if (arq.StartsWith("Turn", StringComparison.Ordinal))
                    {
                        // giro: a raiz do clipe Humanoid é extraída; compara com o quadril alinhado
                        Vector3 a = ossos["CC_Base_R_Thigh"].position - ossos["CC_Base_L_Thigh"].position, b = o.Pos("RightUpLeg") - o.Pos("LeftUpLeg");
                        desvira = Quaternion.Euler(0f, Yaw(b) - Yaw(a), 0f);
                    }
                    foreach (var tm in torcoes) tm.Aplicar(1f);
                    foreach (var (lm, lc) in new[] { ("Left", "L"), ("Right", "R") })
                        foreach (var (a, b, c, ca, cb) in new[] { ("UpLeg", "Leg", "Foot", "Thigh", "Calf"), ("Arm", "ForeArm", "Hand", "Upperarm", "Forearm") })
                        {
                            Vector3 da = DirecaoDescanso(lm + a, lm + b), db = DirecaoDescanso(lm + b, lm + c);
                            Vector3 eixo = a == "UpLeg" ? Vector3.right : Vector3.Cross(da, db);
                            Vector3 va = o.Pos(lm + b) - o.Pos(lm + a), vb = o.Pos(lm + c) - o.Pos(lm + b);
                            float dobra = Vector3.Angle(va, vb);
                            if (dobra > 32f)
                            {
                                Vector3 normal = Vector3.Cross(va, vb);
                                Pele(a + " original fora do plano", Vector3.Angle(Vector3.ProjectOnPlane(o.Pele(lm + a) * eixo, va), normal));
                                Pele(b + " original fora do plano", Vector3.Angle(Vector3.ProjectOnPlane(o.Pele(lm + b) * eixo, vb), normal));
                            }
                            float Rol(string mix, string cc, Vector3 d)
                            {
                                Quaternion x = o.Pele(mix), y = desvira * ossos[cc].rotation * Quaternion.Inverse(repouso[cc]);
                                return Quaternion.Angle(Quaternion.identity, Quaternion.FromToRotation(y * d, x * d) * y * Quaternion.Inverse(x));
                            }
                            string q = "CC_Base_" + lc + "_";
                            foreach (string s in new[] { "", "Twist01", "Twist02" })
                            {
                                Pele(ca + s + " x original", Rol(lm + a, q + ca + s, da));
                                Pele(cb + s + " x original", Rol(lm + b, q + cb + s, db));
                            }
                        }
                    foreach (var (mix, cc, ponta) in Pares)
                    {
                        Quaternion qo = o.Pele(mix), qa = desvira * ossos[cc].rotation * Quaternion.Inverse(repouso[cc]);
                        Vector3 d = DirecaoDescanso(mix, ponta);
                        float dir = Vector3.Angle(qo * d, qa * d);
                        // rolamento: o que sobra depois de alinhar a direção
                        Quaternion resto = Quaternion.FromToRotation(qa * d, qo * d) * qa * Quaternion.Inverse(qo);
                        float rol = Quaternion.Angle(Quaternion.identity, resto);
                        float yaw = 0f;
                        if (mix.EndsWith("Foot", StringComparison.Ordinal))
                        {
                            Vector3 a = Vector3.ProjectOnPlane(qo * Vector3.forward, Vector3.up), b = Vector3.ProjectOnPlane(qa * Vector3.forward, Vector3.up);
                            if (a.magnitude > .35f && b.magnitude > .35f) yaw = Vector3.SignedAngle(a, b, Vector3.up);
                        }
                        soma.TryGetValue(mix, out var s);
                        soma[mix] = (s.d + dir / N, Mathf.Max(s.dm, dir), s.w + rol / N, Mathf.Max(s.wm, rol), s.yaw + yaw / N, Mathf.Abs(yaw) > Mathf.Abs(s.yawM) ? yaw : s.yawM);
                        csv.AppendLine(string.Format(inv, "{0};{1:F3};{2};{3:F2};{4:F2};{5:F2}", arq, u, mix, dir, rol, Quaternion.Angle(qo, qa)));
                    }
                }
                string T(string n) => string.Format(inv, "{0} dir {1:F0}/{2:F0} rol {3:F0}/{4:F0}", n, soma[n].d, soma[n].dm, soma[n].w, soma[n].wm);
                r.AppendLine($"{arq,-13} {T("Hips")} | {T("LeftUpLeg")} | {T("LeftLeg")} | {T("LeftFoot")} | {T("LeftToeBase")}"
                    + string.Format(inv, " | bico E {0:F0}/{1:F0} D {2:F0}/{3:F0}", soma["LeftFoot"].yaw, soma["LeftFoot"].yawM, soma["RightFoot"].yaw, soma["RightFoot"].yawM));
                r.AppendLine($"{"",-13} {T("Spine2")} | {T("RightUpLeg")} | {T("RightLeg")} | {T("RightFoot")} | {T("RightToeBase")}");
                r.AppendLine($"{"",-13} {T("Head")} | {T("LeftArm")} | {T("LeftForeArm")} | {T("LeftHand")} | {T("RightArm")} | {T("RightForeArm")} | {T("RightHand")}");
                r.AppendLine($"{"",-13} giro mais rápido por quadro, original/jogo: " + string.Join(" ", rapido.Select(k => string.Format(inv, "{0} {1:F0}/{2:F0}", k.Key, k.Value.mo, k.Value.ma))));
                foreach (string n in new[] { "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg" })
                    if (soma[n].dm > piorPerna) { piorPerna = soma[n].dm; piorNome = arq + "/" + n; }
                foreach (string n in new[] { "LeftFoot", "RightFoot" }) piorPe = Mathf.Max(piorPe, Mathf.Max(soma[n].dm, soma[n].wm));
                g.Destroy();
                Object.DestroyImmediate(o.go);
            }
            Object.DestroyImmediate(alvo);
            r.AppendLine("rolamento (graus: mediana / 95% / máximo)");
            foreach (var k in pele)
            {
                var v = k.Value.OrderBy(x => x).ToList();
                r.AppendLine(string.Format(inv, "  {0,-34} {1:F1} / {2:F1} / {3:F1}", k.Key, v[v.Count / 2], v[(int)(v.Count * .95f)], v[v.Count - 1]));
            }
            r.AppendLine(string.Format(inv, "pior direção de coxa/canela {0:F1}° ({1}); pior pé {2:F1}°", piorPerna, piorNome, piorPe));
            if (piorPerna > 8f) problemas.Add(string.Format(inv, "retarget: coxa/canela até {0:F1}° fora do original ({1})", piorPerna, piorNome));
            if (piorPe > 12f) problemas.Add(string.Format(inv, "retarget: pé até {0:F1}° fora do original", piorPe));
            File.WriteAllText(Path.Combine(saida, "retarget.csv"), csv.ToString());
            return r.ToString();
        }
    }
}
