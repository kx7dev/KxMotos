using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Bancada acústica (dinamômetro virtual) do KxMotos.
    ///
    /// Janela: KxMotos ▸ Áudio ▸ Bancada acústica. Escolhe moto, escapamento (só os compatíveis do
    /// catalogo_rua.json) e cenário; renderiza o sintetizador real do jogo (EngineAudio, o mesmo callback
    /// do runtime) num WAV e mostra as métricas.
    ///
    /// Lote (testes automatizados, Unity fechado no projeto → usar a cópia de QA):
    ///   Unity.exe -batchmode -projectPath &lt;QA&gt; -executeMethod KxMotos.KxBancadaAudio.Lote [-kxSaida pasta] -logFile log
    /// Gera os masters WAV 48 kHz/24 bit em ArtSources/Audio/Motorcycles/&lt;Moto&gt;/ (fora de Assets: o jogo
    /// sintetiza em tempo real e não usa esses arquivos; não entram no build), a comparação de escapamentos
    /// em 16 bit e o relatório docs/audio/RELATORIO_TESTES_AUDIO.md. Sai com código 1 se algum teste falhar.
    /// </summary>
    public sealed class KxBancadaAudio : EditorWindow
    {
        public const int Taxa = 48000;
        public static readonly int[] Motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        public static readonly string[] Pastas = { "Yamaha_XJ6F", "Honda_CB500X", "Honda_Twister300", "BMW_S1000RR", "MVAgusta_Brutale1000SerieOro", "Honda_AfricaTwin_CRF1100L", "Ducati_StreetfighterV4S", "Honda_CG160_Fan2025" };
        public enum Cenario { PartidaLenta, AceleradaPontoMorto, AceleracaoCarga, CorteDeGiro, ReducaoFreioMotor, Desaceleracao, Medicao }
        static readonly string[] nomesCenario = { "01_partida_e_lenta", "02_aceleradas_ponto_morto", "03_aceleracao_sob_carga", "04_corte_de_giro", "05_reducao_freio_motor", "06_desaceleracao", "medicao_4000rpm" };
        static readonly float[] duracao = { 5f, 5.5f, 7f, 5f, 6.5f, 4.5f, 1.8f };

        // ------------------------------------------------------------------ janela
        int motoSel, escapeSel, cenarioSel = 2;
        string ultimo = ""; Vector2 rolagem;

        [MenuItem("KxMotos/Áudio/Bancada acústica")]
        static void Abrir() => GetWindow<KxBancadaAudio>("Bancada acústica");

        void OnGUI()
        {
            EditorGUILayout.LabelField("Dinamômetro virtual: renderiza o sintetizador do jogo, sem gravações.", EditorStyles.wordWrappedMiniLabel);
            var nomes = new string[Motos.Length]; for (int i = 0; i < Motos.Length; i++) nomes[i] = MotoFisica.Para(Motos[i]).Nome;
            motoSel = EditorGUILayout.Popup("Moto", motoSel, nomes);
            var esc = EscapesCompativeis(Motos[motoSel]);
            escapeSel = Mathf.Clamp(EditorGUILayout.Popup("Escapamento", escapeSel, esc.ToArray()), 0, esc.Count - 1);
            cenarioSel = EditorGUILayout.Popup("Cenário", cenarioSel, nomesCenario);
            if (GUILayout.Button("Renderizar e analisar"))
            {
                var dados = Renderizar(Motos[motoSel], esc[escapeSel], (Cenario)cenarioSel);
                string pasta = Path.Combine(RaizMasters(), Pastas[motoSel], "Bancada"); Directory.CreateDirectory(pasta);
                string arq = Path.Combine(pasta, nomesCenario[cenarioSel] + "__" + esc[escapeSel] + ".wav");
                EscreverWav(arq, dados, Taxa, 24);
                var m = Medir(dados);
                ultimo = $"{arq}\nPico {m.picoDb:0.0} dBFS · RMS {m.rmsDb:0.0} dBFS · DC {m.dc:0.0000} · amostras saturadas {m.saturadas} · não finitas {m.naoFinitas}";
                if ((Cenario)cenarioSel == Cenario.Medicao) { var a = Assinatura(dados, 4000f); ultimo += "\nOrdem dominante: " + a.ordemDominante.ToString("0.0") + " · centróide " + a.centroide.ToString("0") + " Hz"; }
                EditorUtility.RevealInFinder(arq);
            }
            if (GUILayout.Button("Lote completo (7 motos, todos os escapes e testes)")) LoteInterno(null, false);
            rolagem = EditorGUILayout.BeginScrollView(rolagem);
            EditorGUILayout.HelpBox(ultimo == "" ? "Os WAV ficam em ArtSources/Audio/Motorcycles." : ultimo, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ catálogo
        public static List<string> EscapesCompativeis(int kind)
        {
            var l = new List<string> { "original", "nenhuma" };
            foreach (var p in OficinaCatalogo.Escapes) if (p != null && p.Aceita(kind)) l.Add(p.id);
            foreach (var e in EscapeModelos.Lista) if (e.moto == kind && !l.Contains(e.id)) l.Add(e.id);   // ponteiras modeladas para esta moto
            return l;
        }

        static string raizSaida;
        /// <summary>Pasta do projeto onde saem WAV e relatório (-kxProjeto no lote, para a QA escrever no projeto real).</summary>
        static string Raiz => raizSaida ?? Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string RaizMasters() => Path.Combine(Raiz, "ArtSources", "Audio", "Motorcycles");

        // ------------------------------------------------------------------ simulação do cenário
        /// <summary>
        /// Renderiza o EngineAudio real com uma simulação simples do trem de força (mesmas relações e
        /// corte da MotoFisica). Os blocos de 256 amostras fazem o papel dos quadros do jogo.
        /// </summary>
        public static float[] Renderizar(int kind, string escape, Cenario c)
        {
            var f = MotoFisica.Para(kind);
            var go = new GameObject("BancadaAudio") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                go.AddComponent<AudioSource>();
                var ea = go.AddComponent<EngineAudio>(); ea.enabled = false;
                ea.PrepararRenderOffline(Taxa);
                ea.ConfigurarMotor(f); ea.ConfigurarEscape(escape);
                int total = Mathf.RoundToInt(duracao[(int)c] * Taxa); var saida = new float[total];
                const int bloco = 256; var buf = new float[bloco]; float dt = bloco / (float)Taxa;
                var sim = new Sim(f, c); var estalos = new EstalosEscape();
                bool props = escape != "original";
                for (int i = 0; i < total; i += bloco)
                {
                    sim.Passo(dt);
                    ea.rpm = Mathf.Max(sim.rpm, 300f); ea.throttle = sim.gas; ea.carga = sim.carga; ea.ignicaoCortada = sim.corte; ea.combustao = sim.ligado;
                    ea.master = sim.ligado ? Mathf.Clamp01(sim.rpm / Mathf.Max(600f, f.Idle * .7f)) : Mathf.Clamp01(sim.rpm / f.Idle) * .8f;
                    float k = estalos.Passo(dt, sim.ligado, false, false, sim.gas, sim.rpm / f.Corte, props, false, sim.corte, f.PipocoNivel, false);
                    if (sim.reduziu) { estalos.Reducao(props, sim.rpm / f.Corte); sim.reduziu = false; }
                    if (k > 0f) ea.QueuePop(k);
                    Array.Clear(buf, 0, bloco);
                    ea.RenderOffline(buf, 1);
                    Array.Copy(buf, 0, saida, i, Mathf.Min(bloco, total - i));
                }
                return saida;
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        sealed class Sim
        {
            readonly MotoFisica f; readonly Cenario c; float t; int marcha = 0; float trocaCorte, blip;
            public float rpm, gas, carga = .5f; public bool corte, ligado = true, reduziu, pontoMorto;
            public Sim(MotoFisica fisica, Cenario cen)
            {
                f = fisica; c = cen; rpm = f.Idle;
                if (c == Cenario.PartidaLenta) { ligado = false; rpm = 0f; }
                if (c == Cenario.ReducaoFreioMotor) { marcha = 4; rpm = f.Corte * .62f; }
                if (c == Cenario.Desaceleracao) { marcha = 2; rpm = f.Corte * .85f; }
                if (c == Cenario.Medicao) rpm = 4000f;
                pontoMorto = c == Cenario.AceleradaPontoMorto || c == Cenario.CorteDeGiro || c == Cenario.PartidaLenta || c == Cenario.Medicao;
            }
            float Rel(int g) => f.Marchas[Mathf.Clamp(g, 0, f.Marchas.Length - 1)];
            public void Passo(float dt)
            {
                t += dt; float resume = Mathf.Max(f.Idle + 200f, f.Corte - 350f);
                switch (c)
                {
                    case Cenario.PartidaLenta:
                        if (t > .6f) ligado = true;
                        gas = 0f; carga = .18f;
                        if (ligado) rpm = Mathf.MoveTowards(rpm, f.Idle + 25f * Mathf.Sin(t * 2.3f) + 12f * Mathf.Sin(t * 5.1f), 2500f * dt);
                        else rpm = t > .1f ? 260f : 0f;   // motor de arranque girando
                        break;
                    case Cenario.AceleradaPontoMorto:
                        gas = Pulso(t, .6f, .45f, .35f) + Pulso(t, 1.8f, .35f, .7f) + Pulso(t, 3.2f, .6f, 1f);
                        carga = .18f; Livre(dt, resume); break;
                    case Cenario.CorteDeGiro:
                        gas = t > .5f && t < 3.6f ? 1f : 0f; carga = .18f; Livre(dt, resume); break;
                    case Cenario.Medicao:
                        gas = .5f; carga = .7f; rpm = 4000f; corte = false; break;
                    case Cenario.AceleracaoCarga:
                    {
                        gas = t > .3f ? 1f : 0f; carga = 1f;
                        float subida = 3600f / (1f + marcha * 0.85f) * (f.Corte / 11000f);
                        if (trocaCorte > 0f) { trocaCorte -= dt; corte = !f.Quickshifter ? false : true; if (!f.Quickshifter) { gas = 0f; carga = .2f; } }
                        else { corte = false; if (gas > 0f) rpm += subida * dt; }
                        if (rpm >= f.Corte * .97f && marcha < 3) { rpm *= Rel(marcha + 1) / Rel(marcha); marcha++; trocaCorte = f.Quickshifter ? .055f : .16f; }
                        if (rpm >= f.Corte) { corte = true; rpm = resume; }
                        rpm = Mathf.Max(rpm, f.Idle);
                        break;
                    }
                    case Cenario.ReducaoFreioMotor:
                    {
                        gas = 0f; carga = .45f; corte = false;
                        rpm = Mathf.MoveTowards(rpm, f.Idle, 900f * dt);   // freio-motor + freio dianteiro
                        if (blip > 0f) { blip -= dt; gas = .42f; carga = .8f; }
                        if (marcha > 0 && rpm < f.Corte * .42f && t > .8f)
                        {
                            rpm = Mathf.Min(f.Corte * .92f, rpm * Rel(marcha - 1) / Rel(marcha)); marcha--; reduziu = true;
                            if (f.Autoblip) blip = .1f;
                        }
                        if (marcha == 0 && t > 5f) rpm = Mathf.MoveTowards(rpm, f.Idle, 3000f * dt);
                        break;
                    }
                    case Cenario.Desaceleracao:
                        gas = t < .6f ? .85f : 0f; carga = t < .6f ? 1f : .4f; corte = false;
                        rpm = t < .6f ? rpm : Mathf.MoveTowards(rpm, f.Idle, 1700f * dt);
                        break;
                }
            }
            void Livre(float dt, float resume)
            {
                float alvo = f.Idle + gas * (f.Corte * 1.03f - f.Idle);
                if (corte && rpm < resume) corte = false;
                if (!corte) rpm = Mathf.MoveTowards(rpm, alvo, (alvo > rpm ? 16000f * Mathf.Max(gas, .2f) : 9000f) * dt);
                else rpm = Mathf.MoveTowards(rpm, f.Idle, 9000f * dt);
                if (rpm >= f.Corte) { corte = true; rpm = f.Corte; }
            }
            static float Pulso(float t, float ini, float dur, float nivel) => t >= ini && t < ini + dur ? nivel : 0f;
        }

        // ------------------------------------------------------------------ análise
        public struct Medida { public float picoDb, rmsDb, dc; public int saturadas, naoFinitas; }
        public static Medida Medir(float[] d)
        {
            double soma = 0, quad = 0; float pico = 0; int sat = 0, nf = 0;
            foreach (var x in d) { if (!float.IsFinite(x)) { nf++; continue; } soma += x; quad += x * x; float a = Mathf.Abs(x); if (a > pico) pico = a; if (a >= .999f) sat++; }
            int n = Mathf.Max(1, d.Length);
            return new Medida { picoDb = Db(pico), rmsDb = Db((float)Math.Sqrt(quad / n)), dc = (float)(soma / n), saturadas = sat, naoFinitas = nf };
        }
        static float Db(float a) => 20f * Mathf.Log10(Mathf.Max(1e-7f, a));

        public struct Assinaturas { public float[] ordens, bandas; public float ordemDominante, centroide; }
        /// <summary>
        /// Espectro de ordens (meias-ordens 0,5..8 da rotação do virabrequim) e energia por oitava.
        /// O espectro de ordens é a impressão digital da ordem de ignição: um 4 em linha de virabrequim
        /// 180° concentra energia na ordem 2; o V4 Twin Pulse e os bicilíndricos espalham nas meias-ordens.
        /// </summary>
        public static Assinaturas Assinatura(float[] d, float rpm)
        {
            const int N = 65536; int ini = Mathf.Min(d.Length - N, Taxa / 4); if (ini < 0) ini = 0;
            var re = new float[N]; var im = new float[N];
            for (int i = 0; i < N && ini + i < d.Length; i++) re[i] = d[ini + i] * (.5f - .5f * Mathf.Cos(2f * Mathf.PI * i / (N - 1)));
            Fft(re, im);
            float bin = Taxa / (float)N, fc = rpm / 60f;
            var ordens = new float[16]; float soma = 0f;
            for (int k = 1; k <= 16; k++)
            {
                int b = Mathf.RoundToInt(k * fc * .5f / bin); float m = 0f;
                for (int j = b - 3; j <= b + 3; j++) if (j > 0 && j < N / 2) m = Mathf.Max(m, Mathf.Sqrt(re[j] * re[j] + im[j] * im[j]));
                ordens[k - 1] = m; soma += m * m;
            }
            soma = Mathf.Sqrt(Mathf.Max(1e-12f, soma)); int dom = 0;
            for (int k = 0; k < 16; k++) { ordens[k] /= soma; if (k < 8 && ordens[k] > ordens[dom]) dom = k; }
            float[] cortes = { 44, 88, 177, 355, 710, 1420, 2840, 5680 }; var bandas = new float[7]; float tot = 0f, cent = 0f, pesos = 0f;
            for (int j = 1; j < N / 2; j++)
            {
                float hz = j * bin, p = re[j] * re[j] + im[j] * im[j]; tot += p; cent += hz * p; pesos += p;
                for (int b = 0; b < 7; b++) if (hz >= cortes[b] && hz < cortes[b + 1]) bandas[b] += p;
            }
            for (int b = 0; b < 7; b++) bandas[b] = 10f * Mathf.Log10(Mathf.Max(1e-12f, bandas[b] / Mathf.Max(1e-12f, tot)));
            return new Assinaturas { ordens = ordens, bandas = bandas, ordemDominante = (dom + 1) * .5f, centroide = cent / Mathf.Max(1e-12f, pesos) };
        }

        public static float Distancia(Assinaturas a, Assinaturas b, bool soOrdens = false, bool soBandas = false)
        {
            float s = 0f;
            if (!soBandas) for (int i = 0; i < 16; i++) { float d = a.ordens[i] - b.ordens[i]; s += d * d; }
            if (!soOrdens) for (int i = 0; i < 7; i++) { float d = (a.bandas[i] - b.bandas[i]) / 30f; s += d * d; }
            return Mathf.Sqrt(s);
        }

        static void Fft(float[] re, float[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len; float wr = (float)Math.Cos(ang), wi = (float)Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    float cr = 1f, ci = 0f;
                    for (int j = 0; j < len / 2; j++)
                    {
                        int a = i + j, b = a + len / 2;
                        float tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
                        float ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ WAV
        public static void EscreverWav(string caminho, float[] d, int taxa, int bits)
        {
            int bps = bits / 8; using var fs = new FileStream(caminho, FileMode.Create); using var w = new BinaryWriter(fs);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * bps); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(taxa); w.Write(taxa * bps); w.Write((short)bps); w.Write((short)bits);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(d.Length * bps);
            foreach (var x0 in d)
            {
                float x = float.IsFinite(x0) ? Mathf.Clamp(x0, -1f, 1f) : 0f;
                if (bits == 24) { int v = Mathf.RoundToInt(x * 8388607f); w.Write((byte)(v & 255)); w.Write((byte)((v >> 8) & 255)); w.Write((byte)((v >> 16) & 255)); }
                else w.Write((short)Mathf.RoundToInt(x * 32767f));
            }
        }

        // ------------------------------------------------------------------ lote / testes
        public static void Lote()
        {
            var args = Environment.GetCommandLineArgs(); int s = Array.IndexOf(args, "-kxSaida"), pj = Array.IndexOf(args, "-kxProjeto");
            if (pj >= 0 && pj + 1 < args.Length) raizSaida = args[pj + 1];
            int erros = LoteInterno(s >= 0 && s + 1 < args.Length ? args[s + 1] : null, true);
            EditorApplication.Exit(erros == 0 ? 0 : 1);
        }

        static int LoteInterno(string saida, bool lote)
        {
            var rel = new StringBuilder(); int ok = 0, falhas = 0;
            void Teste(string nome, bool passou, string detalhe) { if (passou) ok++; else falhas++; rel.AppendLine($"| {(passou ? "OK" : "**FALHOU**")} | {nome} | {detalhe} |"); }
            rel.AppendLine("# Relatório de testes de áudio (gerado pela bancada)\n");
            rel.AppendLine($"Gerado em {DateTime.Now:yyyy-MM-dd HH:mm} por `KxBancadaAudio.Lote`, {Taxa} Hz. Os números saem do callback real do `EngineAudio` renderizado offline; nenhuma gravação externa é usada.\n");
            rel.AppendLine("| Resultado | Teste | Detalhe |\n|---|---|---|");
            string raiz = RaizMasters();
            var assin = new Assinaturas[Motos.Length];
            var t0 = DateTime.Now;
            for (int m = 0; m < Motos.Length; m++)
            {
                int kind = Motos[m]; var f = MotoFisica.Para(kind); string pasta = Path.Combine(raiz, Pastas[m]);
                if (lote) Debug.Log("[Bancada] " + f.Nome);
                // masters com escape original: todos os cenários
                foreach (Cenario c in Enum.GetValues(typeof(Cenario)))
                {
                    var d = Renderizar(kind, "original", c); var me = Medir(d);
                    if (c != Cenario.Medicao) { Directory.CreateDirectory(Path.Combine(pasta, "Motor")); EscreverWav(Path.Combine(pasta, "Motor", nomesCenario[(int)c] + ".wav"), d, Taxa, 24); }
                    Teste($"{f.Nome} · {nomesCenario[(int)c]}: sinal válido", me.naoFinitas == 0 && me.saturadas == 0 && me.picoDb < -.3f && Mathf.Abs(me.dc) < .01f && me.rmsDb > -45f,
                          $"pico {me.picoDb:0.0} dBFS, RMS {me.rmsDb:0.0} dBFS, DC {me.dc:0.0000}, saturadas {me.saturadas}");
                    if (c == Cenario.Medicao) assin[m] = Assinatura(d, 4000f);
                }
                var a = assin[m];
                int cil = MotoSomPerfis.ParaNome(f.Nome).cilindros;
                bool quatroLinha = cil == 4 && kind != 8;
                if (quatroLinha) Teste($"{f.Nome}: 4 em linha 180° com ordem 2 dominante", Mathf.Approximately(a.ordemDominante, 2f), $"ordem dominante {a.ordemDominante:0.0}");
                else Teste($"{f.Nome}: cadência não é de 4 em linha (sem ordem 2 isolada)", a.ordens[3] < .9f, $"ordem dominante {a.ordemDominante:0.0}; peso da ordem 2 = {a.ordens[3]:0.00}");
                // escapes compatíveis: identidade do motor mantida, resposta do escape diferente (não só ganho)
                foreach (var esc in EscapesCompativeis(kind))
                {
                    if (esc == "original") continue;
                    var dm = Renderizar(kind, esc, Cenario.Medicao); var ae = Assinatura(dm, 4000f); var me = Medir(dm);
                    float dOrd = Distancia(a, ae, soOrdens: true), dBan = Distancia(a, ae, soBandas: true);
                    Teste($"{f.Nome} · escape {esc}", me.saturadas == 0 && me.naoFinitas == 0 && dBan > .02f,
                          $"bandas mudaram {dBan:0.000} (timbre); ordens mudaram {dOrd:0.000}; pico {me.picoDb:0.0} dBFS");
                    var dc = Renderizar(kind, esc, Cenario.AceleracaoCarga);
                    Directory.CreateDirectory(Path.Combine(pasta, "Escapamentos")); EscreverWav(Path.Combine(pasta, "Escapamentos", "03_aceleracao__" + esc + ".wav"), dc, Taxa, 16);
                    var mc = Medir(dc); Teste($"{f.Nome} · escape {esc}: aceleração sem saturar", mc.saturadas == 0 && mc.naoFinitas == 0, $"pico {mc.picoDb:0.0} dBFS");
                }
            }
            // identidade entre motos
            rel.AppendLine("\n## Distância entre assinaturas (4000 rpm, 50% de acelerador, escape original)\n");
            rel.Append("| |"); foreach (var p in Pastas) rel.Append($" {p.Split('_')[1]} |"); rel.AppendLine(); rel.Append("|---|"); foreach (var _ in Pastas) rel.Append("---|"); rel.AppendLine();
            float menor = 9f; string par = "";
            for (int i = 0; i < Motos.Length; i++)
            {
                rel.Append($"| {Pastas[i]} |");
                for (int j = 0; j < Motos.Length; j++)
                {
                    float d = Distancia(assin[i], assin[j]); rel.Append($" {d:0.000} |");
                    if (j > i && d < menor) { menor = d; par = Pastas[i] + " × " + Pastas[j]; }
                }
                rel.AppendLine();
            }
            rel.AppendLine("\n| Moto | Ordem dominante | Centróide (Hz) | Meias-ordens 0,5..4 (normalizadas) |\n|---|---|---|---|");
            for (int i = 0; i < Motos.Length; i++)
            {
                var o = assin[i].ordens; rel.AppendLine($"| {Pastas[i]} | {assin[i].ordemDominante:0.0} | {assin[i].centroide:0} | {o[0]:0.00} {o[1]:0.00} {o[2]:0.00} {o[3]:0.00} {o[4]:0.00} {o[5]:0.00} {o[6]:0.00} {o[7]:0.00} |");
            }
            Teste("Nenhuma moto com assinatura igual a outra", menor > .08f, $"menor distância {menor:0.000} ({par})");

            // "só o cano": cada moto com o seu, comparado com ela mesma de escape original e com as outras
            rel.AppendLine("\n## Só o cano (4000 rpm, 50% de acelerador; bandas normalizadas, ou seja, sem contar volume)\n");
            rel.AppendLine("| Moto | Centróide original → cano (Hz) | Timbre mudou | RMS acelerando original → cano (dB) | Ordem dominante |\n|---|---|---|---|---|");
            var canos = new Assinaturas[Motos.Length];
            for (int m = 0; m < Motos.Length; m++)
            {
                int kind = Motos[m]; string nome = MotoFisica.Para(kind).Nome, pasta = Path.Combine(raiz, Pastas[m], "SoOCano"); Directory.CreateDirectory(pasta);
                foreach (Cenario c in Enum.GetValues(typeof(Cenario)))
                {
                    var d = Renderizar(kind, "nenhuma", c); var me = Medir(d); if (c == Cenario.Medicao) canos[m] = Assinatura(d, 4000f); else EscreverWav(Path.Combine(pasta, nomesCenario[(int)c] + ".wav"), d, Taxa, 24);
                    Teste($"{nome} · só o cano · {nomesCenario[(int)c]}: sinal válido", me.naoFinitas == 0 && me.saturadas == 0 && me.picoDb < -.3f && Mathf.Abs(me.dc) < .01f, $"pico {me.picoDb:0.0} dBFS, RMS {me.rmsDb:0.0}, DC {me.dc:0.0000}");
                }
                float db = Distancia(assin[m], canos[m], soBandas: true), r0 = Medir(Renderizar(kind, "original", Cenario.AceleracaoCarga)).rmsDb, r1 = Medir(Renderizar(kind, "nenhuma", Cenario.AceleracaoCarga)).rmsDb;
                rel.AppendLine($"| {nome} | {assin[m].centroide:0} → {canos[m].centroide:0} | {db:0.000} | {r0:0.0} → {r1:0.0} | {canos[m].ordemDominante:0.0} |");
                Teste($"{nome}: cano tem timbre próprio, não só volume", db > .12f && canos[m].bandas[5] > assin[m].bandas[5] + 4f, $"bandas {db:0.000}; 1,4 a 2,8 kHz {assin[m].bandas[5]:0.0} → {canos[m].bandas[5]:0.0} dB do total");
                bool linha4 = MotoSomPerfis.Para(kind).cilindros == 4 && kind != 8; Teste($"{nome}: cano mantém a cadência do motor", linha4 ? Mathf.Approximately(canos[m].ordemDominante, 2f) : canos[m].ordens[3] < .9f, $"ordem dominante {canos[m].ordemDominante:0.0}");
            }
            float menorC = 9f; string parC = ""; for (int i = 0; i < Motos.Length; i++) for (int j = i + 1; j < Motos.Length; j++) { float d = Distancia(canos[i], canos[j]); if (d < menorC) { menorC = d; parC = Pastas[i] + " × " + Pastas[j]; } }
            Teste("Nenhum cano soa como o de outra moto", menorC > .08f, $"menor distância {menorC:0.000} ({parC})");

            // camada de veículo
            TestesVeiculo(Teste);

            // custo de DSP: segundos de CPU por segundo de áudio (uma thread), extrapolado para 15 motos
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); Renderizar(5, "br_direto", Cenario.AceleracaoCarga); sw.Stop();
                float motor = (float)sw.Elapsed.TotalSeconds / duracao[(int)Cenario.AceleracaoCarga];
                var go = new GameObject("CustoVeiculo") { hideFlags = HideFlags.HideAndDontSave };
                float veiculo;
                try
                {
                    go.AddComponent<AudioSource>(); var d = go.AddComponent<MotoSomVeiculoDsp>(); d.enabled = false; d.PrepararRenderOffline(Taxa);
                    d.velocidade = 30f; d.rodaFrente = d.rodaTras = 1f; d.correnteHz = 400f; d.freioFrente = .5f; d.superficie = SomSuperficie.Cascalho;
                    var buf = new float[256]; var sw2 = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < Taxa * 5; i += 256) { Array.Clear(buf, 0, 256); d.RenderOffline(buf, 1); }
                    sw2.Stop(); veiculo = (float)sw2.Elapsed.TotalSeconds / 5f;
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
                float quinze = (motor + veiculo) * 15f;
                rel.AppendLine($"\n## Custo de DSP (editor, mono, {Taxa} Hz)\n\nMotor: {motor * 100f:0.00}% de um núcleo por moto · camada de veículo: {veiculo * 100f:0.00}% · 15 motos com tudo ligado: {quinze * 100f:0.0}% (o LOD pausa camadas e motores distantes, então o caso real é menor). Medido no editor com Mono; o player IL2CPP tende a ser mais rápido. Não substitui o Unity Profiler no aparelho.");
                Teste("15 motos com motor + camada de veículo cabem no orçamento de áudio", quinze < .6f, $"{quinze * 100f:0.0}% de um núcleo");
            }
            rel.AppendLine($"\n**Resultado: {ok} passaram, {falhas} falharam.** Tempo: {(DateTime.Now - t0).TotalSeconds:0} s.");
            rel.AppendLine("\nLimites desta bancada: mede estabilidade, headroom, cadência e diferença espectral. Não substitui a escuta comparada com a moto real, que precisa ser feita por uma pessoa.");
            string relArq = Path.Combine(Raiz, "docs", "audio", "RELATORIO_TESTES_AUDIO.md"); Directory.CreateDirectory(Path.GetDirectoryName(relArq)); File.WriteAllText(relArq, rel.ToString(), new UTF8Encoding(false));
            if (saida != null) { Directory.CreateDirectory(saida); File.Copy(relArq, Path.Combine(saida, "RELATORIO_TESTES_AUDIO.md"), true); }
            Debug.Log($"[Bancada] {ok} passaram, {falhas} falharam. Relatório: {relArq}");
            return falhas;
        }

        static void TestesVeiculo(Action<string, bool, string> Teste)
        {
            var go = new GameObject("BancadaVeiculo") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                go.AddComponent<AudioSource>(); var d = go.AddComponent<MotoSomVeiculoDsp>(); d.enabled = false; d.PrepararRenderOffline(Taxa);
                float[] Render(float seg) { var b = new float[Mathf.RoundToInt(seg * Taxa)]; for (int i = 0; i < b.Length; i += 256) { var p = new float[Mathf.Min(256, b.Length - i)]; d.RenderOffline(p, 1); Array.Copy(p, 0, b, i, p.Length); } return b; }
                // roda no ar: nada de pneu
                d.velocidade = 25f; d.rodaFrente = 0f; d.rodaTras = 0f; d.correnteHz = 0f;
                Render(.3f); var ar = Medir(Render(.5f));
                Teste("Pneus sem contato com o solo não soam", ar.rmsDb < -70f, $"RMS {ar.rmsDb:0.0} dBFS com as duas rodas no ar");
                string pasta = Path.Combine(RaizMasters(), "Surfaces"); Directory.CreateDirectory(pasta);
                for (int s = 0; s < SomSuperficie.Nomes.Length; s++)
                {
                    d.superficie = s; d.rodaFrente = d.rodaTras = 1f; d.velocidade = 14f; Render(.2f);
                    var b = Render(2f); var m = Medir(b);
                    EscreverWav(Path.Combine(pasta, $"{s:00}_{SomSuperficie.Nomes[s].Replace(' ', '_').Replace('/', '_').Replace('\'', '_')}_50kmh.wav"), b, Taxa, 16);
                    Teste($"Pneu em {SomSuperficie.Nomes[s]} a 50 km/h", m.saturadas == 0 && m.naoFinitas == 0 && m.rmsDb > -60f && m.picoDb < -1f, $"RMS {m.rmsDb:0.0} dBFS, pico {m.picoDb:0.0}");
                }
                d.superficie = 0; d.rodaFrente = d.rodaTras = 0f; Render(2f);
                // eventos: fila limitada (uma colisão não empilha dezenas)
                for (int i = 0; i < 40; i++) d.Disparar(MotoSomVeiculoDsp.Tipo.ImpactoMetal, 1f, .5f);
                var imp = Render(1f); var mi = Medir(imp);
                Teste("40 impactos simultâneos viram no máximo 8 vozes, sem saturar", d.EventosTocados <= 8 && mi.saturadas == 0, $"{d.EventosTocados} eventos tocados, pico {mi.picoDb:0.0} dBFS");
                EscreverWav(Path.Combine(RaizMasters(), "Shared", "impacto_metal.wav").Also(p => Directory.CreateDirectory(Path.GetDirectoryName(p))), imp, Taxa, 16);
                foreach (var tp in new[] { MotoSomVeiculoDsp.Tipo.Partida, MotoSomVeiculoDsp.Tipo.Engate, MotoSomVeiculoDsp.Tipo.PontoMorto, MotoSomVeiculoDsp.Tipo.Aterrissagem, MotoSomVeiculoDsp.Tipo.Suspensao, MotoSomVeiculoDsp.Tipo.Descanso, MotoSomVeiculoDsp.Tipo.ImpactoPlastico })
                {
                    d.Disparar(tp, .9f, 4f); var b = Render(1.2f); var m = Medir(b);
                    EscreverWav(Path.Combine(RaizMasters(), "Shared", tp + ".wav"), b, Taxa, 16);
                    Teste($"Evento {tp}", m.saturadas == 0 && m.naoFinitas == 0 && m.rmsDb > -70f, $"pico {m.picoDb:0.0} dBFS");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }

    static class KxBancadaExt { public static string Also(this string s, Action<string> a) { a(s); return s; } }
}
