using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Ficha de física, motor e som de cada moto real. O KxGame aplica a ficha certa na MotoController
    /// (MotoController.Configurar) de acordo com a moto escolhida, para que cada modelo tenha massa,
    /// curva de torque, corte de giro, marchas, caráter de som e pipocos próprios — não valores genéricos.
    ///
    /// Medidas tiradas das fichas técnicas reais (Yamaha XJ6F, Honda CG 125, Honda PCX 125, Honda CB500X,
    /// Honda CB300F Twister e BMW S1000 RR). A massa já inclui 75 kg de piloto. A geometria (entre-eixos,
    /// raio da roda, perfil do pneu) continua vindo do modelo 3D (MotoModelos/MotoCG), não daqui.
    /// </summary>
    public sealed class MotoFisica
    {
        public string Nome;

        // ---- chassi / aderência ----
        public float Massa = 290f;          // moto + 75 kg de piloto (kg)
        public float GripMu = 1.10f;        // aderência do pneu no asfalto (define o quanto deita na curva)
        public float CgAltura = 0.68f;      // altura do centro de massa (grau/RL)
        public float CgTras = 0.70f;        // distância do pneu traseiro ao centro de massa
        public float FreioDiantG = 1.05f;   // freio dianteiro cheio, em "g"
        public float FreioTrasG = 0.45f;    // freio traseiro cheio, em "g"
        public float DragCdA = 0.50f;       // Cd·A (área frontal × coeficiente): define a velocidade final
        // Suspensão e resposta: calibrações do jogo, não medições de fábrica.
        public float FrequenciaFrente = 1.95f, FrequenciaTras = 2.05f;
        // Frações do crítico (mola + massa suspensa do eixo); o amortecedor é digressivo (SuspensaoFisica).
        // 0,35/0,55: valores de rua com a roda separada do chassi (MotoSuspensao); 0,5/0,68 lançavam o chassi.
        public float AmortCompressao = 0.35f, AmortRetorno = 0.55f;
        public float CursoFrente = 0.13f, CursoTras = 0.13f;
        public float Agilidade = 1.10f;
        // ---- grau (GrauFisica) ----
        // Raio de giração, amortecimento e inércia do motor são calibrações de simulação por categoria.
        // Não foram medidos nestas motos; não confundir com os dados de ficha técnica acima.
        public float RaioGiro = 0.45f;      // raio de giração em arfagem (moto + piloto), m: maior = grau mais lento
        public float AmortGrau = 1.6f;      // amortecimento do grau (1/s): braços do piloto, pneu e suspensão traseira
        public float PuxadaGrau = 1f;       // externalLiftScale do perfil PG2; calibração das motos fortes

        // ---- motor ----
        public float Idle = 1300f;          // marcha lenta (rpm)
        public float Corte = 11650f;        // corte de giro / redline (rpm)
        public float EngBrakeK = 1.0f;      // força do freio-motor (singles grandes seguram mais; scooter quase nada)
        public Vector2[] Torque;            // curva (rpm, Nm) em ordem crescente de rpm

        // ---- transmissão ----
        public float[] Marchas = { 2.846f, 1.947f, 1.556f, 1.333f, 1.190f, 1.083f };
        public float Primaria = 1.708f;
        public float Final = 2.813f;
        public float EmbreagemNm = 140f;    // torque que a embreagem passa quando solta seca (tranco)
        public float InerciaMotor = 0.045f; // inércia do virabrequim + volante + embreagem (kg·m², no virabrequim):
                                            // define quanto dura o tranco quando a embreagem é solta com giro alto
        public bool Cvt;                    // câmbio automático contínuo (scooter): sem marcha nem embreagem manual
        public float CvtRelacaoLargada = 28f; // relação total na largada (torque alto, baixa velocidade)
        public float CvtRelacaoTopo = 6.5f;   // relação total na velocidade máxima
        public float CvtGiroPotencia = 0.80f; // fração do corte onde o motor fica preso na aceleração plena

        // ---- som do motor (EngineAudio) ----
        public float ExplosoesPorVolta = 2f; // 0,5 = monocilíndrico 4T · 1 = bicilíndrico · 2 = 4 em linha
        public float[] CilAmp = { 1f, 0.9f, 0.96f, 0.86f }; // amplitude de cada explosão do ciclo
        public float ColetorSeg = 0.0032f;   // atraso da ressonância do coletor (timbre metálico)
        public float ColetorMix = 0.42f;      // quanto do eco do coletor entra
        public float Grito = 1.0f;            // "grito" dos harmônicos em giro alto (4 em linha alto; single ~0)
        public float Admissao = 1.0f;         // ronco de admissão
        public float Aspereza = 0.0f;         // batida grossa de baixo giro (single/twin lumpy; 4cil liso)

        // ---- camada de veículo (MotoSomVeiculo) e eletrônica de câmbio ----
        public bool Quickshifter;           // troca para cima sem embreagem com corte de ignição eletrônico
        public bool Autoblip;               // redução sem embreagem com acelerada automática (blipper)
        public float ProtecaoVento = .3f;   // 0 = naked sem bolha · 1 = carenagem integral (vento no capacete)
        public int CoroaDentes = 45;        // dentes da coroa: frequência de engrenamento da corrente
        public float Cravos = 0f;           // 0 = pneu de rua liso · 1 = cravo off-road (zumbido dos blocos)
        public bool ArrefecimentoLiquido = true; // ventoinha do radiador
        public bool Abs = true;
        /// <summary>CBS (freio combinado): fração do freio dianteiro que o pedal traseiro também aciona. 0 = freios independentes.</summary>
        public float Cbs = 0f;
        /// <summary>Giro a mais na marcha lenta com o motor frio (injeção enriquece e abre o ar); some até 60 °C. 0 = não modelado.</summary>
        public float LentaFria = 0f;

        // ---- pipocos / estouros no escapamento ----
        public float PipocoNivel = 0.45f;    // volume/frequência geral (0 = não pipoca; 125 quase não pipoca)

        /// <summary>Torque (Nm) interpolado na curva real da moto.</summary>
        public float TorqueEm(float rpm)
        {
            var c = Torque;
            if (c == null || c.Length == 0) return 40f;
            if (rpm <= c[0].x) return c[0].y;
            if (rpm >= c[c.Length - 1].x) return c[c.Length - 1].y;
            for (int i = 1; i < c.Length; i++)
                if (rpm <= c[i].x)
                {
                    float t = (rpm - c[i - 1].x) / Mathf.Max(1f, c[i].x - c[i - 1].x);
                    return Mathf.Lerp(c[i - 1].y, c[i].y, t);
                }
            return c[c.Length - 1].y;
        }

        // ------------------------------------------------------------------ fichas por moto
        /// <summary>Ficha da moto pedida (índice do KxGame: 0 XJ6F, 1 CG125, 2 PCX, 3 CB500X, 4 Twister, 5 S1000RR).</summary>
        public static MotoFisica Para(int kind)
        {
            switch (kind)
            {
                case KxGame.MotoCG125: return CG125();
                case KxGame.PrimeiraFicha + 0: return PCX();
                case KxGame.PrimeiraFicha + 1: return CB500X();
                case KxGame.PrimeiraFicha + 2: return Twister300();
                case KxGame.PrimeiraFicha + 3: return S1000RR();
                case 6:return Brutale();
                case 7:return AfricaTwin();
                case 8:return Streetfighter();
                case MotoCG160.Tipo:return MotoCG160.Fisica();
                default: return XJ6F();
            }
        }

        /// <summary>Ficha pela posição do modelo (mesma ordem do KxGame); mapeia pelo nome quando dá.</summary>
        public static MotoFisica PorNome(string nome)
        {
            if (string.IsNullOrEmpty(nome)) return XJ6F();
            nome = nome.ToLowerInvariant();
            if (nome.Contains("cg 160")) return MotoCG160.Fisica();
            if (nome.Contains("cg") || nome.Contains("125 ") || nome.Contains("cg 125")) return CG125();
            if (nome.Contains("pcx")) return PCX();
            if (nome.Contains("cb500") || nome.Contains("500x")) return CB500X();
            if (nome.Contains("twister") || nome.Contains("300")) return Twister300();
            if (nome.Contains("s1000") || nome.Contains("bmw")) return S1000RR();
            if(nome.Contains("brutale"))return Brutale();
            if(nome.Contains("africa")||nome.Contains("crf1100"))return AfricaTwin();
            if(nome.Contains("streetfighter"))return Streetfighter();
            return XJ6F();
        }

        // Fontes e distinção ficha/calibração: docs/MECANICA_REFERENCIAS.md.
        // Pontos intermediários de torque, massas com piloto, inércias, corte,
        // damping e centro de massa são parâmetros autorais da simulação.
        static MotoFisica Brutale()=>new MotoFisica
        {
            Nome="MV Agusta Brutale 1000 Serie Oro",Massa=274f,GripMu=1.24f,CgAltura=.60f,CgTras=.69f,
            CursoFrente=.12f,CursoTras=.12f,FrequenciaFrente=2.15f,FrequenciaTras=2.2f,Agilidade=1.17f,
            FreioDiantG=1.22f,FreioTrasG=.40f,DragCdA=.46f,RaioGiro=.45f,AmortGrau=1.5f,PuxadaGrau=.65f,
            Idle=1350f,Corte=14200f,EngBrakeK=1.08f,InerciaMotor=.043f,EmbreagemNm=165f,
            Torque=new[]{new Vector2(1350,48),new Vector2(4000,76),new Vector2(6500,94),new Vector2(9300,115.5f),new Vector2(11500,112),new Vector2(13450,108.6f),new Vector2(14200,91)},
            // Escalonamento de simulação até obter tabela primária da versão 2019;
            // não apresentado como contagem de dentes medida no exemplar real.
            Marchas=new[]{2.69f,2.06f,1.68f,1.45f,1.30f,1.19f},Primaria=1.75f,Final=2.76f,
            ExplosoesPorVolta=2,CilAmp=new[]{1f,.95f,.98f,.92f},ColetorSeg=.0035f,ColetorMix=.36f,Grito=.85f,Admissao=1.08f,Aspereza=.06f,PipocoNivel=.4f,
            Quickshifter=true,Autoblip=true,ProtecaoVento=.12f,CoroaDentes=41
        };
        static MotoFisica AfricaTwin()=>new MotoFisica
        {
            Nome="Honda Africa Twin CRF1100L",Massa=304f,GripMu=1.06f,CgAltura=.72f,CgTras=.76f,
            CursoFrente=.23f,CursoTras=.22f,FrequenciaFrente=1.75f,FrequenciaTras=1.90f,Agilidade=1.02f,
            FreioDiantG=1.05f,FreioTrasG=.46f,DragCdA=.64f,RaioGiro=.52f,AmortGrau=1.85f,PuxadaGrau=.78f,
            Idle=1250f,Corte=8500f,EngBrakeK=1.16f,InerciaMotor=.072f,EmbreagemNm=165f,
            Torque=new[]{new Vector2(1250,53),new Vector2(2500,77),new Vector2(4000,94),new Vector2(6250,105),new Vector2(7500,95.5f),new Vector2(8500,77)},
            // Manual de seis marchas; não simula uma DCT com embreagem manual.
            Marchas=new[]{2.866f,1.888f,1.480f,1.230f,1.064f,.972f},Primaria=1.717f,Final=2.625f,
            ExplosoesPorVolta=1,CilAmp=new[]{1f,.94f},ColetorSeg=.0054f,ColetorMix=.30f,Grito=.12f,Admissao=.92f,Aspereza=.38f,PipocoNivel=.22f,
            ProtecaoVento=.62f,CoroaDentes=42,Cravos=.45f
        };
        static MotoFisica Streetfighter()=>new MotoFisica
        {
            Nome="Ducati Streetfighter V4 S",Massa=274f,GripMu=1.25f,CgAltura=.60f,CgTras=.70f,
            CursoFrente=.12f,CursoTras=.13f,FrequenciaFrente=2.1f,FrequenciaTras=2.3f,Agilidade=1.16f,
            FreioDiantG=1.25f,FreioTrasG=.41f,DragCdA=.47f,RaioGiro=.45f,AmortGrau=1.5f,PuxadaGrau=.65f,
            Idle=1350f,Corte=14500f,EngBrakeK=1.14f,InerciaMotor=.046f,EmbreagemNm=180f,
            Torque=new[]{new Vector2(1350,50),new Vector2(4000,80),new Vector2(6500,103),new Vector2(9500,123),new Vector2(11500,120),new Vector2(13000,112.4f),new Vector2(14500,91)},
            Marchas=new[]{38f/14,36f/17,33f/19,32f/21,30f/22,30f/24},Primaria=1.8f,Final=42f/15,
            ExplosoesPorVolta=2,CilAmp=new[]{1f,.96f,1f,.94f},ColetorSeg=.0042f,ColetorMix=.34f,Grito=.52f,Admissao=1.1f,Aspereza=.19f,PipocoNivel=.44f,
            Quickshifter=true,Autoblip=true,ProtecaoVento=.18f,CoroaDentes=42
        };

        // Yamaha XJ6F — 600cc, 4 cilindros em linha, 78 cv, 59,7 Nm @ 8500, 6 marchas
        static MotoFisica XJ6F() => new MotoFisica
        {
            Nome = "Yamaha XJ6F",
            PuxadaGrau = 0.85f,
            InerciaMotor = 0.045f, // 4 cilindros 600: volante leve
            RaioGiro = 0.46f, AmortGrau = 1.6f, // 4 cilindros alto e piloto sentado ereto: inércia média
            Massa = 290f, GripMu = 1.10f, CgAltura = 0.68f, CgTras = 0.70f,
            FreioDiantG = 1.05f, FreioTrasG = 0.45f, DragCdA = 0.50f,
            Idle = 1300f, Corte = 11650f, EngBrakeK = 1.0f,
            Torque = new[] { new Vector2(1300f, 35f), new Vector2(4000f, 45f), new Vector2(6000f, 52f),
                             new Vector2(8500f, 59.7f), new Vector2(10000f, 55f), new Vector2(11650f, 46f) },
            Marchas = new[] { 2.846f, 1.947f, 1.556f, 1.333f, 1.190f, 1.083f },
            Primaria = 1.708f, Final = 2.813f, EmbreagemNm = 140f,
            ExplosoesPorVolta = 2f, CilAmp = new[] { 1f, 0.9f, 0.96f, 0.86f },
            ColetorSeg = 0.0032f, ColetorMix = 0.42f, Grito = 1.0f, Admissao = 1.0f, Aspereza = 0.0f,
            PipocoNivel = 0.50f,
            ProtecaoVento=.55f,CoroaDentes=45,
        };

        // Honda CG 125 — 124cc, monocilíndrico, ~11 cv, ~9,8 Nm @ 6500, 5 marchas
        static MotoFisica CG125() => new MotoFisica
        {
            Nome = "Honda CG 125",
            FrequenciaFrente = 2.7f, FrequenciaTras = 3.2f, CursoFrente = 0.115f, CursoTras = 0.082f, Agilidade = 1.14f,
            InerciaMotor = 0.024f, // monocilíndrico com volante pesado para o tamanho
            RaioGiro = 0.42f, AmortGrau = 1.8f, // moto leve e curta, mas o piloto pesa quase metade do conjunto
            Massa = 193f, GripMu = 0.95f, CgAltura = 0.58f, CgTras = 0.62f,
            FreioDiantG = 0.70f, FreioTrasG = 0.40f, DragCdA = 0.42f,
            Idle = 1400f, Corte = 9500f, EngBrakeK = 0.85f,
            Torque = new[] { new Vector2(1400f, 6.5f), new Vector2(3000f, 8.0f), new Vector2(5000f, 9.3f),
                             new Vector2(6500f, 9.8f), new Vector2(8000f, 9.0f), new Vector2(9500f, 7.6f) },
            Marchas = new[] { 2.769f, 1.722f, 1.250f, 1.000f, 0.840f },
            Primaria = 3.350f, Final = 2.357f, EmbreagemNm = 55f,
            ExplosoesPorVolta = 0.5f, CilAmp = new[] { 1f },
            ColetorSeg = 0.0052f, ColetorMix = 0.30f, Grito = 0.0f, Admissao = 0.6f, Aspereza = 0.9f,
            PipocoNivel = 0.0f,
            ProtecaoVento=.05f,CoroaDentes=33,ArrefecimentoLiquido=false,
        };

        // Honda PCX 125 — 125cc, monocilíndrico, CVT (automático), ~12 cv, ~12 Nm @ 5000
        static MotoFisica PCX() => new MotoFisica
        {
            Nome = "Honda PCX",
            FrequenciaFrente = 2.6f, FrequenciaTras = 2.8f, CursoFrente = 0.10f, CursoTras = 0.10f, Agilidade = 1.08f,
            InerciaMotor = 0.020f, // CVT: embreagem centrífuga, não tem tranco
            RaioGiro = 0.41f, AmortGrau = 2.2f, // scooter: piloto sentado baixo; CVT sem tranco (quase não empina)
            Massa = 205f, GripMu = 0.95f, CgAltura = 0.52f, CgTras = 0.60f,
            FreioDiantG = 0.75f, FreioTrasG = 0.42f, DragCdA = 0.45f,
            Idle = 1600f, Corte = 9000f, EngBrakeK = 0.25f,
            Torque = new[] { new Vector2(1600f, 8f), new Vector2(3500f, 11f), new Vector2(5000f, 12f),
                             new Vector2(6500f, 11.5f), new Vector2(8000f, 10.5f), new Vector2(9000f, 9.5f) },
            Cvt = true, CvtRelacaoLargada = 28f, CvtRelacaoTopo = 6.5f, CvtGiroPotencia = 0.82f,
            ExplosoesPorVolta = 0.5f, CilAmp = new[] { 1f },
            ColetorSeg = 0.0048f, ColetorMix = 0.22f, Grito = 0.0f, Admissao = 0.5f, Aspereza = 0.55f,
            PipocoNivel = 0.0f,
            ProtecaoVento=.35f,CoroaDentes=0,
        };

        // Honda CB500X — 471cc, bicilíndrico paralelo, ~47 cv, ~43 Nm @ 6500, 6 marchas
        static MotoFisica CB500X() => new MotoFisica
        {
            Nome = "Honda CB500X",
            FrequenciaFrente = 1.8f, FrequenciaTras = 1.9f, CursoFrente = 0.15f, CursoTras = 0.135f, Agilidade = 1.08f,
            InerciaMotor = 0.050f, // bicilíndrico com volante médio
            RaioGiro = 0.47f, AmortGrau = 1.6f, // trail alta, suspensão longa: inércia um pouco maior
            Massa = 274f, GripMu = 1.05f, CgAltura = 0.62f, CgTras = 0.72f,
            FreioDiantG = 1.00f, FreioTrasG = 0.45f, DragCdA = 0.58f,
            Idle = 1300f, Corte = 9200f, EngBrakeK = 0.90f,
            Torque = new[] { new Vector2(1300f, 28f), new Vector2(3000f, 34f), new Vector2(5000f, 40f),
                             new Vector2(6500f, 43f), new Vector2(8000f, 41f), new Vector2(9200f, 35f) },
            Marchas = new[] { 2.750f, 1.864f, 1.400f, 1.133f, 0.966f, 0.839f },
            Primaria = 2.029f, Final = 2.733f, EmbreagemNm = 110f,
            ExplosoesPorVolta = 1f, CilAmp = new[] { 1f, 0.92f },
            ColetorSeg = 0.0040f, ColetorMix = 0.35f, Grito = 0.25f, Admissao = 0.8f, Aspereza = 0.35f,
            PipocoNivel = 0.15f,
            ProtecaoVento=.48f,CoroaDentes=41,
        };

        // Honda CB300F Twister — 291cc, monocilíndrico, ~25 cv, ~27 Nm @ 7000, 5 marchas
        static MotoFisica Twister300() => new MotoFisica
        {
            Nome = "Honda Twister 300",
            FrequenciaFrente = 2.0f, FrequenciaTras = 2.1f, CursoFrente = 0.13f, CursoTras = 0.12f, Agilidade = 1.12f,
            InerciaMotor = 0.032f, // monocilíndrico 300 com volante pesado
            RaioGiro = 0.43f, AmortGrau = 1.7f, // naked leve
            Massa = 226f, GripMu = 1.00f, CgAltura = 0.60f, CgTras = 0.64f,
            FreioDiantG = 0.95f, FreioTrasG = 0.45f, DragCdA = 0.50f,
            Idle = 1400f, Corte = 9000f, EngBrakeK = 1.0f,
            Torque = new[] { new Vector2(1400f, 16f), new Vector2(3500f, 22f), new Vector2(5500f, 26f),
                             new Vector2(7000f, 27f), new Vector2(8000f, 26f), new Vector2(9000f, 23f) },
            Marchas = new[] { 2.571f, 1.789f, 1.350f, 1.091f, 0.920f },
            Primaria = 2.808f, Final = 2.571f, EmbreagemNm = 80f,
            ExplosoesPorVolta = 0.5f, CilAmp = new[] { 1f },
            ColetorSeg = 0.0050f, ColetorMix = 0.28f, Grito = 0.05f, Admissao = 0.7f, Aspereza = 0.7f,
            PipocoNivel = 0.0f,
            ProtecaoVento=.08f,CoroaDentes=36,ArrefecimentoLiquido=false,
        };

        // BMW S1000 RR — 999cc, 4 cilindros em linha, ~205 cv, ~113 Nm @ 11000, 6 marchas
        static MotoFisica S1000RR() => new MotoFisica
        {
            Nome = "BMW S1000 RR",
            FrequenciaFrente = 2.15f, FrequenciaTras = 2.25f, CursoFrente = 0.12f, CursoTras = 0.117f, Agilidade = 1.13f,
            PuxadaGrau = 0.65f,
            InerciaMotor = 0.040f, // 4 cilindros de corrida: gira rápido
            RaioGiro = 0.44f, AmortGrau = 1.4f, // superesportiva compacta e potente: empina fácil e precisa de controle
            Massa = 272f, GripMu = 1.25f, CgAltura = 0.56f, CgTras = 0.66f,
            FreioDiantG = 1.25f, FreioTrasG = 0.40f, DragCdA = 0.33f,
            Idle = 1300f, Corte = 14600f, EngBrakeK = 1.1f,
            Torque = new[] { new Vector2(1300f, 55f), new Vector2(5000f, 80f), new Vector2(8000f, 95f),
                             new Vector2(10000f, 108f), new Vector2(11000f, 113f), new Vector2(13000f, 108f),
                             new Vector2(14600f, 95f) },
            Marchas = new[] { 2.646f, 2.133f, 1.778f, 1.556f, 1.391f, 1.261f },
            Primaria = 1.652f, Final = 2.588f, EmbreagemNm = 160f,
            ExplosoesPorVolta = 2f, CilAmp = new[] { 1f, 0.95f, 0.98f, 0.93f },
            ColetorSeg = 0.0026f, ColetorMix = 0.45f, Grito = 1.3f, Admissao = 1.1f, Aspereza = 0.0f,
            PipocoNivel = 0.78f,
            Quickshifter=true,Autoblip=true,ProtecaoVento=.85f,CoroaDentes=45,
        };
    }
}
