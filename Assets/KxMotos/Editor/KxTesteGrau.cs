using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>
    /// Regressões com o MotoController real: não replica motor, embreagem ou freios.
    /// Piso sintético, sem carregar mapas/modelos, salvar cenas ou alterar PlayerPrefs.
    /// Batch: -executeMethod KxMotos.KxTesteGrau.Batch -quit. Saída: Logs/teste_grau.txt.
    /// </summary>
    public static class KxTesteGrau
    {
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static StringBuilder texto;
        static int passou, falhou;

        [MenuItem("KxMotos/Teste do grau")]
        public static void Menu() => Executar(false);
        public static void Batch() => Executar(true);

        /// <summary>Ficha de desempenho (câmbio automático do jogo, acelerador no fundo, piso plano): 0–60, 0–100, final, giro na final e corte em 1ª. Logs/desempenho.txt</summary>
        public static void Desempenho()
        {
            var t = new StringBuilder(); float dt0 = Time.fixedDeltaTime; Time.fixedDeltaTime = .01f;
            foreach (int kind in new[] { 0, 3, 4, 5, 6, 7, 8, 9 })
                using (var r = new Rig(kind))
                {
                    Def(r.m, "manual", false); float t60 = 0f, t100 = 0f, vmax = 0f, tmax = 0f, grau = 0f; var trocas = new StringBuilder(); int g = r.m.Gear;
                    for (int i = 0; i < 9000; i++)
                    {
                        r.Passo(1f, 0f, r.m.Wheelie > 12f ? .5f : 0f); float v = r.m.SpeedKmh, s = i * .01f; grau = Mathf.Max(grau, r.m.Wheelie);
                        if (t60 == 0f && v >= 60f) t60 = s; if (t100 == 0f && v >= 100f) t100 = s; if (v > vmax + .05f) { vmax = v; tmax = s; }
                        if (r.m.Gear != g) { g = r.m.Gear; trocas.Append($" {g}ª@{v:0}"); }
                    }
                    t.AppendLine($"{kind} {MotoFisica.Para(kind).Nome}: 0–60 {t60:0.0} s; 0–100 {t100:0.0} s; final {vmax:0} km/h em {tmax:0} s a {r.m.Rpm:0} rpm em {r.m.Gear}ª; trocas{trocas}; grau máx {grau:0.0}°; caiu={r.m.Crashed}");
                }
            using (var r = new Rig(9))
            {
                r.Velocidade(8f); float maxRpm = 0f, v = 0f, min = 99999f;
                for (int i = 0; i < 1200; i++) { r.Passo(1f, 0f, r.m.Wheelie > 12f ? .5f : 0f); maxRpm = Mathf.Max(maxRpm, r.m.Rpm); v = r.m.SpeedKmh; if (i > 900) min = Mathf.Min(min, r.m.Rpm); }
                t.AppendLine($"CG presa em {r.m.Gear}ª: corte a {maxRpm:0} rpm (oscila de {min:0}), {v:0} km/h");
                for (int i = 0; i < 1500; i++) r.Passo(0f); t.AppendLine($"CG solta: lenta {r.m.Rpm:0} rpm, {r.m.SpeedKmh:0.0} km/h");
            }
            Time.fixedDeltaTime = dt0; Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/desempenho.txt", t.ToString()); Debug.Log(t.ToString()); if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Executar(bool batch)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Pare o Play antes de testar o grau.");
            texto = new StringBuilder("KxMotos — regressões do grau\n");
            passou = falhou = 0;
            float dtAnterior = Time.fixedDeltaTime;
            var randomAnterior = UnityEngine.Random.state;
            try
            {
                Time.fixedDeltaTime = 0.01f;
                Teste("PG2: esterço e autoridade conferidos com ARM64", ParidadePG2);
                Teste("PG2: rampa e filtros conferidos com ARM64", FiltrosPG2);
                Teste("PG2: integração angular conferida com ARM64", GrauNativoPG2);
                Teste("PG2: direção, inclinação e troca de lado no controlador", DirecaoPG2);
                Teste("S1000RR: tempo de reação para controlar a puxada", MotoForte);
                foreach (int moto in new[] { 0, 1, 2, 3, 4, 5, 9 })
                {
                    int kind = moto;
                    var f = MotoFisica.Para(kind);
                    texto.AppendLine("\n" + f.Nome);
                    Teste("perfil PG2 e frenagem em 50/100/200 Hz", () => Numerico(f));
                    Teste("reset limpa estados transitórios", () => Reset(kind));
                    Teste("no ar conserva velocidade angular", () => NoAr(kind));
                    Teste("freio traseiro baixa a frente", () => Freio(kind));
                    Teste("repouso e descanso não empinam", () => Repouso(kind));
                    if (!f.Cvt)
                    {
                        Teste("embreagem puxada desacopla a roda", () => Desacoplada(kind));
                        Teste("tranco em baixa dura até sincronizar", () => Tranco(kind));
                        Teste("puxar a embreagem não gera tranco", () => PuxarEmbreagem(kind));
                    }
                    Teste("insistir na rabeta causa queda", () => Rabeta(kind));
                    Teste("roteiro de aceleração e controle", () => Roteiro(kind));
                }
            }
            finally { Time.fixedDeltaTime = dtAnterior; UnityEngine.Random.state = randomAnterior; }
            texto.AppendLine($"\nRESULTADO: {passou} passaram; {falhou} falharam.");
            string logs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(logs);
            File.WriteAllText(Path.Combine(logs, "teste_grau.txt"), texto.ToString());
            Debug.Log(texto.ToString());
            if (batch) EditorApplication.Exit(falhou == 0 ? 0 : 1);
            else if (falhou != 0) Debug.LogError("Regressões do grau: veja Logs/teste_grau.txt.");
        }

        static void Teste(string nome, Action teste)
        {
            try { teste(); passou++; texto.AppendLine("  OK " + nome); }
            catch (Exception e) { falhou++; texto.AppendLine("  FALHOU " + nome + ": " + e.GetBaseException().Message); }
        }
        static void Exigir(bool ok, string msg) { if (!ok) throw new InvalidOperationException(msg); }
        static void Perto(float v, float alvo, float tol, string nome) =>
            Exigir(!float.IsNaN(v) && Mathf.Abs(v - alvo) <= tol, $"{nome}: {v:0.0000}; esperado {alvo:0.0000} ± {tol:0.0000}");
        static object Ler(object o, string n) => o.GetType().GetField(n, Privado).GetValue(o);
        static float F(object o, string n) => (float)Ler(o, n);
        static void Def(object o, string n, object v) => o.GetType().GetField(n, Privado).SetValue(o, v);
        static void Chamar(object o, string n) => o.GetType().GetMethod(n, Privado).Invoke(o, null);

        static void ParidadePG2()
        {
            float[] kmh = { 0f,10f,20f,30f,40f,60f,90f,150f };
            float[] esterco = { 45f,42.9307365f,27.260128f,18.9744797f,14.0867147f,8.88654518f,5.18370628f,2.15189743f };
            for (int i = 0; i < kmh.Length; i++) Perto(MobilidadePG2.Esterco(kmh[i]/3.6f,1.44f),esterco[i],0.0002f,"esterço ARM64 a "+kmh[i]);
            Perto(MobilidadePG2.Autoridade(70f),0.82459259f,0.00001f,"autoridade a 70°");
            Perto(MobilidadePG2.Autoridade(80f),0.352f,0.00001f,"autoridade a 80°");
            Perto(MobilidadePG2.VelocidadeParaSubir(20f,272f,2.2f),135.4848785f,0.001f,"subida amortecida ARM64");
            float roll = 0f, vel = 0f;
            for (int i = 0; i < 50; i++) MobilidadePG2.MolaRoll(ref roll,ref vel,24f,0.01f);
            Perto(roll,23.1732979f,0.0002f,"roll ARM64"); Perto(vel,7.9897704f,0.0002f,"taxa de roll ARM64");
        }

        static void FiltrosPG2()
        {
            var c = new MobilidadePG2.CurvaSuave();
            for (int i = 0; i < 50; i++) c.Passo(1f,0.01f);
            Perto(c.estado3,0.97283208f,0.0001f,"curva aos 500 ms");
            Perto(c.estado4,0.93339616f,0.0001f,"guinada aos 500 ms");
            for (int i = 0; i < 50; i++) c.Passo(-1f,0.01f);
            Perto(c.estado3,-0.45852515f,0.0001f,"troca de lado");
            Perto(c.estado4,-0.27939439f,0.0001f,"troca de guinada");
        }

        static void MotoForte()
        {
            using (var r = new Rig(5))
            {
                r.Velocidade(10f);
                float maxVel = 0f, tempo30 = -1f, tempo60 = -1f;
                for (int i = 0; i < 120; i++)
                {
                    r.Passo(1f,0f,0f,1f);
                    maxVel = Mathf.Max(maxVel, F(r.m,"wheelieVel") * Mathf.Rad2Deg);
                    if (tempo30 < 0f && r.m.Wheelie >= 30f) tempo30 = (i+1)*0.01f;
                    if (tempo60 < 0f && r.m.Wheelie >= 60f) tempo60 = (i+1)*0.01f;
                    Exigir(!r.m.Crashed,"S1000RR caiu antes de 1,2 s da puxada");
                }
                texto.AppendLine($"    S1000RR: 30° em {tempo30:0.00}s; 60° em {tempo60:0.00}s; pico {maxVel:0.0}°/s");
                Exigir(tempo60 < 0f || tempo60 >= 1f,"S1000RR chegou a 60° em menos de 1 s");
                for (int i = 0; i < 200; i++) r.Passo(0f,0f,1f);
                Exigir(!r.m.Crashed && r.m.Wheelie == 0f,"freio não recuperou a puxada da S1000RR");
            }
        }

        static void GrauNativoPG2()
        {
            // Núcleo original emulado: plano, 10 m/s fixos, massa 200, sem fade de aceleração.
            int[] quadros = { 1,10,20,40,60,80,100,110,120,140,160,200,250 };
            float[] angulos = { 0.03598382f,1.85781264f,6.6532073f,23.3417969f,48.25457f,72.0788422f,93.0155029f,101.163765f,105.009094f,105.808495f,101.894547f,80.5700836f,25.0216446f };
            float[] velocidades = { 3.59838247f,32.7459717f,59.6768074f,103.549507f,141.372711f,98.7638474f,112.607544f,59.32164f,23.6623306f,-8.75220871f,-29.1044655f,-79.2190552f,-166.976501f };
            var g = new GrauPG2(); float ang = 0f, vel = 0f; int proximo = 0;
            for (int i = 1; i <= 250; i++)
            {
                g.Passo(ref ang,ref vel,10f,0f,i<=100?1f:0f,i<=100?1f:0f,i<=100?0f:1f,0f,0.01f,out _);
                if (i != quadros[proximo]) continue;
                Perto(ang,angulos[proximo],0.01f,"ângulo ARM64, quadro "+i);
                Perto(vel*Mathf.Rad2Deg,velocidades[proximo],0.02f,"velocidade ARM64, quadro "+i);
                if (++proximo == quadros.Length) break;
            }
        }

        static void Numerico(MotoFisica f)
        {
            foreach (float dt in new[] { 0.02f, 0.01f, 0.005f })
            {
                var g = new GrauPG2(); float grau = 30f, vel = 0f;
                g.Passo(ref grau,ref vel,10f,0f,0f,0f,0f,0f,dt,out _);
                Exigir(vel < 0f, "soltar o acelerador não baixou a frente abaixo do ponto");
                g = default; grau = 70f; vel = 0f;
                g.Passo(ref grau,ref vel,10f,0f,0f,0f,0f,0f,dt,out _);
                Exigir(vel > 0f, "passar do ponto não levou o peso para trás");
                g = default; grau = 57f; vel = 0f; bool bateu = false;
                for (int i = 0; i < (int)(2f / dt); i++)
                    bateu |= g.Passo(ref grau,ref vel,10f,0f,0f,0f,1f,0f,dt,out _,0f,3f,f.Massa,f.PuxadaGrau);
                Exigir(bateu && grau == 0f && vel == 0f, "freio não assentou a frente");
            }
        }

        static void DirecaoPG2()
        {
            using (var r = new Rig(0))
            {
                for (int i = 0; i < 250; i++) { r.ManterVelocidade(40f/3.6f); r.Passo(0f,0f,0f,0f,1f); }
                float direita = F(r.m,"yawRate");
                Exigir(direita > 1.8f && direita < 2.05f,"raio de curva a 40 km/h divergiu da tabela PG2");
                Perto(r.m.Lean,31f,0.5f,"inclinação na curva a 40 km/h");
                float apoio = Vector3.Dot(r.m.BodyVelocity,r.m.transform.right) + direita*r.m.rearContactZ;
                Perto(apoio,0f,0.01f,"deslizamento lateral do apoio traseiro");
                float leanAntes = r.m.Lean;
                r.ManterVelocidade(40f/3.6f); r.Passo(0f,0f,0f,0f,-1f);
                Exigir(Mathf.Abs(r.m.Lean-leanAntes)<3f,"troca de lado instantânea");
                for (int i = 0; i < 200; i++) { r.ManterVelocidade(40f/3.6f); r.Passo(0f,0f,0f,0f,-1f); }
                Perto(F(r.m,"yawRate"),-direita,0.02f,"simetria da direção");
                Perto(r.m.Lean,-31f,0.5f,"inclinação para o outro lado");
            }
        }

        static void Reset(int kind)
        {
            using (var r = new Rig(kind))
            {
                Def(r.m, "senRua", 0.4f); Def(r.m, "cosRua", 0.9f); Def(r.m, "acelLong", 8f);
                Def(r.m, "suspArf", 3f); Def(r.m, "suspArfVel", 5f); Def(r.m, "tranco", true);
                Def(r.m, "tEmbreagemSolta", 0f); Def(r.m, "throttle", 1f); Def(r.m, "clutch", 0.5f);
                Def(r.m, "engBrakeF", 300f); Def(r.m, "driveForce", 500f);
                r.m.ResetTo(r.pos, Quaternion.identity);
                foreach (string campo in new[] { "senRua", "acelLong", "suspArf", "suspArfVel", "throttle", "clutch", "engBrakeF", "driveForce" })
                    Perto(F(r.m, campo), 0f, 0.0001f, campo);
                Perto(F(r.m, "cosRua"), 1f, 0.0001f, "cosRua");
                Exigir(!(bool)Ler(r.m, "tranco") && F(r.m, "tEmbreagemSolta") > 0.6f, "reset armou tranco");
            }
        }
        static void NoAr(int kind)
        {
            using (var r = new Rig(kind))
            {
                r.piso.SetActive(false); Physics.SyncTransforms();
                Def(r.m, "wheelie", 30f); Def(r.m, "wheelieVel", 0.4f);
                r.Passo(1f, 1f, 1f);
                Exigir(!r.m.Grounded, "rig deveria estar no ar");
                Perto(F(r.m, "wheelieVel"), 0.4f, 0.0001f, "velocidade angular sem apoio");
            }
        }
        static void Freio(int kind)
        {
            using (var r = new Rig(kind))
            {
                r.Velocidade(12f); Def(r.m, "wheelie", r.m.GrauEquilibrio - 5f);
                for (int i = 0; i < 200; i++) r.Passo(0f, 0f, 1f);
                Exigir(r.m.Wheelie == 0f && !r.m.Crashed, $"frente não assentou: {r.m.Wheelie:0.00}°");
            }
        }
        static void Repouso(int kind)
        {
            using (var r = new Rig(kind))
            {
                for (int i = 0; i < 100; i++) r.Passo(0f);
                Perto(r.m.Wheelie, 0f, 0.001f, "repouso");
                r.m.SetParked(true);
                for (int i = 0; i < 100; i++) r.Passo(1f, 0f, 0f, 1f);
                Perto(r.m.Wheelie, 0f, 0.001f, "descanso");
                Perto(r.m.ForwardSpeed, 0f, 0.001f, "velocidade no descanso");
            }
        }
        static void Desacoplada(int kind)
        {
            using (var r = new Rig(kind))
            {
                for (int i = 0; i < 20; i++) r.Passo(0f, 1f);
                for (int i = 0; i < 100; i++) r.Passo(1f, 1f);
                Perto(F(r.m, "driveForce"), 0f, 0.001f, "força com embreagem aberta");
                Perto(r.m.ForwardSpeed, 0f, 0.001f, "roda desacoplada");
                Exigir(r.m.Rpm > r.m.IdleRpmValue + 2000f, "motor não subiu livre");
            }
        }
        static void Tranco(int kind)
        {
            using (var r = new Rig(kind))
            {
                // Um tranco já iniciado em baixa não pode voltar à rampa da largada automática.
                r.Velocidade(2f);
                Def(r.m, "rpm", r.m.RedlineRpm * 0.85f); Def(r.m, "throttle", 1f);
                Def(r.m, "clutch", 0f); Def(r.m, "tranco", true); Def(r.m, "tEmbreagemSolta", 0.1f);
                float antes = r.m.Rpm;
                var f = MotoFisica.Para(kind);
                float esperado = Mathf.Clamp((f.EmbreagemNm - f.TorqueEm(antes)) / f.InerciaMotor * 9.549f, 2500f, 60000f) * Time.fixedDeltaTime;
                typeof(MotoController).GetMethod("UpdateEngine", Privado).Invoke(r.m, new object[] { Time.fixedDeltaTime });
                Perto(antes - r.m.Rpm, esperado, 0.1f, "desaceleração do motor no tranco");
                r.m.ResetTo(r.pos, Quaternion.identity);
                Def(r.m, "manual", true);
                r.Velocidade(20f / 3.6f);
                for (int i = 0; i < 80; i++) r.Passo(1f, 1f);
                bool transferiu = false;
                for (int i = 0; i < 20; i++)
                {
                    r.Passo(1f);
                    if (r.m.Clutch < 0.05f && (bool)Ler(r.m, "tranco") && F(r.m, "driveForce") > 0f) transferiu = true;
                }
                Exigir(transferiu, "assistente de largada interrompeu o tranco antes de sincronizar");
            }
        }
        static void Rabeta(int kind)
        {
            using (var r = new Rig(kind))
            {
                r.Velocidade(12f); Def(r.m, "wheelie", r.m.TailAngle);
                for (int i = 0; i < 400 && !r.m.Crashed; i++) r.Passo(1f);
                Exigir(r.m.Crashed, "acelerador mantido na rabeta não causou queda");
            }
        }
        static void PuxarEmbreagem(int kind)
        {
            using (var r = new Rig(kind))
            {
                var f = MotoFisica.Para(kind);
                r.Velocidade(2f); Def(r.m, "rpm", r.m.RedlineRpm * 0.85f); Def(r.m, "throttle", 1f);
                for (int i = 0; i < 8; i++)
                {
                    r.Passo(1f, 1f);
                    Exigir(!(bool)Ler(r.m, "tranco"), "tranco foi armado enquanto o piloto puxava o manete");
                    float teto = f.TorqueEm(r.m.Rpm) * f.Marchas[0] * f.Primaria * f.Final * 0.9f / r.m.wheelRadius;
                    Exigir(F(r.m, "driveForce") <= teto + 0.01f, "puxar o manete injetou torque extra na roda");
                }
            }
        }
        static void Roteiro(int kind)
        {
            using (var r = new Rig(kind))
            {
                float max = 0f;
                if (!r.m.Automatica) r.Velocidade(20f / 3.6f);
                for (int i = 0; i < 600 && !r.m.Crashed; i++)
                {
                    float previsto = r.m.Wheelie + F(r.m, "wheelieVel") * Mathf.Rad2Deg * 0.4f;
                    float th = previsto < r.m.GrauEquilibrio - 6f ? 1f : 0f;
                    if (i > 350) th = 0f;
                    // Ao chegar rápido ao ponto, o piloto também dosa o freio; só acelerador não recupera
                    // uma superesportiva com muita velocidade angular e energia ainda na embreagem.
                    float rear = i > 350 ? 1f : Mathf.InverseLerp(r.m.GrauEquilibrio - 10f, r.m.GrauEquilibrio + 10f, previsto) * 0.8f;
                    r.Passo(th, !r.m.Automatica && i < 80 ? 1f : 0f, rear, i >= 90 && i < 200 ? 1f : 0f);
                    max = Mathf.Max(max, r.m.Wheelie);
                    Exigir(!float.IsNaN(r.m.Wheelie) && !float.IsInfinity(r.m.ForwardSpeed), "estado não finito");
                }
                texto.AppendLine($"    roteiro: máximo {max:0.0}°, final {r.m.Wheelie:0.0}°, {r.m.SpeedKmh:0.0} km/h, caiu={r.m.Crashed}");
                if (!r.m.Automatica) Exigir(max > 5f, "corpo + embreagem não tiraram a frente");
                Exigir(!r.m.Crashed, "roteiro de controle caiu");
            }
        }

        sealed class Rig : IDisposable
        {
            public readonly Vector3 pos = new Vector3(20000f, 0f, 20000f);
            public readonly GameObject go, piso;
            public readonly MotoController m;
            readonly MotoInput input;
            readonly Rigidbody rb;
            public Rig(int kind)
            {
                piso = new GameObject("Piso do teste do grau") { hideFlags = HideFlags.HideAndDontSave };
                piso.transform.position = pos - Vector3.up * 0.1f;
                var box = piso.AddComponent<BoxCollider>(); box.size = new Vector3(100f, 0.2f, 100f);
                go = new GameObject("Moto do teste do grau") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
                go.transform.position = pos;
                rb = go.AddComponent<Rigidbody>(); rb.useGravity = false;
                input = go.AddComponent<MotoInput>(); input.enabled = false;
                m = go.AddComponent<MotoController>(); m.enabled = false; m.input = input;
                if (Ler(m, "rb") == null) Chamar(m, "Awake");
                m.Configurar(MotoFisica.Para(kind)); m.ComputeContactAngles(); Def(m, "manual", true);
                Physics.SyncTransforms(); Chamar(m, "FixedUpdate");
            }
            public void Velocidade(float v) { rb.linearVelocity = Vector3.forward * v; Def(m, "forwardSpeed", v); }
            public void ManterVelocidade(float v) => rb.linearVelocity = new Vector3(rb.linearVelocity.x,rb.linearVelocity.y,v);
            public void Passo(float th, float clutch = 0f, float rear = 0f, float body = 0f, float steer = 0f)
            {
                Def(input, "<Throttle>k__BackingField", th); Def(input, "<Clutch>k__BackingField", clutch);
                Def(input, "<RearBrake>k__BackingField", rear); Def(input, "<Body>k__BackingField", body);
                Def(input, "<Steer>k__BackingField", steer);
                Chamar(m, "FixedUpdate");
            }
            public void Dispose() { Object.DestroyImmediate(go); Object.DestroyImmediate(piso); }
        }
    }
}
