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
        public float frontContactZ = 0.72f, rearContactZ = -0.72f; // onde cada pneu toca o chão
        public float tireCrown = 0.07f;              // raio do perfil do pneu (a moto inclina rolando sobre ele)
        public float groundLift = 0.003f;            // folga mínima para o pneu não "piscar" com o asfalto
        public ExhaustFx exhaust;
        public EngineAudio engineAudio;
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
            frontBrakeG = f.FreioDiantG;
            rearBrakeG = f.FreioTrasG;
            dragCdA = f.DragCdA;
            idleRpm = f.Idle;
            redline = f.Corte;
            limiterResume = Mathf.Max(idleRpm + 200f, redline - 350f);
            engBrakeK = f.EngBrakeK;
            clutchCapNm = f.EmbreagemNm;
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

            if (engineAudio != null)
            {
                engineAudio.idleRpm = idleRpm;
                engineAudio.redline = redline;
                engineAudio.firesPerRev = f.ExplosoesPorVolta;
                engineAudio.cylAmp = (f.CilAmp != null && f.CilAmp.Length > 0) ? f.CilAmp : engineAudio.cylAmp;
                engineAudio.combTubeSec = f.ColetorSeg;
                engineAudio.combMix = f.ColetorMix;
                engineAudio.screamAmount = f.Grito;
                engineAudio.intakeAmount = f.Admissao;
                engineAudio.lumpiness = f.Aspereza;
                engineAudio.popLevel = popLevel;
                engineAudio.rpm = idleRpm;
            }
            GuardarBase();   // valores de fábrica desta moto + peças da oficina por cima (MotoMods.cs)
        }

        [Header("Grau e RL")]
        public float cgHeight = 0.68f;          // centro de massa (moto + piloto) acima do chão
        public float cgFromRear = 0.70f;        // distância do pneu traseiro até o centro de massa
        public float frontBrakeG = 1.05f;       // freio dianteiro cheio (em "g")
        public float rearBrakeG = 0.45f;        // freio traseiro cheio
        public float clutchCapNm = 140f;        // torque que a embreagem passa quando solta seca (tranco)

        [Header("Suspensão")]
        public float restLength = 0.6f;
        public float springK = 35000f;
        public float damperC = 3500f;

        static readonly Vector3[] SuspPoints = { new Vector3(0, 0.6f, 0.72f), new Vector3(0, 0.6f, -0.72f) };
        const float G = 9.81f;

        Rigidbody rb;
        readonly float[] prevComp = new float[2];
        int gear;
        float rpm = IdleRpm, throttle, brake, rearBrake, clutch, steer, lean, yawRate, forwardSpeed;
        float visSteer, visYf, visYr;
        bool visInit;
        float shiftTimer, limiterTimer, reverseTimer, popTimer, prevThrottle;
        float wheelie, wheelieVel, crashTimer, driveForce, slipDiff, engBrakeF, body, prevBodyIn, pumpCooldown, frontSpin;
        int popBurst;
        bool grounded, manual, limiterCut, reversing, neutral, slipping, parked, tailContact;
        bool fallen, engineOn = true;
        float fallLean, fallVel, pickup = -1f, tailTime;
        float tailAngle = 74f, pegLean = 48f;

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
        /// <summary>Moto parada no descanso lateral (piloto desceu).</summary>
        public bool Parked => parked;
        public float TailAngle => tailAngle;

        public void SetParked(bool p)
        {
            parked = p;
            if (p) { neutral = true; throttle = 0f; clutch = 0f; wheelie = 0f; wheelieVel = 0f; }
            else
            {
                neutral = false; gear = 0;
                if (!engineOn) { engineOn = true; rpm = 250f; } // partida: motor de arranque e pega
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
            float dz = tailPoint.z - rearContactZ, dy = tailPoint.y - ax;
            tailAngle = 80f;
            for (float a = 30f; a < 89f; a += 0.25f)
            {
                float r = a * Mathf.Deg2Rad;
                if (ax + dy * Mathf.Cos(r) + dz * Mathf.Sin(r) <= 0.005f) { tailAngle = a; break; }
            }
            float px = Mathf.Abs(pegPoint.x), py = pegPoint.y - rc;
            pegLean = 55f;
            for (float a = 25f; a < 60f; a += 0.25f)
            {
                float r = a * Mathf.Deg2Rad;
                if (rc + py * Mathf.Cos(r) - px * Mathf.Sin(r) <= 0.005f) { pegLean = a; break; }
            }
        }
        public bool Manual => manual;
        static readonly float[] PumpGearK = { 1f, 1f, 0.95f, 0.85f, 0.7f, 0.55f };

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
            rb.position = pos;
            rb.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            gear = 0; rpm = idleRpm; forwardSpeed = 0; yawRate = 0; lean = 0; steer = 0;
            wheelie = 0f; wheelieVel = 0f; crashTimer = 0f; neutral = false; body = 0f; frontSpin = 0f;
            fallen = false; pickup = -1f; engineOn = true; tailTime = 0f; tailContact = false;
            popBurst = 0;
        }

        float GearRatio(int g) => cvt ? cvtRatio : gears[g] * primaryRatio * finalDrive;

        /// <summary>Torque do motor (Nm) na curva real da moto; sem ficha, usa a curva da XJ6.</summary>
        // torque da ficha da moto x peças da oficina (remap e turbo, MotoMods.cs)
        float Torque(float r) => (fisica != null ? fisica.TorqueEm(r) : TorqueXJ6(r)) * ModTorqueK();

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
                if (input != null) input.ConsumeReset();   // R a pé não traz a moto guardada de volta
                return;
            }
            float dt = Time.fixedDeltaTime;
            ReadInput(dt);

            // ---------- suspensão ----------
            grounded = false;
            int mask = ~(1 << 2); // ignora a própria moto (layer Ignore Raycast)
            for (int i = 0; i < 2; i++)
            {
                Vector3 o = transform.TransformPoint(SuspPoints[i]);
                if (Physics.Raycast(o, Vector3.down, out RaycastHit hit, restLength + 0.3f, mask, QueryTriggerInteraction.Ignore))
                {
                    grounded = true;
                    float comp = restLength - hit.distance;
                    float vel = (comp - prevComp[i]) / dt;
                    prevComp[i] = comp;
                    float f = Mathf.Max(0f, comp * springK + vel * damperC);
                    rb.AddForce(Vector3.up * f);
                }
                else prevComp[i] = 0f;
            }

            Vector3 v = rb.linearVelocity;
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            forwardSpeed = Vector3.Dot(v, fwd);
            float side = Vector3.Dot(v, right);
            float vy = v.y;

            UpdateEngine(dt);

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

            if (grounded)
            {
                float spd = Mathf.Abs(forwardSpeed);
                float sign = Mathf.Sign(forwardSpeed);

                // ré "empurrando com os pés"
                if (brake > 0.5f && throttle < 0.05f && spd < 0.4f) reverseTimer += dt; else if (brake < 0.1f || throttle > 0.1f) reverseTimer = 0f;
                reversing = reverseTimer > 0.6f && !Crashed && !parked;

                driveForce = rearDown ? DriveForce() : 0f;
                UpdateDrift(dt);                                    // botão DERRAPAR (MotoDerrapagem.cs)
                driveForce *= 1f - 0.3f * drift;                    // pneu de trás escorregando: tração cai
                float drag = 0.5f * 1.2f * dragCdA * forwardSpeed * forwardSpeed * sign;
                float rolling = spd > 0.1f ? 0.015f * mass * G * sign : 0f;
                float engage = (neutral || cvt) ? (cvt ? Mathf.Clamp01((rpm - 2200f) / 1200f) : 0f) : 1f - clutch;
                float engBrake = (throttle < 0.1f && shiftTimer <= 0f && !reversing && spd > 2f && rearDown) ? (rpm / redline) * 550f * engBrakeK * sign * engage : 0f;
                engBrakeF = engBrake * sign;
                forwardSpeed += (driveForce - drag - rolling - engBrake) / mass * dt;

                if (reversing)
                    forwardSpeed = Mathf.MoveTowards(forwardSpeed, -1.5f, 3f * dt);
                else
                {
                    brakeDecel = (frontDown ? brake * frontBrakeG : 0f) * G + (rearDown ? RearBrakeDecel() : 0f) + DriftDecel();
                    float d = brakeDecel * dt;
                    forwardSpeed = forwardSpeed > 0 ? Mathf.Max(0f, forwardSpeed - d) : Mathf.Min(0f, forwardSpeed + d);
                }

                // pneu: limita a velocidade lateral pela aderência
                // derrapando: o pneu de trás perde a aderência lateral e a traseira escorrega
                side = Mathf.MoveTowards(side, 0f, gripMu * G * dt * 1.5f * (1f - 0.8f * drift));

                // direção (modelo de bicicleta) com limite de aderência. Com a frente no ar, quase não vira.
                spd = Mathf.Abs(forwardSpeed);
                float maxSteerDeg = Mathf.Lerp(32f, 3.5f, Mathf.InverseLerp(0f, 40f, spd));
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

                if (Crashed) forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, 6f * dt);
                if (tailContact) forwardSpeed = Mathf.MoveTowards(forwardSpeed, 0f, 1.8f * dt); // atrito da rabeta no asfalto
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
                yawRate *= 0.98f;
                rb.angularVelocity = new Vector3(0f, yawRate, 0f);
            }

            UpdateWheelie(dt, brakeDecel);

            // inclinação real da curva: tan(lean) = v * yawRate / g
            float leanTarget = Mathf.Atan(forwardSpeed * yawRate / G) * Mathf.Rad2Deg;
            // a pedaleira encosta no chão: não deita mais que isso (e raspa)
            leanTarget = Mathf.Clamp(leanTarget, -pegLean, pegLean);
            leanTarget *= 1f - 0.45f * drift;   // de lado, a moto deita menos do que numa curva com aderência
            if (parked) leanTarget = -kickstandLean;
            lean = Mathf.Lerp(lean, leanTarget, 1f - Mathf.Exp((parked ? -3f : -6f) * dt));

            UpdatePops(dt);

            if (transform.position.y < -20f) KxGame.Instance?.ResetBikeToTrack();
        }

        /// <summary>
        /// Freio traseiro efetivo. Com a frente no ar o botão FREIO vira freio traseiro (o único que funciona) e,
        /// como todo o peso está no pneu de trás, ele segura até ~0,95 g (no chão, 0,45 g).
        /// </summary>
        float RearBrakeInput() => wheelie > 2f ? Mathf.Max(rearBrake, brake) : rearBrake;
        float RearBrakeDecel()
        {
            float g = Mathf.Lerp(rearBrakeG, 0.95f, Mathf.InverseLerp(0f, 15f, wheelie));
            return RearBrakeInput() * g * G;
        }

        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        // ------------------------------------------------------------------ grau e RL
        /// <summary>
        /// Gira a moto em volta do pneu traseiro (grau) ou do dianteiro (RL).
        /// Grau: a aceleração empurra o centro de massa para trás e levanta a frente; a gravidade puxa de volta.
        /// RL: a frenagem joga o centro de massa para frente e levanta a traseira.
        /// </summary>
        void UpdateWheelie(float dt, float brakeDecel)
        {
            float L = Mathf.Max(1f, frontContactZ - rearContactZ);
            float a = cgFromRear, h = cgHeight;
            float back = Mathf.Max(body, 0f), front = Mathf.Max(-body, 0f);
            // no alto do grau o piloto já está sentado em cima da moto: jogar o corpo para trás só ajuda a tirar a frente do chão
            float riseK = 1f - 0.7f * Mathf.Clamp01((wheelie - 10f) / 25f);
            a += -0.18f * back * riseK + 0.12f * front;   // corpo para trás tira peso da frente; para frente, põe
            h += 0.03f * back * riseK + 0.04f * front;
            float assistDamp = 0f;
            float b = L - a;

            float accel = (driveForce - engBrakeF) / mass;   // fechar o acelerador (freio motor) puxa a frente para baixo
            // tranco da embreagem: a energia do motor girando alto vai de uma vez para a roda e a frente pula
            if (slipping && rearBrake < 0.2f) accel += slipDiff / 1000f * 2.2f * (1f - clutch) * Mathf.Max(throttle, 0.3f);
            float rearDecel = RearBrakeDecel();
            // freando não existe acelerador: quem freia no grau fecha a mão
            if (RearBrakeInput() > 0.3f) accel = Mathf.Min(accel, (driveForce * (1f - RearBrakeInput()) - engBrakeF) / mass);
            float frontDecel = brake * frontBrakeG * G;
            if (!grounded) { accel = 0f; rearDecel = 0f; frontDecel = 0f; }
            if (Crashed) { accel = 0f; }

            float th = wheelie * Mathf.Deg2Rad;
            float moment, inertia;
            if (wheelie > 0f || (wheelie == 0f && (accel > 0.5f || (back > 0.5f && throttle > 0.5f))))
            {
                // em volta do pneu traseiro
                float x = a * Mathf.Cos(th) - h * Mathf.Sin(th);
                float y = a * Mathf.Sin(th) + h * Mathf.Cos(th);
                // chegando no ponto de equilíbrio o piloto dosa a mão sozinho (como na vida real): o acelerador
                // segurado leva a moto até perto do ponto e ela sobe devagar, dando tempo de frear ou aliviar
                float bal = Mathf.Atan2(a, h) * Mathf.Rad2Deg;
                float near = wheelieVel > 0f ? Mathf.Clamp01((wheelie - (bal - 20f)) / 18f) : 0f;
                assistDamp = 3f * near;
                // corpo para trás + puxar o guidão com o motor empurrando: ajuda a tirar a frente do chão
                // (forte no começo, some conforme a frente sobe)
                float pull = grounded && !Crashed && wheelieVel >= -0.5f
                    ? 2.0f * back * Mathf.Clamp01((throttle - 0.2f) / 0.5f) * Mathf.Max(0f, 1f - wheelie / 25f) : 0f;
                moment = (accel * (1f - 0.9f * near) - rearDecel) * y - G * x + pull;   // por unidade de massa
                inertia = a * a + h * h + 0.30f;   // moto + piloto + roda girando (giroscópio) deixam o grau mais lento e dosável
                if (wheelie == 0f && moment <= 0f) { wheelieVel = 0f; return; }
            }
            else
            {
                // em volta do pneu dianteiro (ângulo negativo)
                float t = -th;
                float x = b * Mathf.Cos(t) - h * Mathf.Sin(t);
                float y = b * Mathf.Sin(t) + h * Mathf.Cos(t);
                float decel = (wheelie < -2f ? frontDecel : brakeDecel) - accel;
                if (Mathf.Abs(forwardSpeed) < 0.3f) decel = 0f; // parado não tem frenagem
                moment = -(decel * y - G * x);                       // negativo levanta a traseira
                inertia = b * b + h * h + 0.30f;
                if (wheelie == 0f && moment >= 0f) { wheelieVel = 0f; return; }
            }

            wheelieVel += moment / inertia * dt;                      // rad/s
            wheelieVel *= Mathf.Exp(-(2.0f + assistDamp) * dt);   // suspensão e o piloto segurando no guidão amortecem
            float prev = wheelie;
            wheelie += wheelieVel * Mathf.Rad2Deg * dt;

            // voltou para o chão
            if ((prev > 0f && wheelie <= 0f) || (prev < 0f && wheelie >= 0f))
            {
                if (Mathf.Abs(wheelieVel) > 1.2f) exhaust?.chaseCamera?.Shake(Mathf.Clamp01(Mathf.Abs(wheelieVel) * 0.05f));
                wheelie = 0f;
                wheelieVel = 0f;
            }

            // rabeta bateu no chão: passou do ponto de equilíbrio. Batendo forte ou ainda acelerando, a moto
            // dá o looping para trás e o piloto cai; só um toque leve com o acelerador fechado ela volta.
            tailContact = false;
            if (wheelie >= tailAngle)
            {
                float impact = wheelieVel;
                wheelie = tailAngle;
                tailContact = true;
                tailTime += dt;
                // só cai se bater muito forte, se insistir no acelerador apoiado na rabeta, ou se ficar parado nela
                bool fighting = RearBrakeInput() > 0.2f || body < -0.2f;
                if (impact > 2.2f || (throttle > 0.7f && tailTime > 0.9f) || (!fighting && tailTime > 2.5f)) { Crash(true); return; }
                if (wheelieVel > 0f) wheelieVel = -wheelieVel * 0.35f;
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
                steer = Mathf.MoveTowards(steer, -1f, 2f * dt); // guidão virado para a esquerda no descanso
                return;
            }
            float thIn = Crashed ? 0f : input.Throttle;
            // no grau o acelerador é dosado: no teclado ele sobe e desce aos poucos para dar para equilibrar
            float thRate = wheelie > 3f ? (thIn > throttle ? 1.0f : 3.5f) : 5f;   // abrir devagar, fechar rápido
            throttle = Mathf.MoveTowards(throttle, thIn, thRate * dt);
            brake = Mathf.MoveTowards(brake, input.Brake, 6f * dt);
            rearBrake = Mathf.MoveTowards(rearBrake, input.RearBrake, 6f * dt);
            // puxar a embreagem é rápido; soltar de uma vez dá o "tranco"
            clutch = Mathf.MoveTowards(clutch, input.Clutch, (input.Clutch > clutch ? 10f : 9f) * dt);
            body = Mathf.MoveTowards(body, Crashed ? 0f : input.Body, 4f * dt);
            pumpCooldown -= dt;
            // puxão para empinar: o piloto comprime a suspensão, puxa o guidão e joga o corpo para trás
            // Funciona em qualquer marcha: o que decide é a força na roda (marcha x giro x acelerador).
            // 1ª sobe sozinha; 2ª a partir de ~30 km/h; 3ª com giro alto (~70-90 km/h); 4ª acima de ~100 km/h;
            // 5ª só bem embalada; 6ª quase nunca (só com tranco de embreagem).
            if (input.Body > 0.5f && prevBodyIn <= 0.5f && pumpCooldown <= 0f && grounded && !Crashed && !neutral && !cvt
                && wheelie < 5f && clutch < 0.5f && throttle > 0.35f && SpeedKmh < 175f)
            {
                float gearK = PumpGearK[Mathf.Clamp(gear, 0, PumpGearK.Length - 1)];
                float rpmK = Mathf.Clamp((rpm - 2500f) / 5000f, 0.35f, 1f);
                float torqueK = Torque(rpm) / 59.7f * throttle * rpmK;
                wheelieVel = Mathf.Max(wheelieVel, 0f) + 1.6f * gearK * torqueK;
                if (wheelie <= 0f) wheelie = 0.3f;
                pumpCooldown = 0.7f;
            }
            prevBodyIn = input.Body;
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
                    if (neutral) { neutral = false; gear = 0; shiftTimer = 0.12f; }
                    else if (gear < gears.Length - 1) Shift(+1);
                }
                if (input.ConsumeShiftDown())
                {
                    manual = true;
                    if (!neutral && gear > 0) Shift(-1);
                    else if (!neutral && gear == 0 && SpeedKmh < 25f) { neutral = true; shiftTimer = 0.12f; } // 1ª -> ponto morto
                }
                if (input.ConsumeToggleAuto()) { manual = !manual; if (!manual) neutral = false; }
            }
            if (input.ConsumeReset()) KxGame.Instance?.ResetBikeToTrack();
        }

        // ------------------------------------------------------------------ motor, embreagem e corte de giro
        void UpdateEngine(float dt)
        {
            if (!engineOn)
            {
                rpm = Mathf.MoveTowards(rpm, 0f, 4000f * dt);   // motor apagando
                limiterCut = false; slipping = false; slipDiff = 0f;
                return;
            }
            if (rpm < idleRpm) rpm = Mathf.MoveTowards(rpm, idleRpm, 2500f * dt); // pegando depois da partida
            if (cvt) { UpdateCvt(dt); return; }

            float wheelRpm = Mathf.Abs(forwardSpeed) / (2f * Mathf.PI * wheelRadius) * 60f;
            float coupled = wheelRpm * GearRatio(gear);
            bool rearAir = wheelie < -2f;
            float engage = (neutral || reversing || !grounded || rearAir) ? 0f : 1f - clutch;
            bool autoLaunch = !neutral && gear == 0 && clutch < 0.05f && coupled < 3800f; // embreagem automática na saída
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
                if (!mods.athlon && Random.value < (engage < 0.2f ? 0.4f : 0.25f)) exhaust?.Pop(Random.Range(0.35f, 0.9f) * popLevel);
            }
            // pipocos do Athlon no corte: rajada ritmada (pá-pá-pá-pá) enquanto estiver segurando no corte
            athlonCorte = mods.athlon && throttle > 0.1f && rpm >= corte - queda - 60f;
            if (athlonCorte)
            {
                athlonPopT -= dt;
                if (athlonPopT <= 0f)
                {
                    exhaust?.Pop(Random.Range(0.6f, 1f) * Mathf.Max(popLevel, 0.6f));
                    athlonPopT = Random.Range(0.06f, 0.12f);
                }
            }
            cut = limiterCut;

            float freeTarget = cut ? idleRpm : idleRpm + throttle * (corte + 400f - idleRpm);
            slipping = false;
            slipDiff = 0f;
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
            if (limiterCut) { if (rpm <= limiterResume || throttle < 0.05f) limiterCut = false; }
            else if (rpm >= redline && throttle > 0.1f)
            {
                limiterCut = true;
                limiterTimer = Random.Range(0.03f, 0.05f);
                if (Random.value < 0.25f) exhaust?.Pop(Random.Range(0.3f, 0.6f) * popLevel);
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
            gear = Mathf.Clamp(gear + dir, 0, gears.Length - 1);
            shiftTimer = dir > 0 ? 0.1f : 0.16f;
            if (exhaust == null) return;
            if (dir > 0 && throttle > 0.6f) exhaust.Pop(0.9f * popLevel);           // estalo do quickshifter
            if (dir < 0 && rpm > redline * 0.45f) { popBurst += 2; popTimer = 0.05f; } // blip na redução
        }

        float DriveForce()
        {
            if (neutral || limiterCut || reversing || Crashed) return 0f;
            if (cvt)
            {
                // embreagem centrífuga + CVT: sem tranco; a força sai pela relação variável atual
                float engageC = (parked || !grounded) ? 0f : Mathf.Clamp01((rpm - 2200f) / 1200f);
                if (engageC < 0.05f) return 0f;
                float fc = Torque(rpm) * throttle * engageC * cvtRatio * 0.9f / wheelRadius;
                return Mathf.Min(fc, gripMu * mass * G);
            }
            if (shiftTimer > 0f && clutch < 0.5f) return 0f;
            float engage = 1f - clutch;
            if (engage < 0.05f) return 0f;

            float crank = Torque(rpm) * throttle * engage;
            if (slipping && clutch > 0.02f)
                crank = Mathf.Max(crank, clutchCapNm * engage * Mathf.Clamp01((rpm - idleRpm) / 4000f)); // tranco da embreagem
            float f = crank * GearRatio(gear) * 0.9f / wheelRadius;
            return Mathf.Min(f, gripMu * mass * G); // limite do pneu traseiro (com toda a carga atrás)
        }

        void UpdatePops(float dt)
        {
            if (exhaust == null) return;
            // intensidade por moto: um 125/scooter quase não pipoca; a força nunca passa de popLevel (pipocos
            // reais, não exagerados). popLevel muito baixo = sem estouros.
            prevThrottle = Mathf.Max(prevThrottle, 0f);
            if (popLevel < 0.03f) { prevThrottle = throttle; popBurst = 0; return; }

            // soltou o acelerador em giro alto: sequência curta de estalos na desaceleração
            // props and bangs (oficina): sequência mais longa e mais forte, a partir de giro mais baixo
            bool pb = mods.propsBangs;
            if (prevThrottle > 0.5f && throttle < 0.15f && rpm > redline * (pb ? 0.4f : 0.55f))
            {
                popBurst = pb ? Random.Range(5, 10) : Random.Range(2, 5);
                popTimer = 0.03f;
            }
            prevThrottle = throttle;

            // Athlon: soltou o acelerador com giro, fica pipocando sem parar até o giro cair (o "pipoco" do módulo)
            if (mods.athlon && !athlonCorte && throttle < 0.1f && rpm > redline * 0.3f && engineOn && !fallen)
            {
                athlonPopT -= dt;
                if (athlonPopT <= 0f)
                {
                    float rk = Mathf.InverseLerp(redline * 0.3f, redline * 0.9f, rpm);
                    exhaust.Pop(Mathf.Lerp(0.45f, 0.95f, rk) * Mathf.Max(popLevel, 0.6f) * Random.Range(0.8f, 1.05f));
                    athlonPopT = Mathf.Lerp(0.2f, 0.07f, rk) * Random.Range(0.7f, 1.3f);
                }
                popBurst = 0;
                return;
            }
            if (popBurst > 0)
            {
                popTimer -= dt;
                if (popTimer <= 0f)
                {
                    exhaust.Pop(Random.Range(pb ? 0.6f : 0.45f, pb ? 1f : 0.8f) * popLevel);
                    popBurst--;
                    popTimer = pb ? Random.Range(0.04f, 0.12f) : Random.Range(0.05f, 0.17f);
                }
            }
            else if (throttle < 0.1f && rpm > redline * (pb ? 0.35f : 0.45f) && Random.value < dt * (pb ? 5f : 2f) * (rpm / redline))
            {
                exhaust.Pop(Random.Range(0.25f, 0.55f) * popLevel); // estalos soltos na desaceleração
            }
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
            int mask = ~(1 << 2);
            float baseY = transform.position.y;
            bool hf = Physics.Raycast(transform.TransformPoint(0f, 1.2f, frontContactZ), Vector3.down, out RaycastHit f, 2.2f, mask, QueryTriggerInteraction.Ignore);
            bool hr = Physics.Raycast(transform.TransformPoint(0f, 1.2f, rearContactZ), Vector3.down, out RaycastHit r, 2.2f, mask, QueryTriggerInteraction.Ignore);

            float yf, yr;
            if (hf && hr) { yf = f.point.y - baseY; yr = r.point.y - baseY; }
            else if (hf) { yf = yr = f.point.y - baseY; }
            else if (hr) { yf = yr = r.point.y - baseY; }
            else { yf = yr = -0.04f; } // no ar: rodas penduradas na posição normal

            float k = visInit ? 1f - Mathf.Exp(-30f * dt) : 1f;
            visYf = Mathf.Lerp(visYf, yf, k);
            visYr = Mathf.Lerp(visYr, yr, k);
            visInit = true;

            float span = Mathf.Max(0.5f, frontContactZ - rearContactZ);
            float slope = Mathf.Clamp(Mathf.Atan2(visYr - visYf, span) * Mathf.Rad2Deg, -25f, 25f); // frente mais baixa = nariz para baixo
            float pivotZ = wheelie > 0f ? rearContactZ : (wheelie < 0f ? frontContactZ : 0f);
            float groundAtPivot = visYr + (visYf - visYr) * (pivotZ - rearContactZ) / span;

            Quaternion rot = Quaternion.Euler(slope - wheelie, 0f, -lean);
            // inclinando, a moto rola sobre o perfil redondo do pneu (tireCrown); no grau/RL ela gira em volta do
            // EIXO da roda que ficou no chão: o pneu continua encostado no asfalto em vez de atravessar ele
            float pivotH = Mathf.Lerp(tireCrown, Mathf.Max(wheelRadius, tireCrown), Mathf.Clamp01(Mathf.Abs(wheelie) / 4f));
            Vector3 p = new Vector3(0f, pivotH, pivotZ);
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
            leanPivot.localPosition = new Vector3(0f, groundAtPivot + groundLift + pivotH + lift, pivotZ) - rot * p;
        }

        static float Flat2(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>Faísca SÓ quando a peça (rabeta, pedaleira, guidão) encosta de verdade no asfalto.
        /// Nada de faísca por ângulo/inclinação sozinhos: cada ponto é testado contra o nível do solo
        /// e só raspa se estiver a no máximo `touchEps` do chão. Assim um grau alto com a rabeta no ar
        /// (ou uma curva onde a pedaleira ainda não chegou no asfalto) não solta faísca nenhuma.</summary>
        void UpdateScrapes()
        {
            if (scrapeFx == null || leanPivot == null || !grounded) return;
            float ground = transform.position.y + (visYf + visYr) * 0.5f;
            const float touchEps = 0.03f;   // a peça precisa estar a <= 3 cm do asfalto para raspar

            // rabeta no grau: SÓ quando a física confirmou o contato (grau travado no tailAngle),
            // e ainda assim só se a ponta da rabeta estiver mesmo no nível do solo.
            if (tailContact)
                ScrapeIfTouching(leanPivot.TransformPoint(tailPoint), ground, touchEps, 1f);

            // moto deitada arrastando: guidão e pedaleira no asfalto (cada um testado individualmente)
            if (fallen && Flat2(BodyVelocity) > 1.2f)
            {
                float sd = Mathf.Sign(lean);
                ScrapeIfTouching(leanPivot.TransformPoint(new Vector3(barEnd.x * sd, barEnd.y, barEnd.z)), ground, touchEps, 1f);
                ScrapeIfTouching(leanPivot.TransformPoint(new Vector3(pegPoint.x * sd, pegPoint.y, pegPoint.z)), ground, touchEps, 1f);
                return;
            }

            // pedaleira raspando na curva: só quando a ponta da pedaleira realmente chega ao chão
            if (Mathf.Abs(lean) > pegLean - 0.5f && !fallen)
            {
                float sideSign = Mathf.Sign(lean);
                ScrapeIfTouching(leanPivot.TransformPoint(new Vector3(pegPoint.x * sideSign, pegPoint.y, pegPoint.z)), ground, touchEps, 0.7f);
            }
        }

        /// <summary>Solta faísca no ponto de mundo `world` só se ele estiver no nível do solo (contato real).</summary>
        void ScrapeIfTouching(Vector3 world, float ground, float eps, float k)
        {
            if (world.y <= ground + eps)
                scrapeFx.Scrape(new Vector3(world.x, ground + 0.005f, world.z), k);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateGroundVisual(dt);
            UpdateScrapes();

            // guidão, garfo e roda da frente virando junto com a direção
            if (steerPivot != null)
            {
                float spd = Mathf.Abs(forwardSpeed);
                float target = steer * Mathf.Lerp(30f, 6f, Mathf.InverseLerp(0f, 30f, spd));
                visSteer = Mathf.Lerp(visSteer, target, 1f - Mathf.Exp(-14f * dt));
                steerPivot.localRotation = Quaternion.AngleAxis(visSteer, steerAxis.normalized);
            }

            if (wheelVisuals != null)
            {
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

            if (engineAudio != null)
            {
                engineAudio.rpm = Mathf.Max(rpm, 300f);
                engineAudio.master = Guardada ? 0f : engineOn ? Mathf.Clamp01(rpm / Mathf.Max(600f, idleRpm * 0.7f)) : Mathf.Clamp01(rpm / idleRpm) * 0.8f;
                engineAudio.throttle = (shiftTimer > 0f || limiterCut) ? 0f : throttle;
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
