using System.Collections.Concurrent;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Som do motor da XJ6 gerado em tempo real: 4 cilindros em linha (virabrequim de 180°, explosão a cada
    /// meia volta, ordem 1-2-4-3), coletor 4 em 1 com ressonância, silencioso embaixo do motor,
    /// ronco de admissão e "grito" em giro alto, pipocos/estouros e o raspado de metal no asfalto.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class EngineAudio : MonoBehaviour
    {
        [System.NonSerialized] public volatile float rpm = MotoController.IdleRpm;
        [System.NonSerialized] public volatile float throttle;
        [System.NonSerialized] public volatile float scrape;   // 0..1 metal raspando no chão
        [System.NonSerialized] public volatile float master = 1f;
        [System.NonSerialized] public volatile float turbo;      // 0..1 pressão do turbo agora (assobio)
        [System.NonSerialized] public volatile float turboBar;   // turbo instalado (0 = sem turbo)
        [System.NonSerialized] public volatile float skid;       // 0..1 pneu de trás derrapando (chiado)

        // ---- caráter do motor por moto (MotoController.Configurar preenche a partir da MotoFisica) ----
        // Padrão = XJ6F (4 cilindros em linha). Cada moto troca o número de explosões por volta, o timbre e os pipocos.
        [System.NonSerialized] public float idleRpm = MotoController.IdleRpm;
        [System.NonSerialized] public float redline = MotoController.Redline;
        [System.NonSerialized] public float firesPerRev = 2f;         // 0,5 single 4T · 1 bicilíndrico · 2 quatro em linha
        [System.NonSerialized] public float[] cylAmp = { 1f, 0.9f, 0.96f, 0.86f }; // força de cada explosão do ciclo
        [System.NonSerialized] public float combTubeSec = 0.0032f;    // atraso da ressonância do coletor
        [System.NonSerialized] public float combMix = 0.42f;          // quanto do eco do coletor entra
        [System.NonSerialized] public float screamAmount = 1f;        // "grito" de giro alto (4 cil alto; single ~0)
        [System.NonSerialized] public float intakeAmount = 1f;        // ronco de admissão
        [System.NonSerialized] public float lumpiness = 0f;           // batida grossa e irregular de baixo giro
        [System.NonSerialized] public float popLevel = 0.45f;         // volume dos pipocos desta moto

        readonly ConcurrentQueue<float> pops = new ConcurrentQueue<float>();
        int sampleRate;
        double phase;
        int firing;
        float pulseAmp = 1f, smRpm = MotoController.IdleRpm, smThrottle, lp1, lp2;
        // até 4 pipocos tocando ao mesmo tempo (uma sequência rápida não corta o anterior)
        const int Voices = 4;
        readonly float[] vT = { -1f, -1f, -1f, -1f }, vAmp = new float[Voices], vHz = new float[Voices],
                         vT2 = new float[Voices], vT3 = new float[Voices], vHp = new float[Voices], vBody = new float[Voices], vBody2 = new float[Voices];
        uint rng = 0x9E3779B9u;
        // ressonância do coletor: eco curto que dá o timbre (metálico no 4 em 1, mais grave no single)
        readonly float[] comb = new float[8192];
        int combIdx;
        float pulseT = 1f, dcY, dcX, ib1, ib2, sc1, sc2, scFlutter, harmPh1, harmPh2, harmPh3, whinePh, misfire = 1f;
        // ressonador do escape: dá a "nota" afinada do motor (faz o 4-em-linha cantar em vez de só roncar)
        float svLow, svBand;

        public void QueuePop(float intensity) => pops.Enqueue(Mathf.Clamp01(intensity));

        // turbo: assobio da turbina e o "tssss" da válvula de alívio (blow-off) ao soltar o acelerador
        readonly ConcurrentQueue<float> blowOffs = new ConcurrentQueue<float>();
        float tbPh, tbSm, boT = -1f, boAmp, boLp, boHp, skSm, skPh, skLp, skMod;
        public void QueueBlowOff(float k) => blowOffs.Enqueue(Mathf.Clamp01(k));

        volatile bool spatialMul;

        /// <summary>
        /// Som 3D (moto de um amigo no modo online): toca um sinal constante que o Unity já posiciona
        /// e atenua pela distância, e o motor sintetizado é multiplicado por ele.
        /// </summary>
        public void MakeSpatial(float minDistance, float maxDistance)
        {
            var src = GetComponent<AudioSource>();
            int n = Mathf.Max(256, sampleRate);
            var clip = AudioClip.Create("kx_engine_3d", n, 1, Mathf.Max(8000, sampleRate), false);
            var ones = new float[n];
            for (int i = 0; i < n; i++) ones[i] = 1f;
            clip.SetData(ones, 0);
            src.Stop();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.spread = 30f;
            spatialMul = true;
            src.Play();
        }

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            src.clip = AudioClip.Create("kx_engine", sampleRate, 1, sampleRate, false);
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0.9f;
            src.playOnAwake = false;
            src.Play();
        }

        float Noise()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng / 4294967295f) * 2f - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (sampleRate <= 0) return;
            float targetRpm = rpm, targetTh = throttle, targetScrape = scrape;
            float inv = 1f / sampleRate;
            int frames = data.Length / channels;
            int combDelay = Mathf.Clamp(Mathf.RoundToInt(sampleRate * combTubeSec), 8, comb.Length - 1);
            float[] amps = (cylAmp != null && cylAmp.Length > 0) ? cylAmp : new[] { 1f };
            float firesRev = Mathf.Max(0.25f, firesPerRev);
            float rl = Mathf.Max(3000f, redline);

            for (int i = 0; i < frames; i++)
            {
                smRpm += (targetRpm - smRpm) * 0.0025f;
                smThrottle += (targetTh - smThrottle) * 0.0015f;
                float load = smThrottle;
                float rn = smRpm / rl;

                // explosões por volta conforme o motor: single 4T = 1 a cada 2 voltas (o "pá-pá-pá"),
                // bicilíndrico = 1 por volta, 4 em linha (virabrequim de 180°) = 2 por volta
                float fireHz = smRpm / 60f * firesRev;
                phase += fireHz * inv;
                if (phase >= 1.0)
                {
                    phase -= 1.0;
                    firing = (firing + 1) % amps.Length;
                    pulseT = 0f;
                    // single/twin: cada explosão varia mais (batida grossa e irregular de baixo giro)
                    float rough = 1f + lumpiness * 0.3f * Noise() * (1f - 0.6f * rn);
                    pulseAmp = amps[firing] * (0.9f + 0.2f * (Noise() * 0.5f + 0.5f)) * rough;
                    // sem acelerador em giro alto: combustão irregular (o "borbulhar" da desaceleração)
                    misfire = (load < 0.05f && smRpm > rl * 0.3f && Noise() > 0.55f) ? 0.35f : 1f;
                }
                pulseT += inv;

                // pulso de escape com duração em tempo real (~3 ms): o timbre não muda com o giro, só a nota.
                // Cilindro grande (single/twin) esvazia mais devagar: pulso mais longo e mais grosso.
                float tau = (0.0022f + 0.0016f * (1f - rn)) * (1f + lumpiness * 0.8f);
                float pulse = Mathf.Exp(-pulseT / tau) * (1f + 0.6f * load) - 0.25f;
                float raw = pulse * pulseAmp * misfire * (0.45f + 0.75f * load);
                raw += Noise() * (0.03f + 0.22f * load) * Mathf.Exp(-pulseT / 0.004f);

                // coletor: eco curto (comprimento e força por moto)
                float y = raw + comb[(combIdx - combDelay + comb.Length) % comb.Length] * combMix;
                comb[combIdx] = y;
                combIdx = (combIdx + 1) % comb.Length;

                // nota afinada do escape: um ressonador na frequência das explosões (fireHz) dá a "nota" do motor
                // — é o que faz um 4-em-linha cantar e um single bater grave, em vez de só chiado. Q baixo, sem apito.
                float fc = Mathf.Clamp(fireHz, 30f, sampleRate * 0.18f);
                float fsv = 2f * Mathf.Sin(Mathf.PI * fc * inv);
                svLow += fsv * svBand;
                float svHi = y - svLow - 0.5f * svBand;
                svBand += fsv * svHi;
                float note = svBand * (0.3f + 0.5f * rn) * (0.45f + 0.55f * load) * 0.3f;

                // silencioso: abre com acelerador e giro
                float cutoff = 380f + smRpm * 0.13f + load * 2200f;
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff * inv);
                lp1 += (y - lp1) * a;
                lp2 += (lp1 - lp2) * a;
                float exhaustSnd = lp2 * (0.9f + 0.3f * load) + note;

                // "grito" de giro alto: harmônicos da explosão (forte no 4 em linha, quase nulo no single).
                // 3 harmônicos (1x, 2x, 3x) dão o timbre metálico agudo do sportbike no giro.
                harmPh1 += fireHz * inv; if (harmPh1 > 1f) harmPh1 -= 1f;
                harmPh2 += fireHz * 2f * inv; if (harmPh2 > 1f) harmPh2 -= 1f;
                harmPh3 += fireHz * 3f * inv; if (harmPh3 > 1f) harmPh3 -= 1f;
                float scream = (Mathf.Sin(harmPh1 * 6.2831853f) * 0.55f + Mathf.Sin(harmPh2 * 6.2831853f) * 0.30f
                               + Mathf.Sin(harmPh3 * 6.2831853f) * 0.15f)
                               * Mathf.Clamp01((rn - 0.35f) * 1.6f) * (0.05f + 0.13f * load) * screamAmount;

                // admissão (caixa do filtro): chiado grave-médio que cresce com acelerador
                float nz = Noise();
                float ic = 1f - Mathf.Exp(-2f * Mathf.PI * (900f + smRpm * 0.15f) * inv);
                ib1 += (nz - ib1) * ic; ib2 += (ib1 - ib2) * ic;
                float intake = (ib1 - ib2) * load * rn * 0.9f * intakeAmount;

                // ruído mecânico (corrente de comando / câmbio)
                whinePh += smRpm / 60f * 3.1f * inv; if (whinePh > 1f) whinePh -= 1f;
                float whine = Mathf.Sin(whinePh * 6.2831853f) * 0.012f * rn;

                float s = (exhaustSnd + scream + intake + whine) * 0.95f;
                // tira o nível contínuo (DC) para sobrar volume para os estouros
                float dcOut = s - dcX + 0.995f * dcY; dcX = s; dcY = dcOut; s = dcOut;

                // metal raspando no asfalto
                if (targetScrape > 0.001f || sc1 != 0f)
                {
                    float sn = Noise();
                    float hc = 1f - Mathf.Exp(-2f * Mathf.PI * 4500f * inv);
                    sc1 += (sn - sc1) * hc;
                    float hi = sn - sc1;                     // passa-alta: chiado do metal
                    scFlutter += (Mathf.Abs(Noise()) - scFlutter) * 0.004f;
                    sc2 += (targetScrape - sc2) * 0.002f;
                    s += hi * sc2 * (0.35f + 0.9f * scFlutter);
                    if (sc2 < 0.0005f && targetScrape <= 0.001f) { sc1 = 0f; sc2 = 0f; }
                }

                // pipoco/estouro: estalos secos + corpo médio + "tum" grave
                if (pops.TryPeek(out _))
                {
                    for (int v = 0; v < Voices; v++)
                    {
                        if (vT[v] >= 0f) continue;
                        if (!pops.TryDequeue(out float amp)) break;
                        vT[v] = 0f;
                        vAmp[v] = amp;
                        vHz[v] = 52f + (Noise() * 0.5f + 0.5f) * 30f;          // grave de 52 a 82 Hz
                        vT2[v] = 0.006f + (Noise() * 0.5f + 0.5f) * 0.008f;     // 2º estalo
                        vT3[v] = amp > 0.85f ? vT2[v] + 0.01f + (Noise() * 0.5f + 0.5f) * 0.012f : 99f; // 3º só no estouro
                        vHp[v] = 0f; vBody[v] = 0f; vBody2[v] = 0f;
                    }
                }
                for (int v = 0; v < Voices; v++)
                {
                    float t = vT[v];
                    if (t < 0f) continue;
                    float A = vAmp[v];
                    bool bang = A > 0.85f;
                    float n = Noise();
                    // ruído "seco": passa-alta simples (diferença) para o estalo
                    float crackNoise = n - vHp[v]; vHp[v] = n;
                    float crack = crackNoise * (Mathf.Exp(-t / 0.004f)
                                  + 0.7f * (t >= vT2[v] ? Mathf.Exp(-(t - vT2[v]) / 0.004f) : 0f)
                                  + 0.55f * (t >= vT3[v] ? Mathf.Exp(-(t - vT3[v]) / 0.005f) : 0f));
                    // corpo: ruído filtrado em volta de ~500 Hz
                    vBody[v] += (n - vBody[v]) * 0.12f;
                    vBody2[v] += (vBody[v] - vBody2[v]) * 0.12f;
                    float body = (vBody[v] - vBody2[v]) * 6f * Mathf.Exp(-t / (bang ? 0.035f : 0.022f));
                    // grave com a frequência caindo (pressão saindo do cano)
                    float hz = vHz[v] * (1f - 0.35f * Mathf.Clamp01(t / 0.12f));
                    float thump = Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t / (bang ? 0.09f : 0.045f));
                    // pipocos reais, não exagerados: estalo seco + um corpo/grave contidos
                    s += A * (crack * (bang ? 1.5f : 1.0f) + body * 0.6f + thump * (bang ? 1.1f : 0.6f));
                    vT[v] = t + inv;
                    if (vT[v] > (bang ? 0.35f : 0.2f)) vT[v] = -1f;
                }

                // turbo: assobio que sobe com a pressão (a turbina gira a mais de 100 mil rpm)
                float tbTarget = turboBar > 0f ? turbo : 0f;
                tbSm += (tbTarget - tbSm) * 0.0008f;
                if (tbSm > 0.002f)
                {
                    tbPh += (2600f + 5200f * tbSm) * inv; if (tbPh > 1f) tbPh -= 1f;
                    s += Mathf.Sin(tbPh * 6.2831853f) * tbSm * (0.03f + 0.04f * turboBar) * (0.6f + 0.4f * smThrottle);
                }
                if (boT < 0f && blowOffs.TryDequeue(out float bo)) { boT = 0f; boAmp = bo; }
                if (boT >= 0f)
                {
                    // chiado agudo que cai: ar saindo pela válvula
                    float bn = Noise();
                    boLp += (bn - boLp) * 0.35f;
                    float hiss = bn - boLp;
                    boHp += (hiss - boHp) * 0.5f;
                    float env = Mathf.Exp(-boT / 0.16f) * Mathf.Clamp01(boT / 0.01f);
                    s += boHp * env * boAmp * 0.55f;
                    boT += inv;
                    if (boT > 0.7f) boT = -1f;
                }

                // pneu derrapando no asfalto: chiado tonal que oscila
                skSm += (skid - skSm) * 0.0015f;
                if (skSm > 0.002f)
                {
                    float sn = Noise();
                    skLp += (sn - skLp) * 0.08f;
                    skMod += (Mathf.Abs(Noise()) - skMod) * 0.0008f;
                    skPh += (780f + 260f * skMod + 90f * skLp) * inv; if (skPh > 1f) skPh -= 1f;
                    float tone = Mathf.Sin(skPh * 6.2831853f) * (0.6f + 0.4f * skMod);
                    s += (tone * 0.16f + (sn - skLp) * 0.05f) * skSm;
                }

                s = s / (1f + Mathf.Abs(s)); // saturação suave
                s *= master;
                if (spatialMul) for (int c = 0; c < channels; c++) data[i * channels + c] *= s;   // já vem posicionado em 3D
                else for (int c = 0; c < channels; c++) data[i * channels + c] = s;
            }
        }
    }
}
