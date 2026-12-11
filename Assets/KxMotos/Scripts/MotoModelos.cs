using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Ficha de uma moto feita a partir de um modelo .glb (Sketchfab): quais peças são rodas, quais viram
    /// com o guidão, onde fica a coluna de direção e os pontos que o jogo usa (banco, pedaleiras, manoplas,
    /// escapamento, rabeta). As medidas foram tiradas do próprio modelo e estão no espaço do LeanPivot,
    /// em metros, com a moto já montada: X para a direita, Y para cima, Z para a frente, chão em Y = 0.
    /// </summary>
    public sealed class MotoSpec
    {
        public string Nome, Pasta;
        public float Escala = 1f;                       // tamanho real (o arquivo pode vir maior ou menor)
        public string RodaFrente, RodaTras, Pneu;       // grupos das rodas e o material do pneu (para medir)
        public string[] GiraFrente = new string[0], GiraTras = new string[0]; // ossos que giram junto com a roda
        public Vector3 EixoFrente, EixoTras;            // onde os eixos devem ficar (conferência)
        public string[] Direcao = new string[0];        // peças que viram com o guidão
        public Vector3 ColunaEm, ColunaEixo;            // coluna de direção: um ponto dela e a direção (para cima e para trás)
        public string[] Esconder = new string[0];
        public Vector3 Quadril, Pe, PontaPedaleira, Manopla, PontaGuidao, LateralMotor, Alca, Rabeta, Escape, EscapeDir;
        public Vector3 ManoplaEsq,EixoManoplaEsq;
        public Vector3[] SaidasEscape=new Vector3[0],EixosEscape=new Vector3[0];
        // Garupa (passageiro): banco de trás, pedaleira traseira (ponto do tornozelo) e onde ela segura.
        // Zero = o jogo deriva do piloto desta moto. Medidas no espaço do LeanPivot, como as do piloto.
        public Vector3 QuadrilGarupa, PeGarupa, AlcaGarupa;
        public string[] Pintura = new string[0], Farol = new string[0], Lanterna = new string[0], Pisca = new string[0], Escurecer = new string[0];
        public string[] FarolPecas=new string[0],LanternaPecas=new string[0],PiscaPecas=new string[0];
        public Vector3 EixoManopla;                     // eixo da manopla direita (para fora), medido no modelo (Blender)
        public Vector3 MaoManete = new Vector3(0.01f, 0.07f, 0.025f);   // mão para dentro; manete à frente e abaixo do eixo
        public MaosFicha Maos;                          // manoplas e manetes medidos na malha (KxBlender/kx_piloto.py)
        public string CorFabrica;                       // nome da cor no menu (Hud.Cores)
        // Balança traseira, medida no Blender (ArtSources/KxBlender/kx_balanca.py): peças que oscilam
        // com o braço (padrões "nome", "prefixo*", "prefixo*sufixo") e o pivô relativo ao cubo, em
        // raios do pneu (0, cima, frente). OssoBalanca: o pivô é a posição desse osso.
        public string[] Balanca = new string[0];
        public Vector3 PivoBalanca = new Vector3(0f, 0.3f, 1.8f);
        public string OssoBalanca;
    }

    /// <summary>Motos novas (PCX, CB500X, Twister 300, S1000 RR) e o encaixe delas no jogo.</summary>
    public static class MotoModelos
    {
        public static readonly MotoSpec[] Fichas =
        {
            new MotoSpec
            {
                Nome = "Honda PCX", Pasta = "MotoPCX", Escala = 1f,
                RodaFrente = "Dianteira_46", RodaTras = "Traseira_97", Pneu = "borracha.001",
                GiraFrente = new string[0], GiraTras = new string[0],
                EixoFrente = new Vector3(0f, 0.256f, 0.644f), EixoTras = new Vector3(0f, 0.256f, -0.644f),
                Direcao = new[]
                {
                    "ACC_F125_GripsHeater.007_1", "BASE_ADV350_HandleBar.005_4", "BASE_ADV350_HandleBar.006_5",
                    "BASE_F125_HandleBars.012_8", "BASE_F125_HandleBars.013_9", "BASE_F125_HandleBars.014_10",
                    "STD_F125_BrakeLever.003_90", "STD_F125_ClutchLever.003_91", "STD_F125_GripEnds.003_92", "Plane.085_79",
                    "Circle.027_20", "Cylinder.017_38", "Freio_FT.002_47",
                    "Cube.029_22", "Cube.030_23", "Capsula.006_13", "Cylinder.022_41", "Cylinder.013_37"
                    // fora da direção: "Plane.074_68", "Cube.049_29", "Plane.093_87" = botão da ignição (Smart Key)
                    // e moldura dele, presos no painel interno (Plane.077_71); viravam atravessando o painel
                },
                ColunaEm = new Vector3(0f, 0.679f, 0.402f), ColunaEixo = new Vector3(0f, 0.884f, -0.467f),
                Esconder = new string[0],
                Quadril = new Vector3(0f, 0.875f, -0.28f), Pe = new Vector3(0.185f, 0.25f, 0.12f), PontaPedaleira = new Vector3(0.197f, 0.14f, 0.2f),
                Manopla = new Vector3(0.255f, 1f, 0.135f), PontaGuidao = new Vector3(0.33f, 1f, 0.13f), LateralMotor = new Vector3(0.23f, 0.45f, -0.5f),
                Alca = new Vector3(0.15f, 0.77f, -0.7f), Rabeta = new Vector3(0f, 0.31f, -1f),
                QuadrilGarupa = new Vector3(0f, 0.90f, -0.60f), PeGarupa = new Vector3(0.22f, 0.33f, -0.33f), AlcaGarupa = new Vector3(0.15f, 0.80f, -0.68f),
                Escape = new Vector3(0.161f, 0.401f, -0.907f), EscapeDir = new Vector3(0f, 0.46f, -0.888f),
                Pintura = new[] { "Body" }, Farol = new[] { "FarolPCX" }, Lanterna = new[] { "LanternaPCX" }, Pisca = new[] { "PiscaAlertaPCX" }, Escurecer = new string[0],
                CorFabrica = "Azul Marinho", EixoManopla = new Vector3(0.910f, -0.214f, -0.356f), MaoManete = new Vector3(0.01f, 0.06f, 0.03f),
                Maos = MaosFicha.PCX,
                // scooter: o conjunto motor/CVT/escape/filtro é a balança (pivota no suporte do motor)
                Balanca = new[] { "BASE_F125_Engine.006_6", "BASE_F125_Engine.007_7", "caixa de ar.002_12", "Cube.048_28", "Cylinder.018_39",
                                  "Plane.079_73", "Plane.075_69", "Plane.076_70", "Circle.023_16", "Circle.025_18", "Circle.026_19",
                                  "Plane.080_74", "Plane.081_75", "Plane.082_76", "Plane.083_77", "Plane.084_78" },
                PivoBalanca = new Vector3(0f, -0.116f, 2.134f),
            },
            new MotoSpec
            {
                Nome = "Honda CB500X", Pasta = "MotoCB500X", Escala = 1f,
                RodaFrente = "Dianteira003_13", RodaTras = "Traseira003_150", Pneu = "HondaTire4_M",
                GiraFrente = new string[0], GiraTras = new string[0],
                EixoFrente = new Vector3(0f, 0.33f, 0.714f), EixoTras = new Vector3(0f, 0.313f, -0.731f),
                Direcao = new[] { "canela_14", "bengala_65", "BASE_CB500X_Handlebar_60", "protetor_mao_106" },
                ColunaEm = new Vector3(0f, 0.882f, 0.404f), ColunaEixo = new Vector3(0f, 0.893f, -0.45f),
                Esconder = new string[0],
                Quadril = new Vector3(0f, 0.975f, -0.36f), Pe = new Vector3(0.23f, 0.345f, -0.28f), PontaPedaleira = new Vector3(0.284f, 0.31f, -0.283f),
                Manopla = new Vector3(0.32f, 1.135f, 0.166f), PontaGuidao = new Vector3(0.435f, 1.15f, 0.27f), LateralMotor = new Vector3(0.26f, 0.85f, 0.3f),
                Alca = new Vector3(0.155f, 0.884f, -0.751f), Rabeta = new Vector3(0f, 0.568f, -1.12f),
                QuadrilGarupa = new Vector3(0f, 1.00f, -0.64f), PeGarupa = new Vector3(0.235f, 0.47f, -0.45f), AlcaGarupa = new Vector3(0.155f, 0.90f, -0.70f),
                Escape = new Vector3(0.2367f, 0.4768f, -0.7826f), EscapeDir = new Vector3(0.139f, 0.404f, -0.904f),
                Pintura = new[] { "azul" }, Farol = new[] { "material_62", "Chrome_M" }, Lanterna = new[] { "Lanterna" }, Pisca = new[] { "PiscaAlerta", "PiscaAlerta_0" }, Escurecer = new string[0],
                CorFabrica = "Azul Honda", EixoManopla = new Vector3(0.939f, -0.018f, -0.343f), MaoManete = new Vector3(0.01f, 0.08f, 0.03f),
                Maos = MaosFicha.CB500X,
                Balanca = new[] { "balan*_26" }, PivoBalanca = new Vector3(0f, 0.352f, 1.755f),
            },
            new MotoSpec
            {
                Nome = "Honda Twister 300", Pasta = "MotoTwister", Escala = 1.1f,
                RodaFrente = "Dianteira_217", RodaTras = "Traseira_299", Pneu = "pneu_borracha",
                GiraFrente = new string[0], GiraTras = new string[0],
                EixoFrente = new Vector3(0f, 0.29f, 0.708f), EixoTras = new Vector3(0f, 0.314f, -0.684f),
                Direcao = new[]
                {
                    "cb_modelo_gta194_5", "cb_modelo_gta198_8", "cb_modelo_gta219_21", "cb_modelo_gta220_22",
                    "cb_modelo_gta232_34", "cb_modelo_gta233_35", "cb_modelo_gta234_36", "cb_modelo_gta235_39",
                    "cb_modelo_gta239_40", "cb_modelo_gta240_41", "cb_modelo_gta241_42", "cb_modelo_gta242_43",
                    "cb_modelo_gta243_44", "cb_modelo_gta244_45", "cb_modelo_gta245_46", "cb_modelo_gta246_47",
                    "cb_modelo_gta247_48", "cb_modelo_gta248_49", "cb_modelo_gta249_50", "cb_modelo_gta250_51",
                    "cb_modelo_gta251_52", "cb_modelo_gta252_53", "cb_modelo_gta253_54", "cb_modelo_gta254_55",
                    "cb_modelo_gta255_56", "cb_modelo_gta256_57", "cb_modelo_gta257_58", "cb_modelo_gta258_59",
                    "cb_modelo_gta259_60", "cb_modelo_gta260_61", "cb_modelo_gta261_62", "cb_modelo_gta262_63",
                    "cb_modelo_gta263_64", "cb_modelo_gta264_65", "cb_modelo_gta265_66", "cb_modelo_gta266_67",
                    "cb_modelo_gta267_68", "cb_modelo_gta268_69", "cb_modelo_gta269_70", "cb_modelo_gta270_71",
                    "cb_modelo_gta271_72", "cb_modelo_gta274_73", "cb_modelo_gta275_74", "cb_modelo_gta276_75",
                    "cb_modelo_gta277_76", "cb_modelo_gta289_88", "cb_modelo_gta290_89", "cb_modelo_gta324_123",
                    "cb_modelo_gta327_126", "cb_modelo_gta328_129", "cb_modelo_gta329_130", "cb_modelo_gta330_133",
                    "cb_modelo_gta331_134", "cb_modelo_gta332_135", "cb_modelo_gta333_136", "cb_modelo_gta334_137",
                    "cb_modelo_gta335_138", "cb_modelo_gta336_139", "cb_modelo_gta349_158", "cb_modelo_gta353_171",
                    "cb_modelo_gta355_182", "cb2_gta005_196", "painel002_230", "painel003_231", "Plane019_238", "Plane042_248",
                    "Plane045_255", "Plane046_256", "Plane047_257", "retrovisores002_267", "cb_modelo_gta237_291"
                },
                ColunaEm = new Vector3(0f, 0.814f, 0.461f), ColunaEixo = new Vector3(0f, 0.907f, -0.421f),
                Esconder = new string[0],
                Quadril = new Vector3(0f, 0.915f, -0.27f), Pe = new Vector3(0.215f, 0.29f, -0.175f), PontaPedaleira = new Vector3(0.257f, 0.276f, -0.179f),
                Manopla = new Vector3(0.33f, 1.011f, 0.285f), PontaGuidao = new Vector3(0.41f, 1.015f, 0.255f), LateralMotor = new Vector3(0.2f, 0.45f, 0f),
                Alca = new Vector3(0.12f, 0.875f, -0.71f), Rabeta = new Vector3(0f, 0.481f, -1.028f),
                QuadrilGarupa = new Vector3(0f, 0.95f, -0.56f), PeGarupa = new Vector3(0.21f, 0.41f, -0.37f), AlcaGarupa = new Vector3(0.14f, 0.90f, -0.64f),
                Escape = new Vector3(0.2203f, 0.4243f, -0.5649f), EscapeDir = new Vector3(0.1f, 0.469f, -0.878f),
                Pintura = new[] { "cor_moto.002_Vermelha" }, Farol = new[] { "FarolCB" }, Lanterna = new[] { "LanternaCB" }, Pisca = new[] { "PiscaAlertaCB" }, Escurecer = new string[0],
                CorFabrica = "Vermelho", EixoManopla = new Vector3(0.911f, 0.003f, -0.412f), MaoManete = new Vector3(0.01f, 0.085f, 0.02f),
                Maos = MaosFicha.Twister,
                Balanca = new[] { "cb_modelo_gta196_290", "cb_modelo_gta347_292" }, PivoBalanca = new Vector3(0f, 0.19f, 1.61f),
            },
            new MotoSpec
            {
                Nome = "BMW S1000 RR", Pasta = "MotoBMW", Escala = 0.872f,
                RodaFrente = "wheel_lf.child_78", RodaTras = "wheel_lr.child_79", Pneu = "bmw_m1krr_tyres",
                GiraFrente = new[] { "wheel_lf_23" }, GiraTras = new[] { "wheel_lr_29" },
                EixoFrente = new Vector3(0f, 0.29f, 0.73f), EixoTras = new Vector3(0f, 0.308f, -0.712f),
                Direcao = new[] { "handlebars_21", "forks_u_25" },
                ColunaEm = new Vector3(0f, 0.799f, 0.506f), ColunaEixo = new Vector3(0f, 0.915f, -0.403f),
                Esconder = new[] { "1_46", "2_47", "3_48", "4_49", "5_50", "6_51", "8_52", "9_53" },
                Quadril = new Vector3(0f, 0.945f, -0.3f), Pe = new Vector3(0.235f, 0.37f, -0.28f), PontaPedaleira = new Vector3(0.284f, 0.352f, -0.305f),
                Manopla = new Vector3(0.29f, 0.847f, 0.383f), PontaGuidao = new Vector3(0.37f, 0.85f, 0.37f), LateralMotor = new Vector3(0.3f, 0.55f, 0.3f),
                Alca = new Vector3(0.1f, 0.95f, -0.7f), Rabeta = new Vector3(0f, 0.93f, -0.85f),
                QuadrilGarupa = new Vector3(0f, 1.02f, -0.52f), PeGarupa = new Vector3(0.22f, 0.56f, -0.42f), AlcaGarupa = new Vector3(0.14f, 0.93f, -0.42f),
                Escape = new Vector3(0.2407f, 0.6028f, -0.7777f), EscapeDir = new Vector3(0.189f, 0.398f, -0.898f),
                Pintura = new[] { "vehicle_generic_smallspecmap_PRIMARY" }, Farol = new[] { "vehicle_generic_smallspecmap.024", "vehicle_generic_smallspecmap.025" }, Lanterna = new[] { "rgbab60000ff" }, Pisca = new string[0], Escurecer = new[] { "vehicle_generic_smallspecmap_SECONDARY", "bmw_m1krr_livery_PRIMARY" },
                CorFabrica = "Vermelho", EixoManopla = new Vector3(0.811f, -0.377f, -0.447f), MaoManete = new Vector3(-0.005f, 0.08f, 0.03f),
                Maos = MaosFicha.S1000RR,
                Balanca = new[] { "swingarm_30" }, OssoBalanca = "swingarm_30",
            },
            MotoNovas.Brutale, MotoNovas.Africa, MotoNovas.Ducati, MotoCG160.Ficha,
        };

        // ------------------------------------------------------------------ medidas
        static Mesh MeshOf(Renderer r) =>
            r is SkinnedMeshRenderer s ? s.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);

        static bool HasMaterial(Renderer r, string part)
        {
            foreach (var m in r.sharedMaterials)
                if (m != null && m.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Pneus de um grupo de roda (as peças com o material do pneu).</summary>
        static List<Renderer> Tires(Transform group, string tireMat,Transform modelo)
        {
            var list = new List<Renderer>();
            if (group == null) return list;
            foreach (var r in group.GetComponentsInChildren<Renderer>(true))
                if (MeshOf(r) != null && HasMaterial(r, tireMat)) list.Add(r);
            // Alguns rigs conservam os renderers no nó raiz; a associação à
            // roda existe nos pesos dos ossos, não na hierarquia do renderer.
            if(list.Count==0&&modelo!=null)
                foreach(var sk in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(sk.sharedMesh==null||!HasMaterial(sk,tireMat))continue;
                    var bones=sk.bones;var pertence=new bool[bones.Length];for(int i=0;i<bones.Length;i++)pertence[i]=bones[i]!=null&&bones[i].IsChildOf(group);
                    var pesos=sk.sharedMesh.boneWeights;float soma=0f;float W(int i,float w)=>i>=0&&i<pertence.Length&&pertence[i]?w:0f;
                    foreach(var p in pesos)soma+=W(p.boneIndex0,p.weight0)+W(p.boneIndex1,p.weight1)+W(p.boneIndex2,p.weight2)+W(p.boneIndex3,p.weight3);
                    if(pesos.Length>0&&soma>pesos.Length*.5f)list.Add(sk);
                }
            return list;
        }

        /// <summary>Centro (espaço do pivot), raio e meia-largura do pneu. Pneu é um disco: o centro da caixa é exato.</summary>
        static void Tire(List<Renderer> parts, Transform pivot, out Vector3 center, out float radius, out float halfWidth)
        {
            center = Vector3.zero; radius = 0f; halfWidth = 0.05f;
            foreach (var r in parts)
            {
                if(r is SkinnedMeshRenderer skin)
                {
                    var vertices=MotoPecasSlots.PoseSkin(skin);var mat=pivot.worldToLocalMatrix*r.transform.localToWorldMatrix;Vector3 min=Vector3.one*float.MaxValue,max=Vector3.one*float.MinValue;
                    foreach(var v in vertices){var p=mat.MultiplyPoint3x4(v);min=Vector3.Min(min,p);max=Vector3.Max(max,p);}var e=(max-min)*.5f;float raio=Mathf.Max(e.y,e.z);
                    if(raio>radius){radius=raio;halfWidth=e.x;center=(min+max)*.5f;}continue;
                }
                var b = MeshOf(r).bounds;
                Matrix4x4 M = pivot.worldToLocalMatrix * r.transform.localToWorldMatrix;
                float ex = M.MultiplyVector(new Vector3(b.extents.x, 0f, 0f)).magnitude;
                float ey = M.MultiplyVector(new Vector3(0f, b.extents.y, 0f)).magnitude;
                float ez = M.MultiplyVector(new Vector3(0f, 0f, b.extents.z)).magnitude;
                float rad = Mathf.Max(ex, Mathf.Max(ey, ez));
                if (rad <= radius) continue;           // mais de uma peça: vale a maior (o pneu)
                radius = rad;
                halfWidth = Mathf.Min(ex, Mathf.Min(ey, ez));
                center = M.MultiplyPoint3x4(b.center);
            }
        }

        // ------------------------------------------------------------------ montagem
        /// <summary>Monta a moto no LeanPivot. Devolve os eixos das rodas, ou null se o modelo não for o esperado
        /// (aí o KxGame usa o encaixe genérico).</summary>
        public static Transform[] Fit(GameObject inst, MotoSpec s, Transform pivot, MotoController moto,
                                      ref Vector3 exhaustPos, ref Vector3 exhaustDir, bool local)
        {
            var byName = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                if (!byName.ContainsKey(t.name)) byName.Add(t.name, t);
            Transform Find(string n) => n != null && byName.TryGetValue(n, out var t) ? t : null;

            Transform frontGroup = Find(s.RodaFrente), rearGroup = Find(s.RodaTras);
            var front = Tires(frontGroup, s.Pneu,inst.transform);
            var rear = Tires(rearGroup, s.Pneu,inst.transform);
            if (front.Count == 0 || rear.Count == 0)
            {
                Debug.LogWarning("[KxMotos] " + s.Nome + ": rodas não encontradas no modelo (" + front.Count + "/" + rear.Count +
                                 "). Usando o encaixe genérico.");
                return null;
            }
            int missing = 0;
            foreach (var n in s.Direcao) if (Find(n) == null) missing++;
            if (missing > 0) Debug.LogWarning("[KxMotos] " + s.Nome + ": " + missing + " peça(s) da direção não encontrada(s).");

            // a partir daqui o modelo é mexido
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) { a.enabled = false; Object.Destroy(a); }
            foreach (var a in inst.GetComponentsInChildren<Animation>(true)) { a.enabled = false; Object.Destroy(a); }
            foreach (var n in s.Esconder) { var t = Find(n); if (t != null) t.gameObject.SetActive(false); }
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            // materiais antes de separar as peças (guidão e rodas saem de dentro do modelo)
            MotoVisual.ApplyModelMaterials(inst, s, local);

            // a raiz (Sketchfab_model) já traz a rotação que deixa o modelo em pé: ela fica, só a posição zera
            inst.transform.localPosition = Vector3.zero;

            // 1) de frente para +Z e apoiada nos dois pneus (a linha do chão passa embaixo deles)
            Tire(front, pivot, out Vector3 fc, out float rf, out _);
            Tire(rear, pivot, out Vector3 rc, out float rr, out _);
            Vector3 up = Vector3.up;
            Vector3 fwd = (fc - up * rf) - (rc - up * rr);
            if (fwd.sqrMagnitude > 1e-6f)
                inst.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fwd, up)) * inst.transform.localRotation;

            // 2) tamanho real
            inst.transform.localScale *= s.Escala;

            // 3) os dois pneus no chão, a moto centrada no pivot
            Tire(front, pivot, out fc, out rf, out float hw);
            Tire(rear, pivot, out rc, out rr, out _);
            Vector3 shift = new Vector3(-(fc.x + rc.x) * 0.5f, -Mathf.Min(fc.y - rf, rc.y - rr), -((fc.z + rf) + (rc.z - rr)) * 0.5f);
            inst.transform.localPosition += shift;
            fc += shift; rc += shift;
            if ((fc - s.EixoFrente).magnitude > 0.05f || (rc - s.EixoTras).magnitude > 0.05f)
                Debug.LogWarning("[KxMotos] " + s.Nome + ": eixos em " + fc.ToString("F3") + " / " + rc.ToString("F3") +
                                 ", esperado " + s.EixoFrente.ToString("F3") + " / " + s.EixoTras.ToString("F3") + ".");

            moto.frontContactZ = fc.z;
            moto.rearContactZ = rc.z;
            moto.wheelbase = fc.z - rc.z;
            moto.wheelRadius = Mathf.Clamp(rr, 0.25f, 0.4f);
            moto.tireCrown = Mathf.Clamp(hw, 0.04f, 0.1f);

            // 4) roda de trás: eixo no centro, girando com as peças da roda
            var rearAxle = new GameObject("Eixo_wheel_lr").transform;
            rearAxle.SetPositionAndRotation(pivot.TransformPoint(rc), pivot.rotation);
            rearAxle.SetParent(inst.transform, true);
            rearGroup.SetParent(rearAxle, true);
            foreach (var n in s.GiraTras) { var t = Find(n); if (t != null) t.SetParent(rearAxle, true); }

            // 5) direção: garfo, guidão, painel/farol (quando vão no garfo) e a roda da frente giram na coluna
            var steer = new GameObject("Direcao").transform;
            steer.SetParent(pivot, false);
            steer.localPosition = s.ColunaEm;
            steer.localRotation = Quaternion.identity;

            var frontAxle = new GameObject("Eixo_wheel_lf").transform;
            frontAxle.SetPositionAndRotation(pivot.TransformPoint(fc), pivot.rotation);
            frontAxle.SetParent(steer, true);
            frontGroup.SetParent(frontAxle, true);
            foreach (var n in s.GiraFrente) { var t = Find(n); if (t != null) t.SetParent(frontAxle, true); }
            foreach (var n in s.Direcao)
            {
                var t = Find(n);
                if (t == null || t.IsChildOf(frontAxle) || t.IsChildOf(rearAxle)) continue;
                t.SetParent(steer, true);
            }
            moto.steerPivot = steer;
            moto.steerAxis = s.ColunaEixo.normalized;

            // 6) pontos que o jogo usa: escapamento, rabeta, pedaleiras, guidão e o piloto
            exhaustPos = s.Escape;
            exhaustDir = s.EscapeDir.normalized;
            moto.tailPoint = s.Rabeta;
            moto.pegPoint = s.PontaPedaleira;
            moto.barEnd = s.PontaGuidao;
            moto.engineSide = s.LateralMotor;
            moto.riderHip = s.Quadril;
            moto.riderPeg = s.Pe;
            moto.riderGrip = s.Manopla;
            moto.riderGripLeft=s.ManoplaEsq;moto.gripAxisLeft=s.EixoManoplaEsq;
            moto.riderTailGrab = s.Alca;
            moto.gripAxis = s.EixoManopla;
            moto.garupaHip = s.QuadrilGarupa;    // zero → o MotoController deriva do piloto desta moto
            moto.garupaPeg = s.PeGarupa;
            moto.garupaGrab = s.AlcaGarupa;
            moto.maoManete = s.MaoManete;
            moto.maos = s.Maos;

            // balança: braço, pinça, suporte e corrente pivotam no quadro (só pneu/aro/disco/coroa giram)
            moto.MontarBalanca(pivot, rearAxle, inst.transform, s.Balanca, s.PivoBalanca, rr, s.OssoBalanca);

            return new[] { frontAxle, rearAxle };
        }
    }
}
