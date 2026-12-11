using System.Collections.Concurrent;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Síntese autoral por eventos de combustão, coletor e silencioso. A cadência pertence
    /// ao motor; a equalização e o amortecimento pertencem ao escape. Não usa gravações de terceiros.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class EngineAudio : MonoBehaviour
    {
        [System.NonSerialized] public volatile float rpm = MotoController.IdleRpm;
        [System.NonSerialized] public volatile float throttle;
        [System.NonSerialized] public volatile float scrape;   // 0..1 peça raspando no chão
        [System.NonSerialized] public volatile float scrapeTom=1f; // 0 plástico (grave, abafado) .. 1 metal (chiado agudo)
        [System.NonSerialized] public volatile float master = 1f;
        [System.NonSerialized] public volatile float turbo;      // 0..1 pressão do turbo agora (assobio)
        [System.NonSerialized] public volatile float turboBar;   // turbo instalado (0 = sem turbo)
        [System.NonSerialized] public volatile float skid;       // 0..1 pneu de trás derrapando (chiado)
        [System.NonSerialized] public volatile bool combustao=true;
        [System.NonSerialized] public volatile float carga=1f;
        [System.NonSerialized] public volatile bool ignicaoCortada;
        /// <summary>Fator Doppler (1 = parado em relação ao ouvinte). Calculado pelo MotoSomVeiculo nas motos remotas:
        /// o clipe 3D é constante, então o Unity não consegue aplicar o Doppler; ele entra aqui na cadência.</summary>
        [System.NonSerialized] public volatile float doppler=1f;
        float smCarga=1f,smDoppler=1f;
        float ganhoIgnicao=1f;int eventosGerados,estalosExecutados;
        public int EventosGerados=>System.Threading.Volatile.Read(ref eventosGerados);
        public int EstalosExecutados=>System.Threading.Volatile.Read(ref estalosExecutados);
        sealed class MotorDsp
        {
            public readonly MotoSomPerfis.Motor motor;
            public readonly float idle,tubo,mix,grito,admissao,aspereza;
            public readonly float[] amplitudes;
            public readonly int geracao;
            public MotorDsp(MotoFisica f,int tipo,int g)
            {
                motor=MotoSomPerfis.Para(tipo);geracao=g;idle=f.Idle;tubo=f.ColetorSeg;mix=f.ColetorMix;
                grito=f.Grito;admissao=f.Admissao;aspereza=f.Aspereza;
                amplitudes=f.CilAmp!=null&&f.CilAmp.Length>0?(float[])f.CilAmp.Clone():new[]{1f};
            }
        }
        volatile MotorDsp configuracao=new MotorDsp(MotoFisica.Para(0),0,0);
        int proximaGeracao;
        volatile MotoSomPerfis.Escape perfilEscape=MotoSomPerfis.Original;
        public int TipoMotor=>configuracao.motor.tipo;
        public string PerfilEscape=>perfilEscape.id;
        public void ConfigurarIdentidade(string nome)
        {
            ConfigurarMotor(MotoFisica.Para(MotoSomPerfis.ParaNome(nome).tipo));
        }
        public void ConfigurarMotor(MotoFisica f)
        {
            var motor=MotoSomPerfis.ParaNome(f.Nome);
            idleRpm=f.Idle;redline=f.Corte;firesPerRev=f.ExplosoesPorVolta;cylAmp=f.CilAmp;
            combTubeSec=f.ColetorSeg;combMix=f.ColetorMix;screamAmount=f.Grito;intakeAmount=f.Admissao;lumpiness=f.Aspereza;popLevel=f.PipocoNivel;
            // Uma publicação por referência: o DSP nunca combina a cadência nova
            // com amplitudes/coletor do motor anterior. A cópia ocorre fora do callback.
            configuracao=new MotorDsp(f,motor.tipo,System.Threading.Interlocked.Increment(ref proximaGeracao));
            if(perfilEscape.id=="original")perfilEscape=MotoSomPerfis.OriginalDe(motor.tipo);   // cada original tem a sua voz
            GetComponent<AudioSource>().priority=GetComponentInParent<MotoController>()?.remote==true?150:64;
        }
        public void ConfigurarEscape(string id){perfilEscape=MotoSomPerfis.ParaEscape(id,TipoMotor);}

        // ---- caráter do motor por moto (MotoController.Configurar preenche a partir da MotoFisica) ----
        // Padrão = XJ6F (4 cilindros em linha). Cada moto troca o número de explosões por volta, o timbre e os pipocos.
        [System.NonSerialized] public float idleRpm = MotoController.IdleRpm;
        [System.NonSerialized] public volatile float redline = MotoController.Redline;
        [System.NonSerialized] public float firesPerRev = 2f;         // 0,5 single 4T · 1 bicilíndrico · 2 quatro em linha
        [System.NonSerialized] public float[] cylAmp = { 1f, 0.9f, 0.96f, 0.86f }; // força de cada explosão do ciclo
        [System.NonSerialized] public float combTubeSec = 0.0032f;    // atraso da ressonância do coletor
        [System.NonSerialized] public float combMix = 0.42f;          // quanto do eco do coletor entra
        [System.NonSerialized] public float screamAmount = 1f;        // "grito" de giro alto (4 cil alto; single ~0)
        [System.NonSerialized] public float intakeAmount = 1f;        // ronco de admissão
        [System.NonSerialized] public float lumpiness = 0f;           // batida grossa e irregular de baixo giro
        [System.NonSerialized] public float popLevel = 0.45f;         // volume dos pipocos desta moto

        readonly struct Estalo {public readonly float amplitude;public readonly int geracao;public Estalo(float a,int g){amplitude=a;geracao=g;}}
        readonly ConcurrentQueue<Estalo> pops = new ConcurrentQueue<Estalo>();
        const int MaxPopsPendentes=4;int popsPendentes;
        public int EstalosPendentes=>System.Threading.Volatile.Read(ref popsPendentes);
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
        float pulseT = 1f, dcY, dcX, fimDcY,fimDcX,ib1, ib2, sc1, sc2, scFlutter, misfire = 1f;
        // ressonador do escape: dá a "nota" afinada do motor (faz o 4-em-linha cantar em vez de só roncar)
        float svLow, svBand, corpoLow,corpoBand;
        float soproCombustao;

        public void QueuePop(float intensity)
        {
            if(!float.IsFinite(intensity)||intensity<=0f)return;
            if(System.Threading.Interlocked.Increment(ref popsPendentes)>MaxPopsPendentes){System.Threading.Interlocked.Decrement(ref popsPendentes);return;}
            pops.Enqueue(new Estalo(Mathf.Clamp01(intensity),configuracao.geracao));
        }

        // turbo: o desempenho (torque/boost, em MotoMods) continua; o SOM da turbina e da válvula de alívio
        // foi removido a pedido — a identidade sonora é só motor + escape, mesmo com turbo instalado.
        // turbo/turboBar continuam públicos (MotoMods os preenche) mas não geram mais áudio; QueueBlowOff é no-op.
        float skSm, skPh, skLp, skMod;
        public void QueueBlowOff(float k) { }

        volatile bool spatialMul;
        AudioClip clipProprio;
        float somGrave=.95f,somMedio=.83f,somAgudo=.55f,somAbertura=.28f,somRessonancia=.65f,somGanho=.92f,smMaster=1f,partida=-1f;
        bool estavaLigado=true;double faseArranque;int geracaoAnterior=-1;
        float troca=1f,amostraTroca,ultimaAmostra;
        // cano aberto: uma linha de atraso por banco de cilindros (onda até a boca e de volta)
        readonly float[] tuboA=new float[2048],tuboB=new float[2048];int tuboIdx;
        float somCano,voltaA,voltaB,pulsoAntes,graveBoca,radiado,jato,asperoLp,somAspero,trancoCano=1f;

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
            if(clipProprio!=null)Destroy(clipProprio);clipProprio=clip;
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
            sampleRate = Mathf.Max(8000,AudioSettings.outputSampleRate);
            var src = GetComponent<AudioSource>();
            src.clip = AudioClip.Create("kx_engine", sampleRate, 1, sampleRate, false);
            clipProprio=src.clip;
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
            if (sampleRate <= 0||channels<=0) return;
            var config=configuracao;var motor=config.motor;
            float targetRpm = float.IsFinite(rpm)?Mathf.Max(0,rpm):smRpm, targetTh = float.IsFinite(throttle)?Mathf.Clamp01(throttle):0, targetScrape = float.IsFinite(scrape)?Mathf.Clamp01(scrape):0;
            float inv = 1f / sampleRate;
            int frames = data.Length / channels;
            int combDelay = Mathf.Clamp(Mathf.RoundToInt(sampleRate * config.tubo), 8, comb.Length - 1);
            float[] amps = config.amplitudes;
            float firesRev=motor.intervalos.Length*.5f;
            float rl = float.IsFinite(redline)?Mathf.Max(3000f, redline):14000f;targetRpm=Mathf.Min(targetRpm,rl*1.15f);
            float targetCarga=float.IsFinite(carga)?Mathf.Clamp01(carga):.5f,targetMaster=float.IsFinite(master)?Mathf.Clamp01(master):0;
            bool corteIgnicao=ignicaoCortada;float igSobe=1f-Mathf.Exp(-inv/.009f),igDesce=1f-Mathf.Exp(-inv/.0035f);
            var escape=perfilEscape;float estilo=1f-Mathf.Exp(-inv/.045f),rampa=1f-Mathf.Exp(-inv/.012f);
            float alvoDoppler=float.IsFinite(doppler)?Mathf.Clamp(doppler,.8f,1.25f):1f;
            float rpmFiltro=1f-Mathf.Exp(-inv/.010f),gasFiltro=1f-Mathf.Exp(-inv/.016f),cargaFiltro=1f-Mathf.Exp(-inv/.025f);
            float dcFiltro=Mathf.Exp(-2f*Mathf.PI*18f*inv);
            float dcFinal=Mathf.Exp(-2f*Mathf.PI*12f*inv);
            float filtroEstalo=1f-Mathf.Exp(-2f*Mathf.PI*950f*inv);
            float corpoHz=125f*Mathf.Sqrt(250f/Mathf.Max(80f,motor.cilindrada/motor.cilindros));
            float corpoF=2f*Mathf.Sin(Mathf.PI*Mathf.Clamp(corpoHz,70f,220f)*inv);
            float tuboF=2f*Mathf.Sin(Mathf.PI*(340f+motor.metal*125f)*inv);
            if(geracaoAnterior!=config.geracao)
            {
                geracaoAnterior=config.geracao;phase=0;firing=0;pulseT=1f;smRpm=targetRpm;
                System.Array.Clear(comb,0,comb.Length);combIdx=0;System.Array.Clear(tuboA,0,tuboA.Length);System.Array.Clear(tuboB,0,tuboB.Length);voltaA=voltaB=graveBoca=radiado=jato=asperoLp=pulsoAntes=0f;svLow=svBand=corpoLow=corpoBand=0;lp1=lp2=dcX=dcY=fimDcX=fimDcY=ib1=ib2=soproCombustao=0;
                for(int v=0;v<Voices;v++)vT[v]=-1f;
                amostraTroca=ultimaAmostra;troca=0;partida=-1f;
            }
            // Som de arranque SÓ quando o motor realmente pega do zero (giro bem abaixo da lenta).
            // Antes qualquer piscada de combustao (stall curto, combustível, pickup) replicava o "vrum"
            // de partida no meio da manobra e soava como se o motor reiniciasse.
            // ---- cano aberto
            int nTubo=tuboA.Length,atrasoA=Mathf.Clamp(Mathf.RoundToInt(escape.ida*sampleRate),4,nTubo-1),atrasoB=escape.ida2>0f?Mathf.Clamp(Mathf.RoundToInt(escape.ida2*sampleRate),4,nTubo-1):0;
            float perdaTubo=1f-Mathf.Exp(-2f*Mathf.PI*(2100f+1500f*escape.agudo)*inv),cortaGrave=1f-Mathf.Exp(-2f*Mathf.PI*300f*inv),jatoF=1f-Mathf.Exp(-2f*Mathf.PI*2600f*inv),asperoF=1f-Mathf.Exp(-2f*Mathf.PI*5200f*inv);
            bool ligado=combustao;if(ligado&&!estavaLigado&&smRpm<config.idle*0.6f)partida=0f;estavaLigado=ligado;

            // Eventos são executados agora. Uma rajada nunca vira uma fila de estouros tocando segundos
            // depois que o jogador já saiu do corte; se necessário, reaproveita a cauda mais antiga.
            for(int evento=0;evento<MaxPopsPendentes&&pops.TryDequeue(out Estalo estalo);evento++)
            {
                System.Threading.Interlocked.Decrement(ref popsPendentes);if(estalo.geracao!=config.geracao||!ligado)continue;
                float amp=estalo.amplitude;int voz=0;
                estalosExecutados++;
                for(int v=0;v<Voices;v++){if(vT[v]<0f){voz=v;break;}if(vT[v]>vT[voz])voz=v;}
                vT[voz]=0;vAmp[voz]=amp;vHz[voz]=Mathf.Clamp(125f*Mathf.Sqrt(250f/(motor.cilindrada/motor.cilindros)),85f,210f)+(Noise()*.5f+.5f)*12f;
                vT2[voz]=.006f+(Noise()*.5f+.5f)*.008f;vT3[voz]=amp>.85f?vT2[voz]+.01f+(Noise()*.5f+.5f)*.012f:99f;
                vHp[voz]=vBody[voz]=vBody2[voz]=0f;
            }

            for (int i = 0; i < frames; i++)
            {
                smRpm += (targetRpm - smRpm) * rpmFiltro;
                smThrottle += (targetTh - smThrottle) * gasFiltro;
                smCarga+=(targetCarga-smCarga)*cargaFiltro;float load = smThrottle*(.3f+.7f*smCarga);
                float rn = smRpm / rl;
                somGrave+=(escape.grave-somGrave)*estilo;somMedio+=(escape.medio-somMedio)*estilo;somAgudo+=(escape.agudo-somAgudo)*estilo;
                somAbertura+=(escape.abertura-somAbertura)*estilo;somRessonancia+=(escape.ressonancia-somRessonancia)*estilo;somGanho+=(escape.ganho-somGanho)*estilo;somCano+=(escape.cano-somCano)*estilo;somAspero+=(escape.aspero-somAspero)*estilo;smMaster+=(targetMaster-smMaster)*rampa;

                // explosões por volta conforme o motor: single 4T = 1 a cada 2 voltas (o "pá-pá-pá"),
                // bicilíndrico = 1 por volta, 4 em linha (virabrequim de 180°) = 2 por volta
                smDoppler+=(alvoDoppler-smDoppler)*cargaFiltro;
                float fireHz = smRpm*smDoppler / 60f * firesRev;
                phase += smRpm*smDoppler*6f*inv;
                if (phase >= motor.Intervalo(firing))
                {
                    phase -= motor.Intervalo(firing);
                    firing = (firing + 1) % motor.intervalos.Length;
                    pulseT = 0f;
                    if(ligado&&!corteIgnicao)eventosGerados++;
                    // single/twin: cada explosão varia mais (batida grossa e irregular de baixo giro)
                    float rough = 1f + config.aspereza * 0.12f * Noise() * (1f - 0.6f * rn);
                    pulseAmp = amps[firing%amps.Length] * (0.96f + 0.08f * (Noise() * 0.5f + 0.5f)) * rough;
                    // sem acelerador em giro alto: combustão irregular (o "borbulhar" da desaceleração)
                    misfire = (load < 0.05f && smRpm > rl * 0.3f && Noise() > 0.55f) ? 0.35f : 1f;
                    // sem silencioso nada alisa a diferença entre uma queima e outra: mão fechada fica grossa e falhada
                    trancoCano = load < .06f ? .62f + .55f * (Noise() * .5f + .5f) : .94f + .12f * (Noise() * .5f + .5f);
                }
                pulseT += inv;

                // pulso de escape com duração em tempo real (~3 ms): o timbre não muda com o giro, só a nota.
                // Cilindro grande (single/twin) esvazia mais devagar: pulso mais longo e mais grosso.
                float tau = (0.0015f + 0.0014f * (1f - Mathf.Clamp01(rn))) * (1f + config.aspereza * 0.5f)*motor.pulso;
                // Frente de pressão arredondada e cauda grave. Sem oscilador
                // senoidal independente: inclusive o metal deriva das combustões reais.
                float pulse = Mathf.Exp(-pulseT/tau)-.62f*Mathf.Exp(-pulseT/(tau*.22f));
                float raw = pulse * pulseAmp * misfire * (0.72f + 1.1f * load);
                // Turbulência curta e limitada à banda do coletor. O ruído branco contínuo antigo
                // se somava a cada explosão e virava um chiado dominante em alta rotação.
                float ar = 1f-Mathf.Exp(-2f*Mathf.PI*(650f+fireHz*1.5f)*inv);
                soproCombustao+=(Noise()-soproCombustao)*ar;
                raw += soproCombustao * (.008f+.045f*load) * Mathf.Exp(-pulseT/.0022f);
                if(!ligado)raw*=.08f;

                // coletor: eco curto (comprimento e força por moto)
                float y = raw + comb[(combIdx - combDelay + comb.Length) % comb.Length] * Mathf.Min(.48f,config.mix*(.55f+somRessonancia*.5f));
                comb[combIdx] = y;
                combIdx = (combIdx + 1) % comb.Length;

                // Ressonâncias largas do volume e do tubo; não seguem uma
                // frequência média que apagaria a pulsação 270° ou Twin Pulse.
                corpoLow+=corpoF*corpoBand;corpoBand+=corpoF*(y-corpoLow-1.3f*corpoBand);
                svLow+=tuboF*svBand;svBand+=tuboF*(y-svLow-1.25f*svBand);
                float corpo=corpoBand*(.42f+.18f*load)*somGrave;
                float textura=svBand*(.12f+.18f*rn)*somMedio;

                // silencioso: abre com acelerador e giro
                float cutoff = (340f+smRpm*.12f+load*2000f)*(.65f+somAbertura*.95f);
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff * inv);
                lp1 += (y - lp1) * a;
                lp2 += (lp1 - lp2) * a;
                float baixo=lp2,medio=lp1-lp2,alto=y-lp1;
                float faixaMedia=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.65f,rn));float faixaAlta=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,.95f,rn));
                float exhaustSnd = (baixo*somGrave*1.2f+medio*somMedio*(.65f+.6f*faixaMedia)+alto*somAgudo*faixaAlta*.14f)*(0.9f+0.3f*load)+corpo+textura;

                // Sem silencioso: o pulso corre o tubo, sai pela boca e uma parte volta invertida (onda de rarefação). A boca
                // irradia muito mais o médio e o agudo do que o grave, e com carga a frente de pressão empina e racha.
                if(somCano>.001f)
                {
                    int ia=tuboIdx-atrasoA;if(ia<0)ia+=nTubo;
                    // sem abafador o pulso chega inteiro à boca: subida mais seca que a do caminho com silencioso
                    float seco=(Mathf.Exp(-pulseT/(tau*.80f))-.86f*Mathf.Exp(-pulseT/(tau*.07f)))*pulseAmp*misfire*(.62f+1.15f*load);if(!ligado)seco*=.08f;
                    float fonte=(raw*.35f+seco*.85f)*trancoCano;bool segundo=atrasoB>0&&(firing&1)==1;
                    voltaA+=(tuboA[ia]-voltaA)*perdaTubo;float ondaA=(segundo?fonte*.16f:fonte)-escape.reflexao*voltaA;tuboA[tuboIdx]=ondaA;float onda=ondaA;
                    if(atrasoB>0)
                    {
                        int ib=tuboIdx-atrasoB;if(ib<0)ib+=nTubo;
                        voltaB+=(tuboB[ib]-voltaB)*perdaTubo;float ondaB=(segundo?fonte:fonte*.16f)-escape.reflexao*voltaB;tuboB[tuboIdx]=ondaB;onda+=ondaB;
                    }
                    if(++tuboIdx>=nTubo)tuboIdx=0;
                    graveBoca+=(onda-graveBoca)*cortaGrave;radiado=onda-graveBoca;
                    float subida=Mathf.Max(0f,onda-pulsoAntes);pulsoAntes=onda;                       // só a frente que sobe
                    float forca=load*(.35f+.65f*Mathf.Clamp01(rn*1.15f));
                    asperoLp+=(subida*(1f+.9f*Noise())-asperoLp)*asperoF;
                    float nj=Noise();jato+=(nj-jato)*jatoF;
                    float sCano=graveBoca*(.80f+.40f*(1f-rn))*somGrave+radiado*(1.15f+.45f*rn)*somMedio+asperoLp*(1.6f+7.5f*forca)*somAspero*somAgudo+(nj-jato)*Mathf.Exp(-pulseT/.0016f)*(.02f+.14f*forca)*somAgudo;
                    exhaustSnd=Mathf.Lerp(exhaustSnd,sCano*.98f,somCano);
                }

                // Textura de alta rotação derivada do pulso filtrado, sem tons
                // artificiais sobrepostos à cadência do motor.
                float scream=medio*Mathf.Clamp01((rn-.35f)*1.6f)*(.04f+.12f*load)*config.grito*motor.metal*somAgudo;

                // admissão (caixa do filtro): chiado grave-médio que cresce com acelerador
                float nz = Noise();
                float ic = 1f - Mathf.Exp(-2f * Mathf.PI * (420f + smRpm * 0.045f) * inv);
                ib1 += (nz - ib1) * ic; ib2 += (ib1 - ib2) * ic;
                float intake = (ib1 - ib2) * load * rn * .14f * config.admissao * (.25f+.75f*Mathf.Exp(-pulseT/.003f));

                // ruído mecânico (corrente de comando / câmbio)
                float whine=(ib1-ib2)*.007f*rn*motor.mecanico;

                // Corte de ignição com envelope assimétrico: cai seco (~3,5 ms, dá o "ta" do corte) e
                // VOLTA suave (~9 ms) para não estalar na retomada do acelerador. É este envelope — e só ele —
                // que faz o som do corte; o throttle do áudio não é mais zerado junto (evita a dupla modulação
                // que picotava o som no corte com a embreagem puxada).
                float alvoIg=(ligado&&!corteIgnicao)?1f:0f;
                ganhoIgnicao+=(alvoIg-ganhoIgnicao)*(alvoIg>ganhoIgnicao?igSobe:igDesce);
                float s = ((exhaustSnd + scream)*ganhoIgnicao + intake + whine) * .95f*somGanho;
                if(partida>=0f){faseArranque+=(18f+motor.cilindros*5f)*inv;s+=(Mathf.Sin((float)faseArranque*6.2831853f)*.06f+Noise()*.018f)*Mathf.Exp(-partida/.16f);partida+=inv;if(partida>.65f)partida=-1f;}
                // tira o nível contínuo (DC) para sobrar volume para os estouros
                float dcOut = s - dcX + dcFiltro * dcY; dcX = s; dcY = dcOut; s = dcOut;

                // metal raspando no asfalto
                if (targetScrape > 0.001f || sc1 != 0f)
                {
                    float sn = Noise();
                    float tomR = Mathf.Clamp01(scrapeTom);
                    float hc = 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Lerp(1100f, 4500f, tomR) * inv);
                    sc1 += (sn - sc1) * hc;
                    float hi = Mathf.Lerp(sc1 * 1.7f, sn - sc1, tomR);   // metal: passa-alta (chiado); plástico: ronco abafado
                    scFlutter += (Mathf.Abs(Noise()) - scFlutter) * 0.004f;
                    sc2 += (targetScrape - sc2) * 0.002f;
                    s += hi * sc2 * (0.35f + 0.9f * scFlutter);
                    if (sc2 < 0.0005f && targetScrape <= 0.001f) { sc1 = 0f; sc2 = 0f; }
                }

                // pipoco/estouro: estalos secos + corpo médio + "tum" grave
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
                    vBody[v] += (n - vBody[v]) * filtroEstalo;
                    vBody2[v] += (vBody[v] - vBody2[v]) * filtroEstalo;
                    float body = (vBody[v] - vBody2[v]) * 6f * Mathf.Exp(-t / (bang ? 0.035f : 0.022f));
                    // grave com a frequência caindo (pressão saindo do cano)
                    float hz = vHz[v] * (1f - 0.35f * Mathf.Clamp01(t / 0.12f));
                    float thump = Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t / (bang ? 0.09f : 0.045f));
                    // pipocos reais, não exagerados: estalo seco + um corpo/grave contidos
                    s += A * (crack*(bang?.85f:.55f)*somAgudo*(.3f+.7f*somAbertura)+body*.65f*somMedio+thump*(bang?.65f:.42f)*somGrave);
                    vT[v] = t + inv;
                    if (vT[v] > (bang ? 0.35f : 0.2f)) vT[v] = -1f;
                }

                // (som do turbo removido: sem assobio de turbina e sem blow-off; o desempenho segue intacto)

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
                // A saturação assimétrica dos pulsos pode recriar DC, mesmo
                // depois do filtro anterior. Bloquear após a não linearidade.
                float semDc=s-fimDcX+dcFinal*fimDcY;fimDcX=s;fimDcY=semDc;s=semDc;
                s *= smMaster;
                troca=Mathf.Min(1f,troca+inv/.025f);float transicao=troca*troca*(3f-2f*troca);
                s=Mathf.Lerp(amostraTroca,s,transicao);ultimaAmostra=s;
                if (spatialMul) for (int c = 0; c < channels; c++) data[i * channels + c] *= s;   // já vem posicionado em 3D
                else for (int c = 0; c < channels; c++) data[i * channels + c] = s;
            }
        }
        void OnDestroy(){if(clipProprio!=null)Destroy(clipProprio);}
#if UNITY_EDITOR
        public void PrepararRenderOffline(int taxa){GetComponent<AudioSource>().Stop();sampleRate=Mathf.Clamp(taxa,8000,96000);spatialMul=false;}
        public void RenderOffline(float[] data,int canais){OnAudioFilterRead(data,canais);}
#endif
    }
}
