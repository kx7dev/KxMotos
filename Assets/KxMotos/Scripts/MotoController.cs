using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Física da moto. Baseada nos dados reais da Yamaha XJ6F (78 cv, 59,7 Nm, 6 marchas).
    /// Suspensão por raycast, pneus com limite de aderência, inclinação calculada pela física da curva,
    /// embreagem que patina, corte de giro, ponto morto, grau (empinar) e RL (levantar a traseira no freio).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public partial class MotoController : MonoBehaviour
    {
        public MotoInput input;
        public Transform leanPivot;
        public Transform[] wheelVisuals;
        [Header("Visual (preenchido pelo KxGame)")]
        public Transform steerPivot;                 // garfo + roda da frente + guidão
        public Vector3 steerAxis = new Vector3(0f, 0.9f, -0.42f); // eixo da coluna de direção (espaço do LeanPivot)
        public float batenteDirecao = 45f;           // graus de esterço visual até o batente (por moto: MotoDirecao)
        public float frontContactZ = 0.72f, rearContactZ = -0.72f; // onde cada pneu toca o chão
        public float tireCrown = 0.07f;              // raio do perfil do pneu (a moto inclina rolando sobre ele)
        public float groundLift = 0.003f;            // folga mínima para o pneu não "piscar" com o asfalto
        public ExhaustFx exhaust;
        public EngineAudio engineAudio;
        /// <summary>Pneus, freios, vento, câmbio, suspensão, impactos e partida (Audio/MotoSomVeiculo.cs).</summary>
        public MotoSomVeiculo somVeiculo;
        public ScrapeFx scrapeFx;
        [Header("Pontos que raspam no chão (espaço do LeanPivot, medidos na XJ6F)")]
        public Vector3 tailPoint = new Vector3(0f, 0.84f, -0.99f);   // ponta da rabeta / lanterna
        public Vector3 pegPoint = new Vector3(0.335f, 0.33f, -0.30f); // ponta da pedaleira (espelhada no lado esquerdo)
        public float kickstandLean = 9f;                              // descanso lateral (lado esquerdo)
        public Vector3 maoManete = new Vector3(0.01f, 0.03f, 0.015f);   // x: mão para dentro na manopla; y, z: manete à frente e abaixo do eixo
        public MaosFicha maos;                     // manoplas e manetes medidos no Blender (null = deriva do maoManete)
        public Vector3 gripAxis = Vector3.zero;   // eixo da manopla direita (para fora), medido no modelo; zero = reto até barEnd
        public Vector3 barEnd = new Vector3(0.44f, 1.07f, 0.29f);    // ponta do guidão (moto deitada apoia nela)
        public Vector3 engineSide = new Vector3(0.2f, 0.45f, 0.05f);  // lateral do motor (moto deitada)

        [Header("Piloto (espaço do LeanPivot; o KxGame ajusta para cada moto)")]
        public Vector3 riderHip = new Vector3(0f, 0.935f, -0.35f);    // quadril sentado no banco
        public Vector3 riderPeg = new Vector3(0.29f, 0.345f, -0.30f);  // pé na pedaleira
        public Vector3 riderGrip = new Vector3(0.37f, 1.07f, 0.29f);   // manopla (se o modelo não tiver "manopla")
        public Vector3 riderGripLeft,gripAxisLeft;
        internal bool modeloPG2;
        internal int tipoModelo = -1;
        public Vector3 riderTailGrab = new Vector3(0.13f, 0.88f, -0.62f); // alça/rabeta para levantar a moto caída

        [Header("Garupa (passageiro; espaço do LeanPivot). Zero = derivar do piloto desta moto")]
        public Vector3 garupaHip = Vector3.zero;    // banco de trás (quadril da garupa)
        public Vector3 garupaPeg = Vector3.zero;    // pé na pedaleira TRASEIRA (ponto do tornozelo)
        public Vector3 garupaGrab = Vector3.zero;   // onde a garupa segura (x = meia-distância, espelha nos dois lados)

        /// <summary>Banco da garupa nesta moto. Se não foi medido (zero), fica atrás/acima do quadril do piloto
        /// desta moto — ou seja, já é por moto porque o quadril do piloto é por moto.</summary>
        public Vector3 GarupaHip => garupaHip != Vector3.zero
            ? garupaHip : new Vector3(0f, riderHip.y + 0.045f, riderHip.z - 0.30f);
        /// <summary>Pedaleira traseira da garupa. Zero = pedaleira do piloto desta moto subida e recuada.</summary>
        public Vector3 GarupaPeg => garupaPeg != Vector3.zero
            ? garupaPeg : new Vector3(riderPeg.x, riderPeg.y + 0.07f, riderPeg.z - 0.33f);
        /// <summary>Onde a garupa segura (centro; espelhado nos dois lados). Zero = na cintura do piloto desta moto.</summary>
        public Vector3 GarupaGrab => garupaGrab != Vector3.zero
            ? garupaGrab : new Vector3(0.17f, riderHip.y, riderHip.z - 0.17f);

        [Header("Moto (valores padrão da XJ6F; MotoController.Configurar troca por moto)")]
        public float mass = 290f;               // 215 kg da moto + 75 kg do piloto
        public float wheelbase = 1.44f;
        public float wheelRadius = 0.31f;
        public float gripMu = 1.1f;             // aderência do pneu no asfalto
        public float[] gears = { 2.846f, 1.947f, 1.556f, 1.333f, 1.190f, 1.083f };
        public float primaryRatio = 1.708f;
        public float finalDrive = 2.813f;
        // estes const são os valores da XJ6F: padrão de fábrica e escala fixa do conta-giros desenhado no Hud.
        // O giro de corte e a marcha lenta reais vêm por moto nos campos redline/idleRpm (MotoFisica).
        public const float IdleRpm = 1300f;
        public const float Redline = 11650f;      // corte de giro da XJ6 / FZ6R
        const float LimiterResume = 11300f;       // o giro cai até aqui e volta (o "brrrá" do corte)

        [Header("Por moto (preenchido por Configurar / MotoFisica)")]
        float idleRpm = IdleRpm, redline = Redline, limiterResume = LimiterResume;
        float engBrakeK = 1f;       // força do freio-motor (singles seguram mais; scooter quase nada)
        float dragCdA = 0.55f;      // Cd·A: resistência do ar (define a velocidade final)
        float popLevel = 0.45f;     // intensidade geral dos pipocos (0 = não pipoca)
        bool cvt;                   // câmbio automático contínuo (PCX): sem marcha nem embreagem manual
        float cvtRatio = 8f, cvtLaunch = 28f, cvtTop = 6.5f, cvtPowerFrac = 0.8f;
        MotoFisica fisica;          // ficha real da moto (curva de torque etc.)

        /// <summary>Giro de corte real desta moto (rpm). O Hud usa para a escala e as luzes de troca.</summary>
        public float RedlineRpm => redline;
        /// <summary>Marcha lenta real desta moto (rpm).</summary>
        public float IdleRpmValue => idleRpm;
        float lentaBase = IdleRpm, lentaFria; KxMotoEletronica eletronicaMotor;

        /// <summary>
        /// Aplica a ficha real da moto (massa, torque, marchas, corte, caráter de som, pipocos). Chamado pelo
        /// KxGame ao montar/trocar a moto, depois que o modelo foi encaixado e o som (engineAudio) criado.
        /// A geometria (entre-eixos, raio da roda, pontos) continua vindo do encaixe do modelo, não daqui.
        /// </summary>
        public void Configurar(MotoFisica f)
        {
            if (f == null) return;
            fisica = f;
            mass = f.Massa;
            if (rb != null) rb.mass = mass;
            gripMu = f.GripMu;
            cgHeight = f.CgAltura;
            cgFromRear = f.CgTras;
            raioGiro = f.RaioGiro;
            amortGrau = f.AmortGrau;
            escalaPuxadaPG2 = f.PuxadaGrau;
            frontBrakeG = f.FreioDiantG;
            rearBrakeG = f.FreioTrasG;
            cbs = f.Cbs;
            dragCdA = f.DragCdA;
            idleRpm = lentaBase = f.Idle; lentaFria = f.LentaFria;
            redline = f.Corte;
            limiterResume = Mathf.Max(idleRpm + 200f, redline - 350f);
            engBrakeK = f.EngBrakeK;
            clutchCapNm = f.EmbreagemNm;
            inerciaMotor = Mathf.Max(0.005f, f.InerciaMotor);
            ConfigurarSuspensao(f);
            gears = (f.Marchas != null && f.Marchas.Length > 0) ? f.Marchas : gears;
            primaryRatio = f.Primaria;
            finalDrive = f.Final;
            popLevel = Mathf.Clamp01(f.PipocoNivel);
            cvt = f.Cvt;
            cvtLaunch = f.CvtRelacaoLargada;
            cvtTop = f.CvtRelacaoTopo;
            cvtPowerFrac = f.CvtGiroPotencia;
            cvtRatio = cvtLaunch;
            gear = 0;
            neutral = false;
            manual = false;
            rpm = idleRpm;
            tranco = slipping = false;
            tEmbreagemSolta = 9f;

            if (engineAudio != null)
            {
                engineAudio.rpm = idleRpm;
                engineAudio.ConfigurarMotor(f);
            }
            if (somVeiculo != null) somVeiculo.Configurar(f);
            GuardarBase();   // valores de fábrica desta moto + peças da oficina por cima (MotoMods.cs)
        }

        [Header("Grau e RL")]
        public float cgHeight = 0.68f;          // centro de massa (moto + piloto) acima do chão
        public float cgFromRear = 0.70f;        // distância do pneu traseiro até o centro de massa
        public float frontBrakeG = 1.05f;       // freio dianteiro cheio (em "g")
        public float rearBrakeG = 0.45f;        // freio traseiro cheio
        float cbs;                              // freio combinado: parte do dianteiro que o pedal traseiro aciona
        public float clutchCapNm = 140f;        // torque que a embreagem passa quando solta seca (tranco)
        public float raioGiro = 0.45f;          // raio de giração em arfagem (moto + piloto), m (GrauFisica)
        public float inerciaMotor = 0.045f;     // inércia do motor no virabrequim (kg·m²): duração do tranco
        public float amortGrau = 1.6f;          // amortecimento do grau (1/s)
        [Tooltip("Amortecimento adicional perto do equilíbrio: negativo usa o perfil PG2 (3); zero desliga a ajuda.")]
        public float assistenteEquilibrio = -1f;
        public float AssistenteEquilibrio => assistenteEquilibrio >= 0f ? assistenteEquilibrio : 3f;
        /// <summary>Ponto de equilíbrio do grau desta moto (graus em relação à rua).</summary>
        public float GrauEquilibrio
        {
            get => grauPG2.Equilibrio(senRua);
        }

        [Header("Suspensão")]
        public float restLength = 0.6f;
        const float G = 9.81f;

        Rigidbody rb;
        readonly float[] prevComp = new float[2];
        int gear;
        float rpm = IdleRpm, throttle, brake, rearBrake, clutch, steer, lean, yawRate, forwardSpeed;
        float visSteer, visYf, visYr;
        bool visInit;
        float shiftTimer, shiftIgnicaoTimer, limiterTimer, reverseTimer;
        float wheelie, wheelieVel, crashTimer, driveForce, slipDiff, engBrakeF, body, frontSpin;
        bool grounded, manual, limiterCut, reversing, neutral, slipping, parked, tailContact;
        bool fallen, engineOn = true;
        float fallLean, fallVel, pickup = -1f, tailTime;
        float tailAngle = 74f, pegLean = 48f;
        float cosRua = 1f, senRua;            // inclinação da rua embaixo das rodas (subida > 0)
        float acelLong;                       // aceleração ao longo da rua no último passo (m/s²)
        float suspArf, suspArfVel;            // arfagem da suspensão (graus, + = frente sobe): agacha/afunda
        float tEmbreagemSolta = 9f;           // tempo desde que a embreagem saiu de puxada (tranco)
        bool tranco;                          // embreagem solta com giro alto: passa o torque máximo dela até sincronizar
        GrauPG2 grauPG2;
        readonly MobilidadePG2.Controle mobilidadePG2 = new MobilidadePG2.Controle();
        bool usandoMobilidadePG2, trancoGrauAntes;
        float lateralCurvaAnterior;
        float escalaPuxadaPG2 = 1f;

        public float SpeedKmh => Mathf.Abs(forwardSpeed) * 3.6f;
        public float ForwardSpeed => forwardSpeed;
        public int Gear => neutral ? 0 : gear + 1;
        public bool Neutral => neutral;
        /// <summary>O que o painel mostra: "R" de ré, "N" ponto morto, "D" no automático (CVT da PCX) ou o número da marcha.</summary>
        public string GearLabel =>
            forwardSpeed < -0.2f ? "R" : cvt ? "D" : neutral ? "N" : (gear + 1).ToString();
        public float Rpm => rpm;
        public float Lean => lean;
        public float Throttle => throttle;
        public float Clutch => clutch;
        /// <summary>Freio dianteiro (manete direito), 0..1.</summary>
        public float FrontBrake => brake;
        /// <summary>Freio traseiro (pedal; no scooter é o manete esquerdo), 0..1.</summary>
        public float RearBrakeLever => rearBrake;
        /// <summary>Câmbio automático (scooter): sem embreagem no manete esquerdo.</summary>
        public bool Automatica => cvt;
        /// <summary>Trocando de marcha agora (o piloto puxa a embreagem rapidinho).</summary>
        public bool TrocandoMarcha => shiftTimer > 0f;
        /// <summary>Graus: positivo = grau (frente no ar), negativo = RL (traseira no ar).</summary>
        public float Wheelie => wheelie;
        /// <summary>A moto caiu (tombada no chão). Fica assim até o piloto levantar ela.</summary>
        public bool Crashed => fallen;
        public bool Fallen => fallen;
        /// <summary>Lado em que a moto está deitada: -1 esquerda, +1 direita.</summary>
        public float FallSide => Mathf.Sign(fallLean);
        public bool EngineOn => engineOn;
        /// <summary>Disparado no instante da queda (piloto é arremessado).</summary>
        public event System.Action<bool> OnCrash;   // true = looping para trás, false = por cima da frente
        public bool Grounded => grounded;
        /// <summary>Em marcha à ré (empurrando para trás com os pés). O piloto usa para a pose de ré.</summary>
        public bool Reversing => reversing;
        public bool PreparandoRe => grounded&&!Crashed&&!parked&&Mathf.Abs(wheelie)<7f&&reverseTimer>.05f;
        public float Steering => steer;
        public float PitchRate => wheelieVel * Mathf.Rad2Deg;
        public uint ResetSequence { get; private set; }
        public Vector3 PhysicsPosition=>remote||rb==null?transform.position:rb.position;
        /// <summary>Moto parada no descanso lateral (piloto desceu).</summary>
        public bool Parked => parked;
        public float TailAngle => tailAngle;
        public bool RabetaNoChao => tailContact;
        public RabetaDesgastavel Rabeta { get; private set; }
        /// <summary>Contato das pedaleiras, da rabeta e da queda com o chão: faíscas, som e desgaste.</summary>
        public MotoRaspagem Raspagem { get; private set; }
        public void ConfigurarRua(int tipo)
        {
            var go=new GameObject("DesgasteRua");go.layer=2;go.transform.SetParent(leanPivot,false);
            Rabeta=go.AddComponent<RabetaDesgastavel>();Rabeta.Configurar(this,tipo);
            go.AddComponent<MotoCursoVisual>().Configurar(this);
            Raspagem=go.AddComponent<MotoRaspagem>();Raspagem.Configurar(this);
        }
        public void DefinirApoioRabeta(float angulo,Vector3 ponto)
        {
            tailPoint=ponto;
            // O chassi afunda em relação ao eixo: recalcula o contato da seção já gasta,
            // sem confundir o curso momentâneo da mola com material removido.
            tailAngle=Mathf.Clamp(DesgasteRua.AnguloContato(ponto,new Vector3(0f,wheelRadius,rearContactZ),
                Mathf.Max(0.1f,wheelRadius+heave))-suspArf,30f,155f);
        }

        // saindo do descanso: a moto é erguida em ~0,5 s (antes ia de 9° para 0° num quadro e a cabeça do piloto pulava 25 cm)
        const float TempoErguer = 0.55f;
        float erguendo, inclinacaoAoErguer, inclinacaoDescanso;
        /// <summary>Inclinação por causa de curva, sem a do descanso lateral (encostada ou sendo erguida).</summary>
        public bool Erguendo => erguendo > 0f;
        public float InclinacaoCurva => lean - inclinacaoDescanso;
        // o freio que segurava a moto estacionada não é pedido de ré: só vale depois de solto
        bool freioDoDescanso;

        /// <summary>0..1: quanto o piloto está segurando o guidão com a moto no descanso (o Rider atualiza a cada quadro).</summary>
        [System.NonSerialized] public float GuidaoSeguro;

        public void SetParked(bool p)
        {
            if (parked && !p)
            {
                inclinacaoAoErguer = lean;
                erguendo = Mathf.Abs(lean) > 0.5f ? 1f : 0f;
                freioDoDescanso = true;
            }
            if (p) GuidaoSeguro = 1f;   // o piloto ainda está com as mãos nela
            parked = p;
            if (p) { neutral = true; throttle = 0f; clutch = 0f; wheelie = 0f; wheelieVel = 0f; }
            else
            {
                neutral = false; gear = 0;
                if (!engineOn) LigarMotor(); // partida: motor de arranque e pega
            }
        }

        /// <summary>Piloto levantando a moto: 0 = deitada, 1 = de pé no descanso.</summary>
        public void SetPickup(float k)
        {
            if (!fallen) return;
            pickup = Mathf.Clamp01(k);
            if (pickup >= 1f)
            {
                fallen = false;
                pickup = -1f;
                lean = -kickstandLean;
                SetParked(true);
            }
        }

        void Crash(bool backwards)
        {
            if (fallen) return;
            fallen = true;
            parked = false;
            tailContact = false;
            pickup = -1f;
            // tomba para o lado em que já estava inclinada (ou para um lado qualquer)
            float side = Mathf.Abs(lean) > 3f ? Mathf.Sign(lean) : (Random.value < 0.5f ? -1f : 1f);
            fallLean = side * 80f;   // deitada apoiada na ponta do guidão e na pedaleira
            fallVel = Mathf.Abs(lean) > 3f ? 40f : 10f;
            // sensor de queda da Yamaha corta o motor
            engineOn = false;
            limiterCut = false;
            throttle = 0f;
            exhaust?.chaseCamera?.Shake(0.45f);
            yawRate += Random.Range(-1.2f, 1.2f);
            OnCrash?.Invoke(backwards);
        }

        void Start() => ComputeContactAngles();

        /// <summary>Ângulo do grau em que a rabeta encosta no chão e inclinação em que a pedaleira raspa.</summary>
        public void ComputeContactAngles()
        {
            float rc = tireCrown;
            // no grau a moto gira em volta do eixo da roda de trás (o pneu rola, não afunda no chão)
            float ax = Mathf.Max(wheelRadius, rc);
            tailAngle = Rabeta!=null?Rabeta.Angulo:DesgasteRua.AnguloContato(tailPoint,new Vector3(0f,ax,rearContactZ),ax);
            float px = Mathf.Abs(pegPoint.x), py = pegPoint.y - rc;
            pegLean = 55f;
            for (float a = 25f; a < 60f; a += 0.25f)
            {
                float r = a * Mathf.Deg2Rad;
                if (rc + py * Mathf.Cos(r) - px * Mathf.Sin(r) <= 0.005f) { pegLean = a; break; }
            }
        }
        public bool Manual => manual;
        /// <summary>Câmbio manual (true) ou automático (Configurações > Motocicleta; o mesmo que a tecla M).</summary>
        public void DefinirManual(bool m) { manual = m; if (!m) neutral = false; }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = mass;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.automaticCenterOfMass = false;
            rb.centerOfMass = new Vector3(0, 0.55f, 0);
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
        }

        public void ResetTo(Vector3 pos, Quaternion rot)
        {
            ResetSequence++;
            rb.position = pos;
            rb.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            if(!rb.isKinematic){rb.linearVelocity = Vector3.zero;rb.angularVelocity = Vector3.zero;}
            gear = 0; rpm = idleRpm; forwardSpeed = 0; yawRate = 0; lean = 0; steer = 0;
            wheelie = 0f; wheelieVel = 0f; crashTimer = 0f; neutral = false; body = 0f; frontSpin = 0f;
            fallen = false; pickup = -1f; engineOn = Tanque == null || !Tanque.Vazio; PararAbastecimento(); tailTime = 0f; tailContact = false;
            throttle = brake = rearBrake = clutch = 0f;
            driveForce = engBrakeF = slipDiff = acelLong = 0f;
            senRua = 0f; cosRua = 1f;
            suspArf = suspArfVel = 0f;
            tEmbreagemSolta = 9f; tranco = slipping = false;
            shiftTimer = shiftIgnicaoTimer = limiterTimer = reverseTimer = 0f;
            limiterCut = reversing = false;
            combustaoEscape.Reset(); trocaEscape = 0;
            visInit = false;
            prevComp[0] = prevComp[1] = 0f;
            grauPG2 = default;
            mobilidadePG2.Reset();
            erguendo = 0f;
            lateralCurvaAnterior = 0f;
            usandoMobilidadePG2 = trancoGrauAntes = false;
            ResetSuspensao();
        }

        float GearRatio(int g) => cvt ? cvtRatio : gears[g] * primaryRatio * finalDrive;

        /// <summary>Torque do motor (Nm) na curva real da moto; sem ficha, usa a curva da XJ6.</summary>
        // torque da ficha da moto x peças da oficina (remap e turbo, MotoMods.cs)
        float Torque(float r) => (fisica != null ? fisica.TorqueEm(r) : TorqueXJ6(r)) * ModTorqueK(r);

        static float TorqueXJ6(float r)
        {
            // curva de torque aproximada da XJ6 (Nm) — padrão quando não há ficha
            if (r < 4000f) return Mathf.Lerp(35f, 45f, Mathf.InverseLerp(IdleRpm, 4000f, r));
            if (r < 6000f) return Mathf.Lerp(45f, 52f, Mathf.InverseLerp(4000f, 6000f, r));
            if (r < 8500f) return Mathf.Lerp(52f, 59.7f, Mathf.InverseLerp(6000f, 8500f, r));
            if (r < 10000f) return Mathf.Lerp(59.7f, 55f, Mathf.InverseLerp(8500f, 10000f, r));
            return Mathf.Lerp(55f, 46f, Mathf.InverseLerp(10000f, Redline, r));
        }

        void FixedUpdate()
        {
            if (remote) return;   // moto de um amigo (online): quem calcula a física é o celular dele
            if (Guardada)   // guardada na garagem: parada, escondida (MotoMods.cs)
            {
                AtualizarEstadoAudio();
                if (input != null) input.ConsumeReset();   // R a pé não traz a moto guardada de volta
                return;
            }
            float dt = Time.fixedDeltaTime;
            ReadInput(dt);

            // ---------- suspensão ----------
            grounded = false;
            int mask = ~(1 << 2); // ignora a própria moto (layer Ignore Raycast)
            Vector3 normalRua = AmostrarSuspensao(dt,mask);
            // inclinação da rua ao longo da moto (subida > 0): o grau é medido em relação a ela
            if (normalRua.sqrMagnitude > 1e-4f)
            {
                normalRua.Normalize();
                float sRua = Mathf.Clamp(-Vector3.Dot(normalRua, transform.forward), -0.6f, 0.6f);
                senRua = Mathf.Lerp(senRua, sRua, 1f - Mathf.Exp(-12f * dt));
                cosRua = Mathf.Sqrt(1f - senRua * senRua);
            }

            Vector3 v = rb.linearVelocity;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            forwardSpeed = Vector3.Dot(v, fwd);
            float side = Vector3.Dot(v, right);
            float vy = v.y;

            UpdateEngine(dt);
            PassoCombustivel(dt);
            AtualizarEstadoAudio();

            if (fallen)
            {
                // deitada: escorrega no asfalto (plástico/metal, μ ≈ 0,45) até parar, girando um pouco
                Vector3 vxz = new Vector3(v.x, 0f, v.z);
                if (grounded) vxz = Vector3.MoveTowards(vxz, Vector3.zero, 0.45f * G * dt);
                if (pickup >= 0f) vxz = Vector3.zero;
                rb.linearVelocity = vxz + Vector3.up * vy;
                yawRate = Mathf.MoveTowards(yawRate, 0f, (grounded ? 2.5f : 0.3f) * dt);
                rb.angularVelocity = new Vector3(0f, yawRate, 0f);
                forwardSpeed = Vector3.Dot(vxz, fwd);
                driveForce = 0f; engBrakeF = 0f;
                // a frente/traseira volta para o chão enquanto ela tomba
                wheelie = Mathf.MoveTowards(wheelie, 0f, 160f * dt);
                wheelieVel = 0f;
                if (pickup >= 0f) lean = Mathf.Lerp(fallLean, -kickstandLean, Smooth01(pickup));
                else
                {
                    // tombando: aceleração angular da gravidade (g/h · sen θ)
                    if (Mathf.Abs(lean - fallLean) > 0.01f)
                    {
                        fallVel += (G / 0.55f) * Mathf.Max(0.15f, Mathf.Sin(Mathf.Abs(lean) * Mathf.Deg2Rad)) * Mathf.Rad2Deg * dt;
                        lean = Mathf.MoveTowards(lean, fallLean, fallVel * dt);
                        if (Mathf.Abs(lean - fallLean) <= 0.01f) exhaust?.chaseCamera?.Shake(0.2f); // bateu no chão
                    }
                }
                UpdatePops(dt);
                if (transform.position.y < -20f) KxGame.Instance?.ResetBikeToTrack();
                return;
            }

            bool frontDown = wheelie < 2f, rearDown = wheelie > -2f;
            float brakeDecel = 0f;
            driveForce = 0f;
            if(!grounded||Crashed||parked||Mathf.Abs(wheelie)>7f){reversing=false;reverseTimer=0f;}

            if (grounded)
            {
                float spd = Mathf.Abs(forwardSpeed);
                float sign = Mathf.Sign(forwardSpeed);

                // ré "empurrando com os pés"
                if (brake < 0.1f) freioDoDescanso = false;
                if (brake > 0.5f && throttle < 0.05f && spd < 0.4f && !freioDoDescanso) reverseTimer += dt; else if (brake < 0.1f || throttle > 0.1f) reverseTimer = 0f;
                reversing = reverseTimer > 0.6f && !Crashed && !parked&&Mathf.Abs(wheelie)<7f;

                driveForce = rearDown ? DriveForce() : 0f;
                UpdateDrift(dt);                                    // botão DERRAPAR (MotoDerrapagem.cs)
                driveForce *= 1f - 0.3f * drift;                    // pneu de trás escorregando: tração cai
                // O comando de freio fecha a mão no grau. A mesma força efetiva alimenta velocidade e arfagem.
                if (RearBrakeInput() > 0.3f) driveForce *= 1f - RearBrakeInput();
                float drag = 0.5f * 1.2f * dragCdA * forwardSpeed * forwardSpeed * sign;
                float rolling = spd > 0.1f ? 0.015f * mass * G * sign : 0f;
                float engage = (neutral || cvt) ? (cvt ? Mathf.Clamp01((rpm - 2200f) / 1200f) : 0f) : 1f - clutch;
                float engBrake = (throttle < 0.1f && shiftTimer <= 0f && !reversing && spd > 2f && rearDown) ? (rpm / redline) * 550f * engBrakeK * sign * engage : 0f;
                engBrakeF = engBrake * sign;
                float vAntes = forwardSpeed;
                // subida/descida: a componente do peso ao longo da rua freia ou empurra a moto
                float rampa = parked ? 0f : G * senRua;
                forwardSpeed += ((driveForce - drag - rolling - engBrake) / mass - rampa) * dt;

                if (reversing)
                {
                    // Esforço humano, sem torque do motor: peso e rampa já atuam acima.
                    // A pausa inicial permite apoiar os pés antes de deslocar a moto.
                    // ré "andando" com a moto: 5,8 km/h nas leves, 4,5 km/h nas pesadas
                    float limite=Mathf.Lerp(1.6f,1.25f,Mathf.InverseLerp(180f,300f,mass));
                    float apoio=Rider.Instance!=null?Rider.Instance.ForcaApoioRe(this):0f;
                    float impulso=700f/mass*Mathf.Clamp01(1f+forwardSpeed/limite)*apoio;
                    forwardSpeed-=impulso*dt;
                    freioFrenteEfetivo=0f;
                }
                else
                {
                    brakeDecel = FreioEfetivo((engBrake + drag + rolling) * sign / mass) + DriftDecel();
                    float d = brakeDecel * dt;
                    forwardSpeed = forwardSpeed > 0 ? Mathf.Max(0f, forwardSpeed - d) : Mathf.Min(0f, forwardSpeed + d);
                }

                // pneu: limita a velocidade lateral pela aderência
                // derrapando: o pneu de trás perde a aderência lateral e a traseira escorrega
                bool curvaPG2 = !reversing && drift < 0.05f && wheelie >= 0f && !parked;
                if (!curvaPG2) side = Mathf.MoveTowards(side, 0f, gripMu * G * dt * 1.5f * (1f - 0.8f * drift));

                // direção (modelo de bicicleta) com limite de aderência. Com a frente no ar, quase não vira.
                spd = Mathf.Abs(forwardSpeed);
                // esterço máximo cai com o quadrado da velocidade (como a aceleração lateral que o pneu aguenta):
                // 32° parado, ~18° a 50 km/h, ~7° a 140 km/h
                float maxSteerDeg = 3.5f + 28.5f / (1f + (spd / 14f) * (spd / 14f));
                // no grau a moto vira pelo corpo (inclinando) e pela roda de trás: dá para fazer curva empinado
                float authority = frontDown ? 1f : Mathf.Lerp(0.6f, 0.35f, Mathf.InverseLerp(5f, 55f, wheelie));
                if (Crashed) authority = 0f;
                float targetYaw = forwardSpeed * Mathf.Tan(steer * maxSteerDeg * Mathf.Deg2Rad) / wheelbase * authority;
                float maxYaw = gripMu * G / Mathf.Max(spd, 2f);
                // derrapando: a traseira solta e a moto gira mais do que a curva (vira de lado)
                targetYaw *= 1f + 0.9f * drift;
                maxYaw *= 1f + 1.3f * drift;
                targetYaw = Mathf.Clamp(targetYaw, -maxYaw, maxYaw);
                targetYaw = DriftLimitYaw(targetYaw, side);
                yawRate = Mathf.MoveTowards(yawRate, targetYaw, (2.5f + 4f * drift) * dt);
                usandoMobilidadePG2 = curvaPG2;
                if (usandoMobilidadePG2)
                {
                    mobilidadePG2.Passo(input != null ? input.Steer : steer, forwardSpeed, wheelbase, wheelie, dt, agilidade);
                    yawRate = mobilidadePG2.Yaw;
                    // O centro tem velocidade lateral ao girar pelo apoio traseiro; removê-la faria
                    // o pneu de trás varrer para fora mesmo com aderência.
                    float lateral = -yawRate * rearContactZ + mobilidadePG2.DesvioEntrada;
                    side = (side - lateralCurvaAnterior) * Mathf.Pow(0.15f, dt / 0.02f) + lateral;
                    lateralCurvaAnterior = lateral;
                }
                else { lateralCurvaAnterior = 0f; mobilidadePG2.Reset(); }

                if (Crashed) forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, 6f * dt);
                if (tailContact) forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, 1.8f * dt); // atrito da rabeta no asfalto
                acelLong = (forwardSpeed - vAntes) / dt;
                if (parked)
                {
                    // no descanso lateral: a moto fica parada no lugar (sem ré, sem deslizar, sem girar)
                    reverseTimer = 0f;
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, 12f * dt);
                    side = 0f;
                    yawRate = 0f;
                }
                rb.linearVelocity = fwd * forwardSpeed + right * side + Vector3.up * vy;
                rb.angularVelocity = new Vector3(0f, yawRate, 0f);
            }
            else
            {
                acelLong = 0f;
                usandoMobilidadePG2 = false;
                yawRate *= 0.98f;
                rb.angularVelocity = new Vector3(0f, yawRate, 0f);
            }

            UpdateWheelie(dt, brakeDecel);
            UpdateSuspArfagem(dt);

            // inclinação real da curva: tan(lean) = v * yawRate / g
            float leanTarget = Mathf.Atan(forwardSpeed * yawRate / G) * Mathf.Rad2Deg;
            // a pedaleira encosta no chão: não deita mais que isso (e raspa)
            leanTarget = Mathf.Clamp(leanTarget, -pegLean, pegLean);
            leanTarget *= 1f - 0.45f * drift;   // de lado, a moto deita menos do que numa curva com aderência
            if (parked) leanTarget = -kickstandLean;
            // ré numa moto alta: o piloto inclina a moto para o lado do pé que empurra (Rider.InclinacaoRe)
            if ((reversing || PreparandoRe) && Rider.Instance != null)
            {
                float inclinaRe = Rider.Instance.InclinacaoRe(this);
                if (inclinaRe > 0f) leanTarget = -inclinaRe;
            }
            // em alta o giroscópio das rodas deixa a moto mais estável: a inclinação muda mais devagar
            float leanRate = parked ? 3f : Mathf.Lerp(6f, 3.5f, Mathf.InverseLerp(15f, 45f, Mathf.Abs(forwardSpeed)));
            lean = usandoMobilidadePG2 ? Mathf.Clamp(mobilidadePG2.Lean, -pegLean, pegLean)
                                      : Mathf.Lerp(lean, leanTarget, 1f - Mathf.Exp(-leanRate * dt));
            if (parked) erguendo = 0f;
            else if (erguendo > 0f)
            {
                erguendo = Mathf.Max(0f, erguendo - dt / TempoErguer);
                float antes = lean;
                lean += (inclinacaoAoErguer - lean) * Mathf.SmoothStep(0f, 1f, erguendo);
                inclinacaoDescanso = lean - antes;
            }
            if (parked) inclinacaoDescanso = lean; else if (erguendo <= 0f) inclinacaoDescanso = 0f;

            UpdatePops(dt);

            if (transform.position.y < -20f) KxGame.Instance?.ResetBikeToTrack();
        }

        /// <summary>
        /// Freio traseiro efetivo. Com a frente no ar o botão FREIO vira freio traseiro (o único que funciona) e,
        /// como todo o peso está no pneu de trás, ele segura até ~0,95 g (no chão, 0,45 g).
        /// </summary>
        float RearBrakeInput() => wheelie > 2f ? Mathf.Max(rearBrake, brake) : rearBrake;

        float freioFrenteEfetivo;
        /// <summary>
        /// Desaceleração dos freios no chão (m/s²), como numa moto moderna com ABS:
        ///  - o dianteiro não passa da aderência do pneu; numa curva sobra menos para frear (círculo de aderência);
        ///  - sem o comando de RL (corpo à frente: joystick para baixo / Ctrl + freio) o dianteiro para um pouco antes
        ///    do ponto em que a traseira descola (controle de levantamento da traseira): segurar o freio não capota;
        ///  - o traseiro perde força com o peso indo para a frente (transferência de carga b − D·h).
        /// </summary>
        float FreioEfetivo(float outrasDecel)
        {
            bool frenteNoChao = wheelie < 2f, trasNoChao = wheelie > -2f;
            float muG = gripMu * G * cosRua;
            float lateral = Mathf.Abs(forwardSpeed * yawRate);
            float aderencia = Mathf.Sqrt(Mathf.Max(muG * muG - lateral * lateral, .1225f * muG * muG));   // mínimo 35 %
            var c = ChassiGrau();
            float L = Mathf.Max(1f, frontContactZ - rearContactZ), b = Mathf.Max(.1f, L - c.a), h = Mathf.Max(.1f, c.h);
            float frente = frenteNoChao ? Mathf.Max(brake, rearBrake * cbs) * frontBrakeG * G : 0f;
            bool pedindoRL = body < -.2f;
            // traseira não descola: o freio-motor e o ar também jogam o peso para a frente
            if (!pedindoRL) frente = Mathf.Min(frente, Mathf.Max(0f, .94f * G * cosRua * b / h - Mathf.Max(0f, outrasDecel)));
            frente = Mathf.Min(frente, aderencia);
            float tras = 0f;
            if (trasNoChao)
            {
                tras = RearBrakeDecel();
                if (frenteNoChao) tras *= Mathf.Clamp((b - frente / G * h) / b, .15f, 1f);   // carga que sobra atrás
            }
            freioFrenteEfetivo = frente;
            // o pneu aguenta a soma dos freios com o freio-motor (que também passa pela roda)
            return Mathf.Min(frente + tras, Mathf.Max(frente, aderencia - Mathf.Max(0f, outrasDecel)));
        }
        float RearBrakeDecel()
        {
            float g = Mathf.Lerp(rearBrakeG, 0.95f, Mathf.InverseLerp(0f, 15f, wheelie));
            return RearBrakeInput() * g * G;
        }

        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>
        /// Arfagem da suspensão com as duas rodas no chão: acelerando a traseira agacha (frente sobe), freando o
        /// garfo afunda. Transferência de carga m·A·h/L sobre molas de ~1,5–2 Hz → cerca de 2,5° numa freada de 1 g.
        /// Em alta a moto fica mais firme (ajuste de simulação). Mola-amortecedor subamortecida
        /// (ζ = 0,6): afunda, recupera com pequeno retorno e assenta após a frente descer de um grau.
        /// </summary>
        void UpdateSuspArfagem(float dt)
        {
            float spd = Mathf.Abs(forwardSpeed);
            bool noChao = grounded && Mathf.Abs(wheelie) < 0.5f && !fallen;
            float firme = 1f - 0.3f * Mathf.InverseLerp(10f, 45f, spd);
            float alvo = noChao ? Mathf.Clamp(0.24f * acelLong * firme, -3.5f, 2.5f) : 0f;
            SuspensaoFisica.Mola(ref suspArf,ref suspArfVel,alvo,(freqF+freqR)*0.5f,0.60f,dt);
            suspArf = Mathf.Clamp(suspArf, -5f, 4f);
        }

        /// <summary>Fração do peso no pneu traseiro agora (estática + transferência de carga da aceleração).</summary>
        float CargaTraseira()
        {
            var c = ChassiGrau();
            return GrauFisica.CargaTraseira(Mathf.Max(1f, frontContactZ - rearContactZ), c.a, c.h,
                                           acelLong + G * senRua, cosRua, wheelie);
        }

        // A mesma posição do piloto entra no equilíbrio, na transferência de carga e no torque do grau.
        GrauFisica.Chassi ChassiGrau()
        {
            float back = Mathf.Max(body, 0f), front = Mathf.Max(-body, 0f);
            return new GrauFisica.Chassi
            {
                a = cgFromRear - 0.16f * back + 0.10f * front,
                h = cgHeight + 0.03f * (back + front), k = raioGiro, amort = amortGrau
            };
        }

        // ------------------------------------------------------------------ grau e RL
        /// <summary>
        /// Gira a moto em volta do pneu traseiro (grau) ou do dianteiro (RL).
        /// Grau: a aceleração empurra o centro de massa para trás e levanta a frente; a gravidade puxa de volta.
        /// RL: a frenagem joga o centro de massa para frente e levanta a traseira.
        /// </summary>
        void UpdateWheelie(float dt, float brakeDecel)
        {
            // Sem contato não há pivô no pneu: a gravidade acelera o centro de massa, sem criar
            // o torque de um pêndulo apoiado no chão. Conserva o giro até reencontrar a rua.
            if (!grounded)
            {
                wheelie += wheelieVel * Mathf.Rad2Deg * dt;
                tailContact = false;
                tailTime = 0f;
                return;
            }
            float L = Mathf.Max(1f, frontContactZ - rearContactZ);
            var c = ChassiGrau();
            float a = c.a, h = c.h;
            float b = L - a;

            // força longitudinal no pneu de trás por massa: tração (já limitada pela carga no pneu e pela
            // embreagem — o tranco sai do torque que a embreagem passa) menos freio-motor e freio traseiro
            float forca = (driveForce - engBrakeF) / mass;
            float rearDecel = RearBrakeDecel();
            float frontDecel = freioFrenteEfetivo;   // já com ABS e controle de levantamento (FreioEfetivo)
            if (Crashed) { forca = 0f; }

            bool trasGirando = wheelie > 0f || (wheelie == 0f && brakeDecel <= 0f);
            if (trasGirando)
            {
                float gas = neutral || !engineOn ? 0f : throttle * (cvt ? Mathf.Clamp01((rpm - 2200f) / 1200f) : 1f - clutch);
                float puxar = !parked && !neutral && clutch < 0.5f && gas > 0.1f ? Mathf.Max(0f, body) : 0f;
                float salto = engineOn && tranco && !trancoGrauAntes ? 7f : 0f;
                trancoGrauAntes = tranco;
                bool desceu = grauPG2.Passo(ref wheelie, ref wheelieVel, forwardSpeed, acelLong, gas,
                                            puxar, RearBrakeInput(), senRua, dt, out float velChao,
                                            salto, AssistenteEquilibrio, mass, escalaPuxadaPG2);
                if (desceu)
                {
                    // frente voltou para o chão: o garfo absorve a batida (afunda e volta sem quicar)
                    suspArfVel -= velChao * Mathf.Rad2Deg * 0.35f;
                    if (velChao > 1.2f) exhaust?.chaseCamera?.Shake(Mathf.Clamp01(velChao * 0.05f));
                }
            }
            else
            {
                // RL: em volta do pneu dianteiro (ângulo negativo)
                float th = wheelie * Mathf.Deg2Rad;
                float t = -th;
                float x = b * Mathf.Cos(t) - h * Mathf.Sin(t);
                float y = b * Mathf.Sin(t) + h * Mathf.Cos(t);
                float decel = (wheelie < -2f ? frontDecel : brakeDecel) - forca;
                if (Mathf.Abs(forwardSpeed) < 0.3f) decel = 0f; // parado não tem frenagem
                float moment = -(decel * y - G * cosRua * x);        // negativo levanta a traseira
                float inertia = b * b + h * h + raioGiro * raioGiro;
                if (wheelie == 0f && moment >= 0f) { wheelieVel = 0f; return; }
                wheelieVel += moment / inertia * dt;
                wheelieVel *= Mathf.Exp(-2.0f * dt);
                float prev = wheelie;
                wheelie += wheelieVel * Mathf.Rad2Deg * dt;
                if (prev < 0f && wheelie >= 0f)
                {
                    if (Mathf.Abs(wheelieVel) > 1.2f) exhaust?.chaseCamera?.Shake(Mathf.Clamp01(Mathf.Abs(wheelieVel) * 0.05f));
                    wheelie = 0f;
                    wheelieVel = 0f;
                }
            }

            // Rabeta apoiada no chão: limita ao ângulo medido no modelo, sem atravessar o asfalto.
            // Nas esportivas curtas o banco só chega ao chão além do limite da geometria PG2.
            // A reação do freio sobre esse apoio mantém a possibilidade de salvar o grau gasto.
            if(wheelie>105f&&RearBrakeInput()>0f)
                wheelieVel-=RearBrakeInput()*Mathf.InverseLerp(105f,145f,wheelie)*6f*dt;
            tailContact = false;
            if (wheelie >= tailAngle)
            {
                wheelie = tailAngle;
                tailContact = true;
                tailTime += dt;
                bool fighting = RearBrakeInput() > 0.2f || body < -0.2f;
                // PG2 limita o giro no apoio externo: bater na rabeta não é capotagem instantânea.
                // O jogador ainda pode salvar no freio; insistir acelerando apoiado por 2,5 s sobrecarrega a rabeta.
                if (!fighting && throttle > 0.7f && tailTime > 2.5f) { Crash(true); return; }
                if (wheelieVel > 0f) wheelieVel = 0f;
            }
            else tailTime = 0f;

            // RL passou do ponto: capota por cima da frente
            if (wheelie < -62f) { Crash(false); return; }
        }

        // ------------------------------------------------------------------ comandos
        void ReadInput(float dt)
        {
            if (input == null) return;
            if (fallen)
            {
                throttle = 0f; brake = 0f; rearBrake = 0f; clutch = 1f; body = 0f;
                if (input.ConsumeReset()) KxGame.Instance?.ResetBikeToTrack();
                return;
            }
            if (parked)
            {
                throttle = 0f; brake = 1f; rearBrake = 1f; clutch = 0f; body = 0f;
                // guidão virado para a esquerda no descanso; endireita enquanto o piloto segura (subindo ou descendo)
                steer = Mathf.MoveTowards(steer, Mathf.Lerp(-1f, 0f, GuidaoSeguro), 2f * dt);
                GuidaoSeguro = Mathf.MoveTowards(GuidaoSeguro, 0f, 4f * dt);
                return;
            }
            float thIn = Crashed ? 0f : input.Throttle;
            // no grau o acelerador é dosado: no teclado ele sobe e desce aos poucos para dar para equilibrar
            float thRate = wheelie > 3f ? (thIn > throttle ? 1.0f : 3.5f) : 5f;   // abrir devagar, fechar rápido
            throttle = Mathf.MoveTowards(throttle, thIn, thRate * ajusteRemap.RespostaGas * ModoResposta * dt);
            brake = Mathf.MoveTowards(brake, input.Brake, 6f * dt);
            rearBrake = Mathf.MoveTowards(rearBrake, input.RearBrake, 6f * dt);
            // puxar a embreagem é rápido; soltar de uma vez dá o "tranco"
            clutch = Mathf.MoveTowards(clutch, input.Clutch, (input.Clutch > clutch ? 10f : 9f) * dt);
            tEmbreagemSolta = clutch > 0.5f ? 0f : tEmbreagemSolta + dt;
            body = Mathf.MoveTowards(body, Crashed ? 0f : input.Body, 4f * dt);
            // A puxada é torque integrado pelo perfil PG2, com alívio perto do equilíbrio.
            // Não injeta velocidade angular instantânea proporcional aos Nm da S1000RR.
            float steerRate = Mathf.Lerp(4f, 1.6f, Mathf.InverseLerp(0f, 50f, Mathf.Abs(forwardSpeed)));
            steer = Mathf.MoveTowards(steer, input.Steer, steerRate * dt);

            // PCX é automática (CVT): sem marcha nem ponto morto manual, consome as teclas sem efeito
            if (cvt)
            {
                input.ConsumeShiftUp(); input.ConsumeShiftDown(); input.ConsumeToggleAuto();
                neutral = false;
            }
            else
            {
                if (input.ConsumeShiftUp())
                {
                    manual = true;
                    if (neutral) { neutral = false; gear = 0; shiftTimer = 0.12f; sentidoCambio = 1; }
                    else if (gear < gears.Length - 1) Shift(+1);
                }
                if (input.ConsumeShiftDown())
                {
                    manual = true;
                    if (!neutral && gear > 0) Shift(-1);
                    else if (!neutral && gear == 0 && SpeedKmh < 25f) { neutral = true; shiftTimer = 0.12f; sentidoCambio = -1; } // 1ª -> ponto morto
                }
                if (input.ConsumeToggleAuto()) { manual = !manual; if (!manual) neutral = false; }
            }
            if (input.ConsumeReset()) KxGame.Instance?.ResetBikeToTrack();
        }

        // ------------------------------------------------------------------ motor, embreagem e corte de giro
        void UpdateEngine(float dt)
        {
            shiftIgnicaoTimer=Mathf.Max(0f,shiftIgnicaoTimer-dt);
            if (!engineOn)
            {
                rpm = Mathf.MoveTowards(rpm, 0f, 4000f * dt);   // motor apagando
                limiterCut = false; slipping = false; slipDiff = 0f;
                return;
            }
            if (lentaFria > 0f)
            {   // motor frio: lenta acelerada, que assenta enquanto ele aquece
                if (eletronicaMotor == null) TryGetComponent(out eletronicaMotor);
                idleRpm = lentaBase + (eletronicaMotor != null ? lentaFria * Mathf.Clamp01((60f - eletronicaMotor.TempMotor) / 30f) : 0f);
            }
            if (rpm < idleRpm) rpm = Mathf.MoveTowards(rpm, idleRpm, 2500f * dt); // pegando depois da partida
            if (cvt) { UpdateCvt(dt); return; }

            float wheelRpm = Mathf.Abs(forwardSpeed) / (2f * Mathf.PI * wheelRadius) * 60f;
            float coupled = wheelRpm * GearRatio(gear);
            bool rearAir = wheelie < -2f;
            float engage = (neutral || reversing || !grounded || rearAir) ? 0f : 1f - clutch;
            // A largada suave só vale sem uso recente do manete. Não substitui um tranco em andamento.
            bool autoLaunch = !neutral && gear == 0 && clutch < 0.05f && coupled < 3800f
                              && tEmbreagemSolta > 0.6f && !tranco;
            bool cut = limiterCut;

            // corte de giro: a injeção corta no redline da moto; com o motor livre o giro cai até limiterResume e
            // volta (aquele "brrrá" rápido). Engatado, o giro preso à roda não cai: corta por ~45 ms e tenta de novo.
            // Athlon: 2-step (parado com a embreagem puxada) corta bem antes, e todo corte pipoca
            float corte = CorteAtual;
            limiterTimer -= dt;
            // Athlon: corte de ignição curtinho que segura o giro parado no corte (não sobe e desce como o corte
            // de injeção original); quem faz o barulho é o pipoco seco e ritmado, não o motor oscilando
            float queda = mods.athlon ? 120f : (redline - limiterResume);
            if (limiterCut)
            {
                bool free = engage < 0.15f;
                if ((free && rpm <= corte - queda) || (!free && limiterTimer <= 0f) || throttle < 0.05f) limiterCut = false;
            }
            else if (rpm >= corte && throttle > 0.1f)
            {
                limiterCut = true;
                limiterTimer = mods.athlon ? Random.Range(0.015f, 0.025f) : Random.Range(0.035f, 0.055f);
            }
            cut = limiterCut;

            float freeTarget = cut ? idleRpm : idleRpm + throttle * (corte + 400f - idleRpm);
            slipping = false;
            slipDiff = 0f;
            if (engage < 0.15f || rpm <= coupled + 150f) tranco = false;
            if (engage < 0.15f)
            {
                // motor livre (embreagem puxada / ponto morto / roda no ar)
                rpm = Mathf.MoveTowards(rpm, freeTarget, (freeTarget > rpm ? 16000f * Mathf.Max(throttle, 0.2f) : 9000f) * dt);
            }
            else if (autoLaunch)
            {
                float target = Mathf.Max(coupled, idleRpm + throttle * 5500f);
                if (cut) target = Mathf.Max(coupled, rpm - 600f);
                rpm = Mathf.MoveTowards(rpm, target, (target > rpm ? 18000f : 14000f) * dt);
                slipping = rpm > coupled + 200f;
                slipDiff = 0f; // saída automática é suave: sem tranco
            }
            else
            {
                // embreagem engatando: o motor é puxado para o giro da roda; enquanto patina, passa torque extra
                float lockRate = 2500f + 38000f * engage * engage;
                if (rpm > coupled + 150f)
                {
                    slipping = true;
                    slipDiff = rpm - coupled;
                    // tranco: soltou a embreagem com o giro alto. Os discos passam o torque máximo da embreagem e
                    // quem freia o motor é a própria inércia dele: dω/dt = (T_embreagem − T_motor) / I
                    bool soltando = clutch < 0.05f || (input != null && input.Clutch < clutch);
                    tranco = soltando && ((tEmbreagemSolta < 0.6f && slipDiff > 1500f) || (tranco && slipDiff > 150f));
                    if (tranco)
                        lockRate = Mathf.Clamp((clutchCapNm * engage - (cut ? 0f : Torque(rpm) * throttle)) / inerciaMotor * 9.549f, 2500f, 60000f);
                    float t = Mathf.Max(coupled, freeTarget);
                    float toward = Mathf.Lerp(t, coupled, engage);
                    rpm = Mathf.MoveTowards(rpm, Mathf.Max(toward, idleRpm), lockRate * dt);
                }
                else rpm = Mathf.MoveTowards(rpm, Mathf.Max(coupled, idleRpm), 30000f * dt);
            }
            rpm = Mathf.Clamp(rpm, idleRpm * 0.85f, corte + 300f);

            // câmbio automático (não troca com a embreagem puxada ou em ponto morto). Pontos de troca pelo
            // redline real: sobe perto do corte, desce quando o giro cai (ou ao frear). Vale para 5 ou 6 marchas.
            if (shiftTimer > 0f) { shiftTimer -= dt; return; }
            if (manual || !grounded || neutral || clutch > 0.3f || wheelie > 15f) return;
            if (gear < gears.Length - 1 && rpm > redline * 0.92f && throttle > 0.4f) Shift(+1);
            else if (gear > 0)
            {
                float lowerRpm = coupled * gears[gear - 1] / gears[gear];
                if (lowerRpm < redline * 0.86f && (rpm < redline * 0.36f || (brake > 0.3f && rpm < redline * 0.60f))) Shift(-1);
            }
        }

        /// <summary>
        /// Câmbio automático contínuo (CVT) + embreagem centrífuga da PCX: não há marcha nem embreagem manual.
        /// A relação varia sem parar para manter o motor perto da faixa de potência; na largada o motor sobe
        /// de giro antes de a velocidade acompanhar (patinação da polia/centrífuga), como num scooter de verdade.
        /// </summary>
        void UpdateCvt(float dt)
        {
            float wheelRpm = Mathf.Abs(forwardSpeed) / (2f * Mathf.PI * wheelRadius) * 60f;
            float powerRpm = redline * cvtPowerFrac;
            // alvo de giro pela borboleta: lenta parado, sobe até a faixa de potência com o acelerador
            float tgt = Mathf.Lerp(idleRpm + 500f, powerRpm, Mathf.Clamp01(throttle));
            // relação total variável, limitada entre largada (torque) e topo (velocidade)
            cvtRatio = wheelRpm > 25f ? Mathf.Clamp(tgt / wheelRpm, cvtTop, cvtLaunch) : cvtLaunch;
            float coupled = wheelRpm * cvtRatio;

            // corte de giro (scooter corta no redline)
            limiterTimer -= dt;
            // Acoplado à roda, o CVT pode segurar o giro acima do limiar de retomada.
            // O corte precisa liberar pelo tempo também; antes ficava latched até soltar o gás.
            if (limiterCut) { if (rpm <= limiterResume || throttle < 0.05f || limiterTimer <= 0f) limiterCut = false; }
            else if (rpm >= redline && throttle > 0.1f)
            {
                limiterCut = true;
                limiterTimer = Random.Range(0.03f, 0.05f);
            }
            float ceiling = limiterCut ? redline - 150f : redline + 200f;

            // embreagem centrífuga: engata conforme o giro do motor (parado/no ar fica aberta)
            float engage = (parked || !grounded) ? 0f : Mathf.Clamp01((rpm - 2200f) / 1200f);
            slipping = false; slipDiff = 0f;
            if (engage < 0.1f || coupled < idleRpm)
            {
                // centrífuga aberta: o motor segue a borboleta
                float free = Mathf.Min(tgt, ceiling);
                rpm = Mathf.MoveTowards(rpm, Mathf.Max(free, idleRpm), (free > rpm ? 9000f * Mathf.Max(throttle, 0.25f) : 6000f) * dt);
            }
            else
            {
                float target = Mathf.Clamp(Mathf.Max(coupled, idleRpm), idleRpm, ceiling);
                if (throttle > 0.3f) target = Mathf.Min(Mathf.Max(target, tgt), ceiling); // sobe ao giro de potência e segura
                rpm = Mathf.MoveTowards(rpm, target, (target > rpm ? 11000f : 8000f) * dt);
                slipping = rpm > coupled + 200f;
            }
            rpm = Mathf.Clamp(rpm, idleRpm * 0.85f, redline + 300f);
        }

        void Shift(int dir)
        {
            int seguinte=Mathf.Clamp(gear+dir,0,gears.Length-1);if(seguinte==gear)return;
            gear = seguinte;
            sentidoCambio = (sbyte)(dir > 0 ? 1 : -1);
            shiftTimer = dir > 0 ? 0.1f : 0.16f;
            // Bloqueio do seletor não é motor sem ignição. Reduzidas e trocas
            // com embreagem puxada preservam a aceleração livre.
            shiftIgnicaoTimer=dir>0&&clutch<.3f&&rpm>redline*.24f?.055f:0f;
            trocaEscape = dir; embreagemTroca = clutch > .3f;   // a combustão no escape decide se a troca estala (UpdatePops)
        }

        float DriveForce()
        {
            if (!engineOn || Abastecendo || (Tanque != null && Tanque.Vazio)) return 0f;
            if (neutral || (limiterCut && !tranco) || reversing || Crashed) return 0f;
            if (cvt)
            {
                // embreagem centrífuga + CVT: sem tranco; a força sai pela relação variável atual
                float engageC = (parked || !grounded) ? 0f : Mathf.Clamp01((rpm - 2200f) / 1200f);
                if (engageC < 0.05f) return 0f;
                float fc = Torque(rpm) * throttle * ModoPotencia * engageC * cvtRatio * 0.9f / wheelRadius;
                float limC = gripMu * CargaTraseira() * mass * G * cosRua * TcFator;   // controle de tração (modo)
                RegistrarTracao(fc, limC);
                return Mathf.Min(fc, limC);
            }
            if (shiftTimer > 0f && clutch < 0.5f) return 0f;
            float engage = 1f - clutch;
            if (engage < 0.05f) return 0f;

            // Mesmo com a ignição cortada, a energia já armazenada no motor passa pela embreagem.
            float crank = limiterCut ? 0f : Torque(rpm) * throttle * ModoPotencia * engage;
            if (slipping && tranco)
                crank = Mathf.Max(crank, clutchCapNm * engage * Mathf.Clamp01((rpm - idleRpm) / 4000f)); // tranco da embreagem
            float f = crank * GearRatio(gear) * 0.9f / wheelRadius;
            float lim = gripMu * CargaTraseira() * mass * G * cosRua * TcFator;   // limite do pneu traseiro pela carga nele (× controle de tração do modo)
            RegistrarTracao(f, lim);
            return Mathf.Min(f, lim);
        }

        float CargaNoEscape => neutral || clutch > .85f || !grounded ? .3f : 1f;
        /// <summary>Ignição cortada com a injeção possivelmente aberta (limitador ou Athlon): mistura crua no escape.</summary>
        public bool CorteDeIgnicaoNoEscape => engineOn && throttle > .1f && (limiterCut || mods.athlon && rpm >= CorteAtual - 180f);
        public bool VisualEscondido => escGarupa || escGaragem;
        public EscapeCombustao CombustaoNoEscape => combustaoEscape;

        void UpdatePops(float dt)
        {
            if (exhaust == null) return;
            var escape = EscapeSistema.Garantir(this); escape.Atualizar(); if (escape.Ficha == null) return;
            bool corteSom=mods.athlon?throttle>.1f&&rpm>=CorteAtual-180f:limiterCut;
            int pops = RemapAjuste.PopsEfetivo(mods, ajusteRemap); var efeito = escape.Efeito;
            var e = new EntradaCombustao
            {
                valido = engineOn && !fallen && !Guardada && (!parked || TwoStep || neutral || clutch > .6f), cortando = corteSom, corteIgnicao = ajusteRemap.corteIgnicao, athlon = mods.athlon, original = basePop, doisPassos = TwoStep,
                rpm = rpm, corte = redline, acelerador = throttle, carga = CargaNoEscape, troca = trocaEscape, embreagem = embreagemTroca, perfil = efeito.PerfilMotor, pops = efeito.Quantidade * (efeito.UsaMapaPops && pops == 1 ? .8f : 1f), mistura = -ajusteRemap.mistura,
                tColetor = escape.Termica[RegiaoEscape.Coletor], tMiolo = .5f * (escape.Termica[RegiaoEscape.Camara] + escape.Termica[RegiaoEscape.Intermediario]), tCatalisador = escape.Termica[RegiaoEscape.Catalisador]
            };
            trocaEscape = 0;
            if (combustaoEscape.Passo(dt, e, escape.Ficha.combustao, out var ev)) exhaust.Disparar(ev);
        }

        // ------------------------------------------------------------------ visual
        /// <summary>
        /// Encosta os pneus no chão: mede o chão embaixo de cada roda, acompanha rampas e meio-fio,
        /// inclina a moto rolando sobre o perfil redondo do pneu e gira em volta do pneu que ficou no chão
        /// no grau (traseiro) e no RL (dianteiro).
        /// </summary>
        void UpdateGroundVisual(float dt)
        {
            if (leanPivot == null) return;
            float yf, yr;
            if (SimulandoRodas)
            {
                // Moto local: o chassi desenhado é o chassi físico (altura do rigidbody + arfagem da suspensão).
                // Não há troca de referência no ar nem filtro atrasando o desenho em relação à física.
                ReferenciaVisual(out yf, out yr);
                visYf = Mathf.Clamp(yf, -.18f, .28f);
                visYr = Mathf.Clamp(yr, -.18f, .28f);
                visInit = true;
            }
            else
            {
                int mask = ~(1 << 2);
                float baseY = transform.position.y;
                bool hf = Physics.Raycast(transform.TransformPoint(0f, 1.2f, frontContactZ), Vector3.down, out RaycastHit f, 2.2f, mask, QueryTriggerInteraction.Ignore);
                bool hr = Physics.Raycast(transform.TransformPoint(0f, 1.2f, rearContactZ), Vector3.down, out RaycastHit r, 2.2f, mask, QueryTriggerInteraction.Ignore);
                // No ar, os raios longos enxergavam a rua e anulavam a subida do rigidbody. Quando deixavam
                // de alcançá-la, o modelo saltava quase um metro de uma vez. O visual acompanha a física.
                if(!grounded){hf=false;hr=false;}

                if (hf && hr) { yf = f.point.y - baseY; yr = r.point.y - baseY; }
                else if (hf) { yf = yr = f.point.y - baseY; }
                else if (hr) { yf = yr = r.point.y - baseY; }
                else { yf = yr = -0.04f; } // no ar: rodas penduradas na posição normal
                yf=Mathf.Clamp(yf,-.18f,.28f);yr=Mathf.Clamp(yr,-.18f,.28f);

                float k = visInit ? 1f - Mathf.Exp(-30f * dt) : 1f;
                visYf = Mathf.Lerp(visYf, yf, k);
                visYr = Mathf.Lerp(visYr, yr, k);
                visInit = true;
            }

            float span = Mathf.Max(0.5f, frontContactZ - rearContactZ);
            float slope = Mathf.Clamp(Mathf.Atan2(visYr - visYf, span) * Mathf.Rad2Deg, -25f, 25f); // frente mais baixa = nariz para baixo
            float pivotZ = wheelie > 0f ? rearContactZ : (wheelie < 0f ? frontContactZ : 0f);
            float groundAtPivot = visYr + (visYf - visYr) * (pivotZ - rearContactZ) / span;

            AtualizarCursoVisual(dt);
            Quaternion rotBase = Quaternion.Euler(slope - wheelie, 0f, -lean);
            Quaternion rot = Quaternion.Euler(slope - wheelie - suspArf, 0f, -lean);
            // inclinando, a moto rola sobre o perfil redondo do pneu (tireCrown); no grau/RL ela gira em volta do
            // EIXO da roda que ficou no chão: o pneu continua encostado no asfalto em vez de atravessar ele
            float pivotH = Mathf.Lerp(tireCrown, Mathf.Max(wheelRadius, tireCrown), Mathf.Clamp01(Mathf.Abs(wheelie) / 4f));
            Vector3 p = new Vector3(0f, pivotH, pivotZ);
            // movimento vertical do chassi em relação às rodas: na moto local ele já está na altura do rigidbody
            float mov = SimulandoRodas ? 0f : heave;
            rot=LimitarCursoVisual(rotBase,p,slope,ref mov);
            if (!SimulandoRodas) heave = mov;
            // deitada ou muito inclinada: apoia na pedaleira / ponta do guidão em vez de afundar no chão
            float lift = 0f;
            if (Mathf.Abs(lean) > pegLean - 0.5f)
            {
                float sd = Mathf.Sign(lean);
                foreach (var q in new[] { new Vector3(pegPoint.x * sd, pegPoint.y, pegPoint.z), new Vector3(barEnd.x * sd, barEnd.y, barEnd.z), new Vector3(engineSide.x * sd, engineSide.y, engineSide.z) })
                {
                    float hgt = pivotH + (rot * (q - p)).y;
                    lift = Mathf.Max(lift, -hgt);
                }
            }
            leanPivot.localRotation = rot;
            visualBaseRot=rotBase;
            visualBasePos=new Vector3(0f,groundAtPivot+groundLift+pivotH+lift,pivotZ)-rotBase*p;
            leanPivot.localPosition = new Vector3(0f, groundAtPivot + groundLift + pivotH + lift + mov, pivotZ) - rot * p;
        }

        static float Flat2(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateGroundVisual(dt);
            if (Raspagem != null) Raspagem.Atualizar(dt);

            // guidão, garfo e roda da frente virando junto com a direção
            if (steerPivot != null)
            {
                float spd = Mathf.Abs(forwardSpeed);
                float target = usandoMobilidadePG2 ? mobilidadePG2.EstercoVisual : steer * MobilidadePG2.Esterco(spd, wheelbase);
                if (remote)
                    target = Mathf.Lerp(target, Mathf.Clamp(-lean - steer * 5f, -30f, 30f), MobilidadePG2.Suave(Mathf.InverseLerp(4f, 15f, wheelie)));
                // batente de direção da moto (MotoDirecao): o guidão para onde a moto real para,
                // sem a mesa/guidão atravessar tanque, carenagem ou quadro
                target = Mathf.Clamp(target, -batenteDirecao, batenteDirecao);
                visSteer = Mathf.Lerp(visSteer, target, 1f - Mathf.Exp(-(wheelie > 1f ? 8f : 5f) * dt));
                if (remote && temErgonomiaRemota) visSteer = Mathf.Clamp(estercoVisualRemoto, -batenteDirecao, batenteDirecao);
                steerPivot.localRotation = Quaternion.AngleAxis(visSteer, steerAxis.normalized);
            }

            if (wheelVisuals != null)
            {
                AtualizarEixosSuspensao();
                AtualizarBalanca();   // balança/pinça acompanham a suspensão, sem girar com o pneu
                // roda da frente no ar vai perdendo giro (e para rápido se frear)
                if (wheelie < 2f) frontSpin = forwardSpeed;
                else frontSpin = Mathf.MoveTowards(frontSpin * Mathf.Exp(-0.25f * dt), 0f, (input != null ? input.Brake : 0f) * 40f * dt);
                for (int i = 0; i < wheelVisuals.Length; i++)
                {
                    var w = wheelVisuals[i];
                    if (w == null) continue;
                    float v = i == 0 ? frontSpin : (wheelie < -2f ? forwardSpeed * 1.02f : forwardSpeed * RearSpinK());
                    w.Rotate(Vector3.right, v / wheelRadius * Mathf.Rad2Deg * dt, Space.Self);
                }
            }

            UpdateTurbo(dt);      // MotoMods.cs
            UpdateDriftFx(dt);    // marca de pneu, fumaça e chiado (MotoDerrapagem.cs)

            if(remote)AtualizarEstadoAudio();
        }

        void AtualizarEstadoAudio()
        {
            if (engineAudio != null)
            {
                engineAudio.rpm = Mathf.Max(rpm, 300f);
                engineAudio.combustao=engineOn;
                engineAudio.ignicaoCortada=limiterCut||shiftIgnicaoTimer>0f;
                engineAudio.carga=remote?cargaAudioRemota:neutral||clutch>.85f||!grounded?.18f:Mathf.Lerp(.45f,1f,throttle);
                engineAudio.master = (Guardada ? 0f : engineOn ? Mathf.Clamp01(rpm / Mathf.Max(600f, idleRpm * 0.7f)) : Mathf.Clamp01(rpm / idleRpm) * 0.8f)
                                     * KxSomMix.Motor(remote) * (somVeiculo != null ? somVeiculo.GanhoLod : 1f);
                // Não zera mais o throttle do áudio no corte/troca: quem silencia a combustão é o envelope de
                // corte de ignição (ignicaoCortada, no EngineAudio). Zerar os dois juntos picotava o som no
                // corte com a embreagem puxada e estalava na retomada. O throttle do áudio segue o real.
                // Autoblip (S1000RR, Brutale Serie Oro, Streetfighter V4 S): na redução sem embreagem a eletrônica
                // abre a borboleta por ~0,1 s para casar o giro. A física já leva o giro ao acoplado; o som recebe
                // a carga da acelerada, sem pipoco artificial.
                bool blip = fisica != null && fisica.Autoblip && sentidoCambio < 0 && shiftTimer > 0.04f && clutch < 0.3f && engineOn;
                engineAudio.throttle = blip ? Mathf.Max(throttle, 0.42f) : throttle;
                if (blip) engineAudio.carga = Mathf.Max(engineAudio.carga, 0.8f);
            }
        }
    }

    /// <summary>
    /// Mãos no guidão de uma moto, medidas na malha real com o KxBlender/kx_piloto.py (função medir_manete e a
    /// calibração das mãos). Tudo no quadro de cada manopla, a partir do ponto da manopla do jogo: t ao longo da
    /// manopla (para fora), f para a frente do guidão, u para cima. O lado esquerdo usa o mesmo quadro espelhado.
    /// </summary>
    [System.Serializable]
    public sealed class MaosFicha
    {
        public float raioManopla = 0.016f;             // raio da borracha
        public Vector2 centroDir, centroEsq;           // desvio (f, u) do centro real da borracha em relação ao ponto do jogo
        public Vector3[] maneteDir, maneteEsq;         // 3 pontos (t, f, u) da linha do centro do manete (de dentro para fora)
        public float raioManete = 0.005f;              // meia espessura do manete
        // indo ao manete a mão se ajeita para os dedos alcançarem: (giro no eixo da manopla, guinada, inclinação) em graus
        public Vector3 giroDir, giroEsq;
        // e se desloca: (avanço por cima da manopla, deslize para dentro), em metros
        public Vector2 deslocDir, deslocEsq;
        // quantos dedos vão ao manete (a partir do indicador); os outros continuam abraçando a manopla
        public int dedosDir = 2, dedosEsq = 4;

        static Vector3[] L(float t0, float f0, float u0, float t1, float f1, float u1, float t2, float f2, float u2) =>
            new[] { new Vector3(t0, f0, u0), new Vector3(t1, f1, u1), new Vector3(t2, f2, u2) };

        // ------------------------------------------------------------ fichas (iguais às do kx_piloto.py)
        public static MaosFicha XJ6F => new MaosFicha
        {
            raioManopla = 0.0165f, raioManete = 0.0052f,
            centroDir = new Vector2(-0.004f, 0.001f), centroEsq = new Vector2(-0.002f, -0.002f),
            maneteDir = L(-0.060f, 0.068f, -0.013f, -0.020f, 0.080f, -0.017f, 0.015f, 0.095f, -0.022f),
            maneteEsq = L(-0.060f, 0.068f, -0.013f, -0.020f, 0.080f, -0.016f, 0.015f, 0.096f, -0.021f),
            giroDir = new Vector3(0f, 0f, 0f), giroEsq = new Vector3(12f, 25f, 0f),
            deslocDir = new Vector2(0.01f, 0f), deslocEsq = new Vector2(0.02f, 0.015f),
            dedosDir = 1, dedosEsq = 2,
        };
        public static MaosFicha CG => new MaosFicha
        {
            raioManopla = 0.0155f, raioManete = 0.0085f,
            centroDir = new Vector2(-0.005f, -0.001f), centroEsq = new Vector2(0.006f, 0f),
            maneteDir = L(-0.060f, 0.059f, -0.004f, -0.020f, 0.056f, -0.001f, 0.030f, 0.074f, -0.001f),
            maneteEsq = L(-0.060f, 0.067f, -0.005f, -0.020f, 0.067f, 0.000f, 0.030f, 0.084f, 0.000f),
            giroDir = new Vector3(0f, 0f, 0f), giroEsq = new Vector3(0f, 0f, 0f),
            deslocDir = new Vector2(0f, 0f), deslocEsq = new Vector2(0.01f, 0f),
            dedosDir = 2, dedosEsq = 3,
        };
        public static MaosFicha PCX => new MaosFicha
        {
            raioManopla = 0.0160f, raioManete = 0.0052f,
            centroDir = new Vector2(0f, -0.003f), centroEsq = new Vector2(0f, -0.003f),
            maneteDir = L(-0.060f, 0.061f, -0.005f, -0.020f, 0.063f, -0.007f, 0.030f, 0.081f, -0.009f),
            maneteEsq = L(-0.060f, 0.068f, -0.015f, -0.020f, 0.070f, -0.017f, 0.030f, 0.090f, -0.018f),
            giroDir = new Vector3(0f, 0f, 0f), giroEsq = new Vector3(12f, 15f, 0f),
            deslocDir = new Vector2(0.02f, 0f), deslocEsq = new Vector2(0.02f, 0.015f),
            dedosDir = 2, dedosEsq = 3,
        };
        public static MaosFicha CB500X => new MaosFicha
        {
            raioManopla = 0.0138f, raioManete = 0.0066f,
            centroDir = new Vector2(-0.006f, 0f), centroEsq = new Vector2(-0.007f, 0f),
            maneteDir = L(-0.060f, 0.074f, -0.023f, -0.020f, 0.068f, -0.021f, 0.030f, 0.083f, -0.026f),
            maneteEsq = L(-0.060f, 0.064f, -0.020f, -0.020f, 0.071f, -0.021f, 0.030f, 0.102f, -0.030f),
            giroDir = new Vector3(12f, 0f, 0f), giroEsq = new Vector3(0f, 25f, 0f),
            deslocDir = new Vector2(0f, 0.015f), deslocEsq = new Vector2(0.02f, 0.015f),
            dedosDir = 1, dedosEsq = 2,
        };
        public static MaosFicha Twister => new MaosFicha
        {
            raioManopla = 0.0148f, raioManete = 0.0055f,
            centroDir = new Vector2(-0.0015f, 0.0025f), centroEsq = new Vector2(-0.003f, 0.0025f),
            maneteDir = L(-0.060f, 0.076f, -0.009f, -0.020f, 0.083f, -0.010f, 0.030f, 0.117f, -0.016f),
            maneteEsq = L(-0.060f, 0.072f, -0.006f, -0.020f, 0.081f, -0.008f, 0.030f, 0.109f, -0.014f),
            giroDir = new Vector3(12f, 25f, 0f), giroEsq = new Vector3(12f, 0f, 15f),
            deslocDir = new Vector2(0.02f, 0.015f), deslocEsq = new Vector2(0.02f, 0.015f),
            dedosDir = 2, dedosEsq = 2,
        };
        public static MaosFicha S1000RR => new MaosFicha
        {
            raioManopla = 0.0178f, raioManete = 0.0060f,
            centroDir = new Vector2(-0.002f, -0.002f), centroEsq = new Vector2(-0.003f, 0.004f),
            maneteDir = L(-0.060f, 0.081f, -0.035f, -0.020f, 0.084f, -0.033f, 0.030f, 0.104f, -0.036f),
            maneteEsq = L(-0.060f, 0.064f, -0.026f, -0.020f, 0.067f, -0.029f, 0.025f, 0.080f, -0.035f),
            giroDir = new Vector3(12f, 0f, 0f), giroEsq = new Vector3(0f, 25f, 0f),
            deslocDir = new Vector2(0.02f, 0f), deslocEsq = new Vector2(0.02f, 0f),
            dedosDir = 1, dedosEsq = 2,
        };
    }
}
