using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KxMotos
{
    /// <summary>Etapa do piloto vista pelo HUD.</summary>
    public enum EtapaPiloto { Pilotando, APe, Montando, Descendo, Caido, LevantandoMoto }

    /// <summary>
    /// Piloto sentado na moto. Carrega o personagem de Resources/Piloto (qualquer .fbx com esqueleto
    /// no padrão Character Creator / Unreal: pelvis, spine_01, thigh_l...).
    /// A cada quadro: senta no banco, inclina o tronco, coloca as mãos nas manoplas (seguindo a direção),
    /// os pés nas pedaleiras e mantém a cabeça mais nivelada que a moto nas curvas.
    /// Tudo calculado em espaço do mundo, então funciona com qualquer orientação de osso.
    /// </summary>
    [DefaultExecutionOrder(145)]
    public partial class Rider : MonoBehaviour
    {
        // pontos medidos no modelo da XJ6F (espaço do LeanPivot, metros, frente = +Z)
        // pontos do corpo na moto (espaço do LeanPivot): cada moto tem os seus (XJ6F, CG 125...)
        Vector3 HipPoint => (ergonomiaPiloto != null
            ? pivot.InverseTransformPoint(ergonomiaPiloto.Ponto(TipoContatoErgonomico.QuadrilPiloto))
            : moto != null ? moto.riderHip : new Vector3(0f, 0.935f, -0.35f))
            + Vector3.up * (AjusteBancoMotocaLoko(moto).x + EncaixePilotoMotocaLoko(moto).x)
            // Com ficha ergonômica o avanço no banco é medido (AncorarGluteos): o contato dos glúteos vai
            // para o bolso do piloto. Sem ficha continua o recuo fixo antigo.
            + Vector3.forward * (FichaPiloto != null ? encaixeLongitudinal : EncaixePilotoMotocaLoko(moto).y);
        Vector3 PegPoint => moto != null ? moto.riderPeg : new Vector3(0.29f, 0.345f, -0.30f);
        Vector3 GripFallback => moto != null ? moto.riderGrip : new Vector3(0.37f, 1.07f, 0.29f);
        Vector3 TailGrab => moto != null ? moto.riderTailGrab : new Vector3(0.13f, 0.88f, -0.62f);
        const float HeadToBall = 1.583f; // cabeça→bola do pé do MotocaLoko com a proporção nova (KxProporcaoMotocaLoko): 1,77 m

        MotoController moto;
        Transform pivot, model;
        Transform gripL, gripR;
#if UNITY_EDITOR
        // Alvos efetivos para conferir o contato no ensaio do esqueleto, sem duplicar a conta da mão.
        Vector3 alvoPulsoL, alvoPulsoR;
#endif
        Vector3 headFaceLocal = Vector3.forward;   // para onde o rosto aponta, no espaço do osso da cabeça
        float leverR, leverL, acelPunho;           // manete do freio, manete da embreagem (scooter: freio traseiro) e punho do acelerador
        float handLenL = 0.09f, handLenR = 0.09f;  // pulso até os nós dos dedos
        Transform[] thumbL, thumbR;
        Vector3 barAxisL = Vector3.left, barAxisR = Vector3.right;   // eixo de cada manopla (para fora), no espaço do guidão
        Transform pelvis, spine1, spine2, spine3, neck, head;
        Transform clavL, clavR;   // ombros (clavículas): vão para frente quando o guidão fica longe
        Transform upL, loL, handL, upR, loR, handR;
        Transform thighL, calfL, footL, ballL, thighR, calfR, footR, ballR;
        readonly List<Transform> bones = new List<Transform>();
        readonly List<Quaternion> rest = new List<Quaternion>();
        Vector3 palmLocalL, palmLocalR;
        readonly List<Transform[]> fingersL = new List<Transform[]>(), fingersR = new List<Transform[]>();

        // ---- a pé: descer, andar, correr e montar de novo
        enum State { Riding, Dismounting, Walking, Approaching, Mounting, Thrown, GettingUp, PickingUp }
        enum Goal { Mount, Pickup }
        Goal goal;
        float approachTime;

        // ---- queda: corpo com física (ragdoll), levantar do chão e levantar a moto
        readonly List<Vector3> restPos = new List<Vector3>();
        readonly List<Rigidbody> ragRb = new List<Rigidbody>();
        readonly List<Collider> ragCol = new List<Collider>();
        readonly List<Quaternion> snap = new List<Quaternion>();
        Vector3 snapPelvisPos; Quaternion snapPelvisRot;
        Rigidbody pelvisRb;
        float thrownTime, settleTime, gt, pt, pickSide;
        Transform tailGrabL, tailGrabR;
        const float GetUpTime = 2.7f, PickupTime = 2.6f;
        // levantar com o clipe do Mixamo: sentado até em pé e parado em 1,87 s (56 quadros)
        const float GetUpTimeAnimado = 2.4f;
        float TempoLevantar => levantarAnimado ? GetUpTimeAnimado : GetUpTime;
        State state = State.Riding;
        const float TransitionTime = 2.1f;   // tempo real de descer/subir de uma naked/sport
        const float FootSide = 0.11f;        // meia distância entre os pés em pé
        const float StandDrop = 0.015f;      // joelho levemente destravado em pé
        float tl;                            // linha do tempo (0 = sentado, 1 = em pé ao lado)
        Quaternion modelLocal0;
        float hipH = 0.95f, ankleH = 0.09f, ballH = 0.03f, footLen = 0.14f, footPitch0 = 30f;
        float lastRideSpine = 25f;
        float footDrag;                      // 0..1: pé direito arrastando no chão
        // marcha à ré: os pés descem ao chão e empurram a moto para trás. O ponto de apoio de cada pé fica
        // preso no MUNDO durante o apoio (a moto escorrega por baixo dele) — é isso que impede o pé de deslizar.
        // A cadência anda com a distância percorrida: parado, os pés ficam plantados, sem pisar no lugar.
        float reverseU, revPhase, revStanceL, revStanceR;
        Vector3 revPlantL, revPlantR, revLiftL, revLiftR;
        bool reAnterior;float olharRe;
        uint resetRe;MotoController motoRe;Vector3 posRe;float apoioRe;
        float revSwingL=-1f,revSwingR=-1f,revQL,revQR;Quaternion revRotL=Quaternion.identity,revRotR=Quaternion.identity;
        readonly RaycastHit[] hitsRe=new RaycastHit[16];
        public float ForcaApoioRe(MotoController m)=>m==moto&&state==State.Riding?apoioRe:0f;
        /// <summary>Moto alta demais para os dois pés na ré: o piloto pede para inclinar a moto (graus, para a esquerda)
        /// e empurra com o pé de baixo, como se faz numa big trail.</summary>
        public float InclinacaoRe(MotoController m)=>m==moto&&state==State.Riding&&inclinarRe?9f:0f;
        bool inclinarRe;int quadrosSemAlcanceRe;
        void LimparRe(){inclinarRe=false;quadrosSemAlcanceRe=0;reverseU=revPhase=revStanceL=revStanceR=apoioRe=revQL=revQR=0;revSwingL=revSwingR=-1f;revPlantL=revPlantR=revLiftL=revLiftR=Vector3.zero;revRotL=revRotR=Quaternion.identity;reAnterior=false;}
        Transform walker;
        CharacterController cc;
        float walkYaw, walkSpeed, animSpeed, gaitPhase, vy, yawRate, accel, prevSpeed, breath;
        Vector3 planarVel;                   // velocidade no chão (pode ser para o lado/para trás do corpo)
        float moveAngle;                     // direção do movimento em relação ao corpo: 0 frente, +90 direita, ±180 trás
        bool strafing;                       // Ctrl/C a pé: corpo fica de frente para a câmera e anda de lado/para trás
        ChaseCamera chase;

        /// <summary>O piloto está fora da moto (descendo, andando ou subindo).</summary>
        public bool OnFoot => state != State.Riding;
        public bool Walking => state == State.Walking || state == State.Approaching;
        /// <summary>Em pé, andando livre (não está descendo, subindo, caído nem levantando a moto).</summary>
        public bool AndandoAPe => state == State.Walking;
        /// <summary>Estado resumido para o HUD (HudEstados.cs): troca de controles sem ler o enum interno.</summary>
        public EtapaPiloto Etapa => state switch
        {
            State.Riding => EtapaPiloto.Pilotando,
            State.Walking => EtapaPiloto.APe,
            State.Approaching => EtapaPiloto.Montando,
            State.Mounting => EtapaPiloto.Montando,
            State.Dismounting => EtapaPiloto.Descendo,
            State.Thrown => EtapaPiloto.Caido,
            State.GettingUp => EtapaPiloto.Caido,
            State.PickingUp => EtapaPiloto.LevantandoMoto,
            _ => EtapaPiloto.APe,
        };
        /// <summary>Corpo a pé (para o minimapa seguir o piloto).</summary>
        public Transform Walker => walker;
        /// <summary>Osso da cabeça (câmera em primeira pessoa).</summary>
        public Transform Head => head;
        public static Rider Instance { get; private set; }
        static readonly List<Rider> ativos=new List<Rider>();
        bool pendingF;   // F apertado enquanto caído/levantando: faz assim que ficar em pé

        /// <summary>
        /// Aviso na tela do que o botão de ação faz agora (falando dos botões da tela, como no celular).
        /// Começando com o marcador "&lt;color=#ffcc33&gt;F&lt;/color&gt;" o HUD mostra o ícone de toque
        /// e o próprio aviso vira o botão (a tecla F continua funcionando no PC).
        /// </summary>
        public string ActionHint
        {
            get
            {
                if (moto == null) return "";
                if (pillionHost != null) return "<color=#ffcc33>F</color>  TOQUE PARA DESCER DA GARUPA";
                switch (state)
                {
                    case State.Walking:
                    {
                        if (!PodeInteragirAPe) return "";
                        // só oferece subir quando está perto: na própria moto, ou na garupa da moto de um amigo
                        string amigo = AmigoPerto(out float dAmigo);
                        float dMoto = DistMoto();
                        bool pertoMoto = !moto.Guardada && dMoto <= (moto.Fallen ? PickupRange : MountRange);
                        if (amigo != null && (!pertoMoto || dAmigo < dMoto))
                            return "<color=#ffcc33>F</color>  TOQUE PARA SUBIR NA GARUPA DE " + amigo.ToUpperInvariant();
                        if (!pertoMoto) return "";
                        return moto.Fallen ? "<color=#ffcc33>F</color>  TOQUE PARA LEVANTAR A MOTO" : "<color=#ffcc33>F</color>  TOQUE PARA SUBIR NA MOTO";
                    }
                    case State.Approaching: return goal == Goal.Pickup ? "INDO ATÉ A MOTO..." : "INDO MONTAR...";
                    case State.PickingUp: return "LEVANTANDO A MOTO...";
                    case State.Thrown: return "";   // sem "CAIU!" na tela (pedido do jogador)
                    case State.GettingUp: return pendingF ? "LEVANTANDO... (vai até a moto)" : "LEVANTANDO...";
                    case State.Riding:
                        if (moto.Fallen) return "";
                        // sem avisos de grau/rabeta nem "toque para descer" na tela (pedido do jogador). No PC desce com F;
                        // no celular este aviso é o botão de descer: fica só o ícone de toque, sem texto.
                        return Mathf.Abs(moto.SpeedKmh) < 3f && moto.Grounded && Plataforma.Toque ? "<color=#ffcc33>F</color>" : "";
                    default: return "";
                }
            }
        }

        void SetState(State s)
        {
            if (s == state) return;
            if(s!=State.Riding)LimparRe();
            // descendo e subindo o pé esquerdo continua no chão, no mesmo ponto em que fica parado
            if (s != State.Riding && s != State.Dismounting && s != State.Mounting) SoltarApoioParado();
            if (s == State.Mounting) { SoltarApoioParado(); if (peNoChaoParado) apoioParado = 1f; }
            if (s == State.Riding || state == State.Riding)
            {
                // A ponta dos clipes de subida/descida usa RidePose, inclusive o olhar e o encaixe filtrado.
                // Mantém essa pose entre os dois estados e reinicia somente as derivadas do chassi.
                bool transicaoMontaria = s == State.Riding && state == State.Mounting
                    || state == State.Riding && s == State.Dismounting;
                if (!UsaMolejoLegado && transicaoMontaria) LimparAmostragemCorporal();
                else LimparMolejo();
            }
            Debug.Log("[KxMotos] Piloto: " + state + " -> " + s + (moto != null && moto.Fallen ? " (moto caída)" : ""));
            bool was = UsesAnim(state), now = UsesAnim(s);
            state = s;
            if (was != now)
            {
                // troca entre animação capturada e pose calculada: mistura suave
                if (s != State.GettingUp && state != State.Thrown) TakeBlendSnapshot(0.3f);
            }
            // o Animator desligado não recebe a pose do grafo: fica ligado também no levantar animado
            if (anim != null) anim.enabled = now || (s == State.GettingUp && levantarAnimado && animatorAPe.IsValid()) ||
                ((s == State.Dismounting || s == State.Mounting) && MontarAnimado);
        }

        // ------------------------------------------------------------------ animações reais (mocap) a pé
        Animator anim;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] clipPlay;
        bool hasAnim;
        float originToSole;
        const float WalkClipSpeed = 1.4f, RunClipSpeed = 3.7f;   // velocidade natural dos ciclos (m/s)

        bool UsesAnim(State s) => hasAnim && (s == State.Walking || s == State.Approaching);

        // entradas do mixer: parado, e andar/correr para frente, esquerda, direita e trás
        const int AIdle = 0, AWalkF = 1, ARunF = 2, AWalkL = 3, ARunL = 4, AWalkR = 5, ARunR = 6, AWalkB = 7, ARunB = 8, ACount = 9;
        // velocidade natural (m/s) de cada ciclo, para os pés não patinarem
        static readonly float[] ClipSpeed = { 0f, 1.4f, 3.7f, 1.25f, 3.2f, 1.25f, 3.2f, 1.15f, 2.9f };
        AnimationClip[] locoClips;
        readonly float[] mixW = new float[ACount];

        /// <summary>
        /// Animações em Resources/Piloto/Mixamo: baixadas no Mixamo já no próprio personagem (mesmo esqueleto),
        /// tocadas direto nos ossos (Generic), sem conversão nenhuma. Sem elas, usa as antigas (Humanoid) ou a calculada.
        /// </summary>
        void SetupAnimations(Dictionary<string, Transform> map, bool usarClipesDoMozo)
        {
            if (TentarAnimatorAPe(map)) return;
            var found = new AnimationClip[ACount];
            bool generic = false;
            var list = new List<AnimationClip>();
            if (usarClipesDoMozo)
                foreach (var folder in new[] { "Piloto/Mixamo", "Piloto/Mixano" })
                    foreach (var c in Resources.LoadAll<AnimationClip>(folder))
                        if (!c.name.StartsWith("__preview__") && !c.humanMotion) list.Add(c);
            if (list.Count > 0) generic = true;
            else
            {
                if (!usarClipesDoMozo)
                    foreach (var clip in Resources.LoadAll<AnimationClip>(MotoImportadaPG2.Pasta + "Locomocao"))
                        if (clip.humanMotion) list.Add(clip);
                list.AddRange(Resources.LoadAll<AnimationClip>("Piloto/Animacoes"));
                list.AddRange(Resources.LoadAll<AnimationClip>("Animacoes"));
            }
            foreach (var c in list)
            {
                string n = c.name.ToLowerInvariant();
                if (n.StartsWith("__preview__")) continue;
                bool walk = n.Contains("walk") || n.Contains("andar");
                bool run = !walk && (n.Contains("run") || n.Contains("jog") || n.Contains("sprint") || n.Contains("correr") || n.Contains("strafe"));
                bool back = n.Contains("back") || n.Contains("tras") || n.Contains("bwd");
                bool left = n.Contains("left") || n.Contains("esquerda");
                bool right = n.Contains("right") || n.Contains("direita");
                int slot = -1;
                if (n.Contains("idle") || n.Contains("breath") || n.Contains("parado")) slot = AIdle;
                else if (back) slot = walk ? AWalkB : run || n.Contains("run") ? ARunB : -1;
                else if (left) slot = walk ? AWalkL : ARunL;
                else if (right) slot = walk ? AWalkR : ARunR;
                else if (walk) slot = AWalkF;
                else if (run) slot = ARunF;
                if (slot >= 0 && found[slot] == null) found[slot] = c;
            }
            if (list.Count == 0) return;
            if (found[AIdle] == null || found[AWalkF] == null || found[ARunF] == null)
            {
                Debug.LogWarning("[KxMotos] Faltam animações (Breathing Idle, Walking, Running) em Resources/Piloto/Mixamo.");
                return;
            }
            if (anim == null) anim = model.gameObject.AddComponent<Animator>();
            if (generic)
            {
                // mesmo esqueleto do personagem: cada osso recebe a curva gravada no Mixamo, sem retarget
                anim.avatar = null;
                anim.Rebind();
            }
            else
            {
                var built = BuildAvatar(map);
                if (built != null) { anim.avatar = built; anim.Rebind(); }
                if (anim.avatar == null || !anim.avatar.isHuman || !anim.avatar.isValid)
                {
                    Debug.LogWarning("[KxMotos] Animações encontradas, mas o personagem não está como Humanoid.");
                    return;
                }
            }
            // direção que não veio: usa a de frente
            if (found[AWalkL] == null) found[AWalkL] = found[AWalkF];
            if (found[AWalkR] == null) found[AWalkR] = found[AWalkF];
            if (found[AWalkB] == null) found[AWalkB] = found[AWalkF];
            if (found[ARunL] == null) found[ARunL] = found[ARunF];
            if (found[ARunR] == null) found[ARunR] = found[ARunF];
            if (found[ARunB] == null) found[ARunB] = found[ARunF];
            locoClips = found;

            graph = PlayableGraph.Create("PilotoAnim");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "Piloto", anim);
            mixer = AnimationMixerPlayable.Create(graph, ACount);
            clipPlay = new AnimationClipPlayable[ACount];
            for (int i = 0; i < ACount; i++)
            {
                clipPlay[i] = AnimationClipPlayable.Create(graph, found[i]);
                clipPlay[i].SetApplyFootIK(false);
                if (i != AIdle) clipPlay[i].SetSpeed(0);   // passada: ritmo ajustado a cada quadro pela velocidade real
                graph.Connect(clipPlay[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == AIdle ? 1f : 0f);
            }
            output.SetSourcePlayable(mixer);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph.Play();
            anim.enabled = false;
            hasAnim = true;
            var names = new List<string>();
            foreach (var c in found) if (!names.Contains(c.name)) names.Add(c.name);
            Debug.Log("[KxMotos] Piloto usando animações " + (generic ? "do Mixamo no próprio esqueleto" : "Humanoid") + ": " + string.Join(", ", names));
        }

        /// <summary>
        /// Esqueleto humano montado osso a osso (sem adivinhação do Unity): cada osso do personagem ligado ao osso
        /// humano certo e a pose de referência em "T" de verdade (braços na horizontal, pernas retas, pés para frente).
        /// Assim a animação de qualquer esqueleto (Mixamo) cai certinha no corpo: pés, joelhos, quadril, braços e dedos.
        /// </summary>
        // Direção de cada membro na pose de descanso da malha, medida no esqueleto do Mixamo (lado direito: x para fora).
        static readonly Vector3 MixamoCoxa = new Vector3(.127f, -.9865f, -.105f), MixamoCanela = new Vector3(.040f, -.9988f, -.028f),
            MixamoPe = new Vector3(.1175f, -.593f, .797f), MixamoBraco = new Vector3(.600f, -.794f, -.098f),
            MixamoAntebraco = new Vector3(.665f, -.740f, .094f), MixamoMao = new Vector3(.480f, -.855f, .195f);

        Avatar BuildAvatar(Dictionary<string, Transform> map)
        {
            Transform B(string n) => map.TryGetValue(n, out var found) ? found : null;
            var pairs = new List<(string human, Transform t)>
            {
                ("Hips", pelvis), ("Spine", spine1), ("Chest", spine2), ("UpperChest", spine3), ("Neck", neck), ("Head", head),
                ("LeftUpperLeg", thighL), ("LeftLowerLeg", calfL), ("LeftFoot", footL), ("LeftToes", ballL),
                ("RightUpperLeg", thighR), ("RightLowerLeg", calfR), ("RightFoot", footR), ("RightToes", ballR),
                ("LeftShoulder", B("clavicle_l")), ("LeftUpperArm", upL), ("LeftLowerArm", loL), ("LeftHand", handL),
                ("RightShoulder", B("clavicle_r")), ("RightUpperArm", upR), ("RightLowerArm", loR), ("RightHand", handR),
            };
            string[] fingerUe = { "thumb", "index", "middle", "ring", "pinky" };
            string[] fingerHu = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] seg = { "Proximal", "Intermediate", "Distal" };
            foreach (var side in new[] { ("Left", "l"), ("Right", "r") })
                for (int f = 0; f < 5; f++)
                    for (int k = 0; k < 3; k++)
                        pairs.Add((side.Item1 + " " + fingerHu[f] + " " + seg[k], B(fingerUe[f] + "_0" + (k + 1) + "_" + side.Item2)));
            if (spine3 == null) pairs.RemoveAll(x => x.human == "UpperChest");

            // pose em T: guarda, ajusta, grava e devolve a pose original
            var all = model.GetComponentsInChildren<Transform>(true);
            var saved = new Quaternion[all.Length];
            var mundo = new Quaternion[all.Length];
            for (int i = 0; i < all.Length; i++) { saved[i] = all[i].localRotation; mundo[i] = all[i].rotation; }
            Vector3 R = pivot.right, U = pivot.up, F = pivot.forward;
            // MotocaLoko: a direção de cada membro é a do esqueleto que o Mixamo pôs nesta mesma malha (as juntas dos dois não
            // coincidem: 3° na canela e 4° no bico do pé). Assim as duas poses T giram a pele igual e o retarget sai 1:1.
            Vector3 NaMalha(Transform a, Vector3 direcao)
            {
                Quaternion giro = a.rotation * Quaternion.Inverse(mundo[System.Array.IndexOf(all, a)]);
                return giro * (R * direcao.x + U * direcao.y + F * direcao.z);
            }
            void Girar(Transform a, Vector3 direcao, float lado, Vector3 dir)
            {
                direcao.x *= lado;
                a.rotation = Quaternion.FromToRotation(NaMalha(a, direcao), dir) * a.rotation;
            }
            void Aim(Transform a, Transform b, Vector3 dir)
            {
                if (a == null || b == null) return;
                Vector3 cur = b.position - a.position;
                if (cur.sqrMagnitude < 1e-8f) return;
                a.rotation = Quaternion.FromToRotation(cur, dir) * a.rotation;
            }
            foreach (var sd in new[] { -1f, 1f })
            {
                Transform ua = sd < 0 ? upL : upR, la = sd < 0 ? loL : loR, ha = sd < 0 ? handL : handR;
                Transform th = sd < 0 ? thighL : thighR, ca = sd < 0 ? calfL : calfR, ft = sd < 0 ? footL : footR, bl = sd < 0 ? ballL : ballR;
                Transform mid = B("middle_01_" + (sd < 0 ? "l" : "r"));
                if (rigPG2)
                {
                    Girar(ua, MixamoBraco, sd, R * sd);
                    Girar(la, MixamoAntebraco, sd, R * sd);
                    Girar(ha, MixamoMao, sd, R * sd);
                    Girar(th, MixamoCoxa, sd, -U);
                    Girar(ca, MixamoCanela, sd, -U);
                    Vector3 bico = Vector3.ProjectOnPlane(NaMalha(ft, new Vector3(MixamoPe.x * sd, MixamoPe.y, MixamoPe.z)), U);
                    ft.rotation = Quaternion.FromToRotation(bico.normalized, F) * ft.rotation;
                    continue;
                }
                Aim(ua, la, R * sd);
                Aim(la, ha, R * sd);
                Aim(ha, mid, R * sd);
                Aim(th, ca, -U);
                Aim(ca, ft, -U);
                // pé chato para frente
                Vector3 toe = bl.position - ft.position;
                Vector3 flat = Vector3.ProjectOnPlane(toe, U);
                if (flat.sqrMagnitude > 1e-8f) ft.rotation = Quaternion.FromToRotation(flat.normalized, F) * ft.rotation;
            }

            var skel = new List<SkeletonBone>();
            foreach (var t in all)
            {
                // raiz (o próprio personagem) sem rotação/escala: o corpo fica alinhado ao objeto, sem girar torto
                if (t == model) skel.Add(new SkeletonBone { name = t.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one });
                else skel.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
            }
            for (int i = 0; i < all.Length; i++) all[i].localRotation = saved[i];

            var human = new List<HumanBone>();
            var used = new HashSet<string>();
            foreach (var (hn, t) in pairs)
            {
                if (t == null || used.Contains(t.name)) continue;
                used.Add(t.name);
                var hb = new HumanBone { humanName = hn, boneName = t.name };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }
            var desc = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skel.ToArray(),
                // medido contra o original: assim a torção do braço fica no braço e a do antebraço no antebraço
                upperArmTwist = 1f, lowerArmTwist = 0f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            var av = AvatarBuilder.BuildHumanAvatar(model.gameObject, desc);
            if (av == null || !av.isValid || !av.isHuman)
            {
                Debug.LogWarning("[KxMotos] Não consegui montar o esqueleto humano do piloto; usando o do Unity.");
                return null;
            }
            av.name = "PilotoAvatar";
            return av;
        }

        /// <summary>
        /// Mistura parado/andando/correndo pela velocidade real e a direção do movimento em relação ao corpo
        /// (frente, lados, trás), com todos os ciclos no mesmo passo para os pés nunca se cruzarem.
        /// </summary>
        void UpdateAnimWeights()
        {
            if (!hasAnim) return;
            if (!graph.IsValid() || !mixer.IsValid()) return;   // scripts recompilados com o jogo rodando
            float v = animSpeed;
            // marcha: parado → andando → correndo
            float wi, ww, wr;
            if (v < 1.4f) { float t = Mathf.InverseLerp(0.05f, 1.4f * 0.8f, v); wi = 1f - t; ww = t; wr = 0f; }
            else { float t = Mathf.InverseLerp(1.4f * 1.15f, 3.7f * 0.85f, v); wi = 0f; ww = 1f - t; wr = t; }
            // direção: entre as duas direções vizinhas (frente/direita/trás/esquerda)
            float ang = moveAngle, f = 0f, r = 0f, bk = 0f, l = 0f;
            float aa = Mathf.Abs(ang);
            if (aa <= 90f) { f = 1f - aa / 90f; if (ang >= 0f) r = aa / 90f; else l = aa / 90f; }
            else { bk = (aa - 90f) / 90f; if (ang >= 0f) r = 1f - bk; else l = 1f - bk; }
            var w = mixW;
            w[AIdle] = wi;
            w[AWalkF] = ww * f; w[AWalkR] = ww * r; w[AWalkB] = ww * bk; w[AWalkL] = ww * l;
            w[ARunF] = wr * f; w[ARunR] = wr * r; w[ARunB] = wr * bk; w[ARunL] = wr * l;
            for (int i = 0; i < ACount; i++) mixer.SetInputWeight(i, w[i]);

            // passo comum: avança a fase pela média dos ciclos que estão tocando (velocidade real / velocidade do ciclo)
            float rate = 0f, sum = 0f;
            for (int i = 1; i < ACount; i++)
            {
                if (w[i] <= 0f) continue;
                float len = Mathf.Max(0.1f, locoClips[i].length);
                rate += w[i] * Mathf.Clamp(v / ClipSpeed[i], 0.6f, 1.6f) / len;
                sum += w[i];
            }
            // todos os ciclos andam no mesmo ritmo (voltas por segundo) e nunca param de contar juntos,
            // então continuam no mesmo passo e a troca entre eles não cruza os pés
            float cps = sum > 1e-4f ? rate / sum : 0f;
            for (int i = 1; i < ACount; i++) clipPlay[i].SetSpeed(cps * Mathf.Max(0.1f, locoClips[i].length));
        }

        void AnimPose()
        {
            // a animação já posou os ossos; só coloca o corpo no lugar, sempre em pé sobre os pés
            Quaternion yaw = Quaternion.Euler(0f, walkYaw, 0f);
            AtualizarPoseAnimadaAPe(walker.position, yaw);
            InclinarTroncoAPe(yaw);
            if (footAction == FootAction.LandHard) MaosForaDoChao();   // pouso pesado apoia a mão no chão
        }

        // mistura de uma pose para outra (troca de animação ↔ pose calculada)
        readonly List<Quaternion> blendSnap = new List<Quaternion>();
        Vector3 blendPelvisPos; Quaternion blendPelvisRot;
        float blendW = 1f, blendDur = 0.3f;

        void TakeBlendSnapshot(float dur)
        {
            blendSnap.Clear();
            foreach (var b in bones) blendSnap.Add(b.localRotation);
            blendPelvisPos = pelvis.position;
            blendPelvisRot = pelvis.rotation;
            blendW = 0f;
            blendDur = dur;
        }

        void ApplyBlend()
        {
            if (blendW >= 1f || blendSnap.Count != bones.Count) return;
            blendW = Mathf.Min(1f, blendW + Time.deltaTime / blendDur);
            float w = Smooth(blendW);
            Vector3 tp = pelvis.position;
            Quaternion tr = pelvis.rotation;
            for (int i = 0; i < bones.Count; i++)
                if (bones[i] != pelvis) bones[i].localRotation = Quaternion.Slerp(blendSnap[i], bones[i].localRotation, w);
            pelvis.SetPositionAndRotation(Vector3.Lerp(blendPelvisPos, tp, w), Quaternion.Slerp(blendPelvisRot, tr, w));
        }

        // ------------------------------------------------------------------ criação
        public static Rider Create(Transform leanPivot, MotoController moto)
            => CriarOcupante(leanPivot, moto, false);

        static Rider CriarOcupante(Transform leanPivot, MotoController moto, bool remoto)
        {
            if (moto.tipoModelo >= 0 && moto.tipoModelo < KxGame.MotoNomes.Length)
            {
                var pg2 = Resources.Load<GameObject>(MotoImportadaPG2.Pasta + "MotocaLoko");
                if (pg2 != null)
                {
                    var novo = InstanciarOcupante(pg2, leanPivot, moto, remoto);
                    if (novo != null) return novo;
                }
            }
            var prefab = Resources.Load<GameObject>("Piloto/source/Mozo_x");
            if (prefab == null)
            {
                var all = Resources.LoadAll<GameObject>("Piloto");
                if (all != null && all.Length > 0) prefab = all[0];
            }
            if (prefab == null)
            {
                Debug.Log("[KxMotos] Sem piloto: coloque a pasta do personagem em Assets/KxMotos/Resources/Piloto.");
                return null;
            }

            return InstanciarOcupante(prefab, leanPivot, moto, remoto);
        }

        static Rider InstanciarOcupante(GameObject prefab, Transform leanPivot, MotoController moto, bool remoto)
        {
            var go = new GameObject(remoto ? "PilotoAmigo" : "Piloto");
            go.transform.SetParent(leanPivot, false);
            var r = go.AddComponent<Rider>();
            r.remote = remoto;
            if (!r.Setup(prefab, leanPivot, moto)) { Destroy(go); return null; }
            return r;
        }

        bool Setup(GameObject prefab, Transform leanPivot, MotoController m)
        {
            moto = m;
            pivot = leanPivot;
            var inst = Instantiate(prefab, transform);
            inst.name = "Modelo";
            model = inst.transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            foreach (var a in inst.GetComponentsInChildren<Animator>()) { a.enabled = false; if (anim == null) anim = a; }
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Destroy(c);

            var map = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                if (!map.ContainsKey(t.name)) map[t.name] = t;
            rigPG2 = map.ContainsKey("CC_Base_Hip");
            if (rigPG2) MapearRigPG2(map);
            Transform B(string n) => map.TryGetValue(n, out var found) ? found : null;

            pelvis = B("pelvis"); spine1 = B("spine_01"); spine2 = B("spine_02"); spine3 = B("spine_03");
            neck = B("neck_01"); head = B("head");
            clavL = B("clavicle_l"); clavR = B("clavicle_r");
            upL = B("upperarm_l"); loL = B("lowerarm_l"); handL = B("hand_l");
            upR = B("upperarm_r"); loR = B("lowerarm_r"); handR = B("hand_r");
            thighL = B("thigh_l"); calfL = B("calf_l"); footL = B("foot_l"); ballL = B("ball_l");
            thighR = B("thigh_r"); calfR = B("calf_r"); footR = B("foot_r"); ballR = B("ball_r");
            if (pelvis == null || spine1 == null || head == null || upL == null || loL == null || handL == null ||
                upR == null || loR == null || handR == null || thighL == null || calfL == null || footL == null ||
                thighR == null || calfR == null || footR == null || ballL == null || ballR == null)
            {
                Debug.LogWarning("[KxMotos] O personagem não tem o esqueleto esperado (pelvis, thigh_l, hand_l...).");
                return false;
            }

            // de frente para a frente da moto (pés apontando para +Z)
            Vector3 toes = Vector3.ProjectOnPlane(ballL.position - footL.position + ballR.position - footR.position, pivot.up);
            if (toes.sqrMagnitude > 1e-8f)
                model.rotation = Quaternion.FromToRotation(toes.normalized, pivot.forward) * model.rotation;

            // tamanho real
            float h = Vector3.Dot(head.position - (ballL.position + ballR.position) * 0.5f, pivot.up);
            if (h > 1e-5f) model.localScale *= HeadToBall / h;
            headFaceLocal = head.InverseTransformDirection(pivot.forward);   // em pé, o rosto olha para a frente

            // pose de descanso de todos os ossos
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t == model) continue;
                bones.Add(t);
                rest.Add(t.localRotation);
                restPos.Add(t.localPosition);
#if UNITY_EDITOR
                descansoMundo.Add(t.rotation);
#endif
            }

            palmLocalL = PalmLocal(handL, B("middle_01_l"), rigPG2 ? B("index_01_l") : null, B("pinky_01_l"), -1f);
            palmLocalR = PalmLocal(handR, B("middle_01_r"), rigPG2 ? B("index_01_r") : null, B("pinky_01_r"), 1f);
            VincularTorcoes(map);
            frenteCanelaL = Quaternion.Inverse(calfL.rotation) * pivot.forward;
            frenteCanelaR = Quaternion.Inverse(calfR.rotation) * pivot.forward;
            var midL0 = Finger(map, "middle_01_l"); var midR0 = Finger(map, "middle_01_r");
            if (midL0 != null) handLenL = (midL0.position - handL.position).magnitude;
            if (midR0 != null) handLenR = (midR0.position - handR.position).magnitude;
            thumbL = new[] { B("thumb_01_l"), B("thumb_02_l"), B("thumb_03_l") };
            thumbR = new[] { B("thumb_01_r"), B("thumb_02_r"), B("thumb_03_r") };
            foreach (var f in new[] { "index", "middle", "ring", "pinky" })
            {
                fingersL.Add(new[] { B(f + "_01_l"), B(f + "_02_l"), B(f + "_03_l") });
                fingersR.Add(new[] { B(f + "_01_r"), B(f + "_02_r"), B(f + "_03_r") });
            }

            if (rigPG2)
                foreach (var pele in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) pele.updateWhenOffscreen = true;
            else SetupMaterials(inst);
            CarregarFalanges(prefab);
            FindGrips();
            gripBaseL = gripL.localPosition;
            gripBaseR = gripR.localPosition;
            // eixo de cada manopla (guidões com recuo/caimento): medido no modelo de cada moto; sem medida, do meio
            // da manopla até a ponta do guidão. No máximo 40° do reto.
            {
                Vector3 ax = moto != null ? moto.gripAxis : Vector3.zero;
                if (ax.x < 0.3f)
                {
                    Vector3 be = moto != null ? moto.barEnd : new Vector3(0.44f, 1.07f, 0.29f);
                    ax = be - pivot.InverseTransformPoint(gripR.position);
                }
                ax = ax.x > 0.02f ? Vector3.RotateTowards(Vector3.right, ax.normalized, 40f * Mathf.Deg2Rad, 0f) : Vector3.right;
                barAxisR = gripR.parent.InverseTransformDirection(pivot.TransformDirection(ax));
                var axL=moto!=null&&moto.gripAxisLeft.sqrMagnitude>.1f?moto.gripAxisLeft:new Vector3(-ax.x,ax.y,ax.z);
                barAxisL = gripL.parent.InverseTransformDirection(pivot.TransformDirection(axL));
            }
            MeasureBody(inst);
            SetupAnimations(map, !rigPG2);
            modelLocal0 = model.localRotation;
            CreateWalker();
            PrepararMontar();
            BuildRagdoll();
            moto.OnCrash += Throw;
            if (!remote) Instance = this;   // o piloto do amigo (online) não é o "piloto do jogador"
            ativos.Add(this);
            return true;
        }

        static void MapearRigPG2(Dictionary<string, Transform> mapa)
        {
            void Apelido(string destino, string fonte)
            {
                if (mapa.TryGetValue("CC_Base_" + fonte, out var osso)) mapa[destino] = osso;
            }

            Apelido("pelvis", "Hip");
            Apelido("spine_01", "Waist");
            Apelido("spine_02", "Spine01");
            Apelido("spine_03", "Spine02");
            Apelido("neck_01", "NeckTwist01");
            Apelido("head", "Head");
            foreach (string lado in new[] { "L", "R" })
            {
                string sufixo = "_" + lado.ToLowerInvariant();
                foreach (var (trabalho, original) in new[] {
                    ("clavicle", "Clavicle"), ("upperarm", "Upperarm"), ("lowerarm", "Forearm"),
                    ("hand", "Hand"), ("thigh", "Thigh"), ("calf", "Calf"), ("foot", "Foot"),
                    ("ball", "ToeBase"), ("lowerarm_twist_01", "ForearmTwist01"), ("calf_twist_01", "CalfTwist01") })
                    Apelido(trabalho + sufixo, lado + "_" + original);
                foreach (var (trabalho, original) in new[] {
                    ("thumb", "Thumb"), ("index", "Index"), ("middle", "Mid"),
                    ("ring", "Ring"), ("pinky", "Pinky") })
                    for (int i = 1; i <= 3; i++)
                        Apelido(trabalho + "_0" + i + sufixo, lado + "_" + original + i);
            }
        }

        void OnDestroy()
        {
            ativos.Remove(this);
            if (Instance == this) Instance = null;
            if (graph.IsValid()) graph.Destroy();
            if (avatarAPeCriado != null) Destroy(avatarAPeCriado);
            if (moto != null) moto.OnCrash -= Throw;
            if (walker != null) Destroy(walker.gameObject);
        }

        static Transform Finger(Dictionary<string, Transform> map, string n) => map.TryGetValue(n, out var found) ? found : null;

        // palma da mão na pose de descanso (personagens vêm com a palma para baixo)
        static Vector3 PalmLocal(Transform hand, Transform middle, Transform index, Transform pinky, float lado)
        {
            Vector3 fdir = middle != null ? (middle.position - hand.position).normalized : hand.forward;
            Vector3 palm = index != null && pinky != null
                ? lado * Vector3.Cross(fdir, index.position - pinky.position)
                : Vector3.zero;
            if (palm.sqrMagnitude < 1e-8f) palm = Vector3.ProjectOnPlane(Vector3.down, fdir);
            palm.Normalize();
            return hand.InverseTransformDirection(palm);
        }

        void FindGrips()
        {
            gripL = new GameObject("ManoplaEsq").transform;
            gripR = new GameObject("ManoplaDir").transform;
            Transform parent = moto != null && moto.steerPivot != null ? moto.steerPivot : pivot;
            gripL.SetParent(parent, false);
            gripR.SetParent(parent, false);
            // alça/rabeta: onde se segura para levantar a moto caída
            tailGrabL = new GameObject("AlcaEsq").transform;
            tailGrabR = new GameObject("AlcaDir").transform;
            Vector3 tg = TailGrab;
            tailGrabL.SetParent(pivot, false); tailGrabL.localPosition = new Vector3(-tg.x, tg.y, tg.z);
            tailGrabR.SetParent(pivot, false); tailGrabR.localPosition = tg;
            gripL.position = pivot.TransformPoint(new Vector3(-GripFallback.x, GripFallback.y, GripFallback.z));
            gripR.position = pivot.TransformPoint(GripFallback);
            if(moto!=null&&moto.riderGripLeft.sqrMagnitude>.01f){gripL.position=pivot.TransformPoint(moto.riderGripLeft);return;}

            // manoplas reais do modelo da moto
            bool any = false;
            var b = new Bounds();
            foreach (var r in parent.GetComponentsInChildren<Renderer>())
            {
                if (r.gameObject.name.IndexOf("manopla", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            Vector3 lo = pivot.InverseTransformPoint(b.min), hi = pivot.InverseTransformPoint(b.max);
            float half = Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(hi.x)) - 0.05f;
            Vector3 c = pivot.InverseTransformPoint(b.center);
            if (half < 0.2f || half > 0.5f) return;
            // a caixa das peças "manopla" inclui os manetes na frente: o centro da borracha fica ~1,3 cm atrás
            gripL.position = pivot.TransformPoint(new Vector3(-half, c.y - 0.004f, c.z - 0.013f));
            gripR.position = pivot.TransformPoint(new Vector3(half, c.y - 0.004f, c.z - 0.013f));
        }

        /// <summary>Medidas do corpo na pose de descanso (em pé): altura do quadril, tornozelo, pé.</summary>
        void MeasureBody(GameObject inst)
        {
            Vector3 up = pivot.up;
            float sole = float.MaxValue;
            foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.enabled) sole = Mathf.Min(sole, Vector3.Dot(r.bounds.min, up));
            float ballMid = Vector3.Dot((ballL.position + ballR.position) * 0.5f, up);
            if (sole == float.MaxValue || ballMid - sole > 0.08f || ballMid - sole < 0f) sole = ballMid - 0.025f;
            hipH = Vector3.Dot(pelvis.position, up) - sole;
            originToSole = Vector3.Dot(model.position, up) - sole;
            ankleH = Vector3.Dot(footL.position, up) - sole;
            ballH = ballMid - sole;
            Vector3 fb = ballL.position - footL.position;
            footLen = Vector3.ProjectOnPlane(fb, up).magnitude;
            footPitch0 = Mathf.Atan2(-Vector3.Dot(fb, up), Mathf.Max(0.01f, footLen)) * Mathf.Rad2Deg;
            if (hipH < 0.7f || hipH > 1.2f) hipH = 0.95f;
            if (ankleH < 0.04f || ankleH > 0.16f) ankleH = 0.09f;
            if (footLen < 0.06f || footLen > 0.25f) footLen = 0.14f;
            footPitch0 = Mathf.Clamp(footPitch0, 5f, 60f);
            MedirCalcados();
        }

        void CreateWalker()
        {
            var go = new GameObject("PilotoAPe");
            go.layer = 2;
            walker = go.transform;
            cc = go.AddComponent<CharacterController>();
            cc.height = 1.76f;
            cc.radius = 0.26f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;
            cc.enabled = false;
        }

        // ------------------------------------------------------------------ estado: montado / descendo / a pé / subindo
        void Update()
        {
            if (pillionHost != null)
            {
                // de garupa: o KxOnline controla e a pose fica no LateUpdate. O botão de ação (F) desce da garupa.
                if (!remote && moto != null && moto.input != null && moto.input.ConsumeDismount()) moto.input.PedirGarupa();
                return;
            }
            if (remote) { RemoteUpdate(Time.deltaTime); return; }   // piloto de um amigo: segue a rede
            if (model == null || moto == null || moto.input == null) return;
            float dt = Time.deltaTime;
            var inp = moto.input;
            bool f = inp.ConsumeDismount();
            if (chase == null) chase = FindAnyObjectByType<ChaseCamera>();

            switch (state)
            {
                case State.Riding:
                    // pé no chão: o grauzeiro arrasta o tênis (com a pedra de faísca) no asfalto
                    footDrag = Mathf.MoveTowards(footDrag, inp.FootDown && !moto.Crashed ? 1f : 0f, dt * 4.5f);
                    if (f && Mathf.Abs(moto.SpeedKmh) < 3f && !moto.Crashed && moto.Grounded && Mathf.Abs(moto.Wheelie) < 1f)
                    {
                        moto.SetParked(true);
                        SetState(State.Dismounting);
                        tl = 0f;
                        footDrag = 0f;
                    }
                    break;
                case State.Dismounting:
                    AvancarTransicao(tl + dt / TempoTransicao);
                    if (tl >= 1f) { tl = 1f; BeginWalking(); }
                    break;
                case State.Walking:
                    UpdateWalk(dt, inp, false);
                    if (PodeInteragirAPe && (f || pendingF))
                    {
                        // F perto da moto de um amigo (online): sobe na garupa dele (o KxOnline cuida do resto)
                        string amigo = AmigoPerto(out float dAmigo);
                        float dMoto = DistMoto();
                        bool pertoMoto = !moto.Guardada && dMoto <= (moto.Fallen ? PickupRange : MountRange);
                        if (f && amigo != null && (!pertoMoto || dAmigo < dMoto)) { pendingF = false; inp.PedirGarupa(); break; }
                        // F: só sobe/levanta a moto quando está perto dela (depois de cair, o F apertado no chão
                        // continua levando o piloto até a moto, como antes)
                        if (moto.Guardada || (!pertoMoto && !pendingF)) { pendingF = false; break; }
                        pendingF = false;
                        goal = moto.Fallen ? Goal.Pickup : Goal.Mount;
                        approachTime = 0f;
                        SetState(State.Approaching);
                    }
                    break;
                case State.Approaching:
                    approachTime += dt;
                    if (goal == Goal.Pickup && !moto.Fallen) goal = Goal.Mount;
                    ApproachTarget(out Vector3 ap, out float ay);
                    float limit = 4f + Flat(ap - walker.position).magnitude / 1.1f;
                    bool there = UpdateWalk(dt, inp, true);
                    if (there || approachTime > Mathf.Min(limit, 30f))
                    {
                        // travou em algum obstáculo: coloca no ponto certo e segue
                        if (!there) { walker.position = ap + Vector3.up * 0.02f; walkYaw = ay; walker.rotation = Quaternion.Euler(0f, ay, 0f); }
                        if (goal == Goal.Mount) { EndWalking(); AttachToBike(); tl = 1f; SetState(State.Mounting); }
                        else { cc.enabled = false; pickSide = moto.FallSide; pt = 0f; SetState(State.PickingUp); }
                    }
                    // andar com WASD cancela
                    else if (inp.Move.sqrMagnitude > 0.25f && approachTime > 0.3f) SetState(State.Walking);
                    break;
                case State.Thrown:
                    thrownTime += dt;
                    walker.position = new Vector3(pelvis.position.x, GroundY(pelvis.position, pelvis.position.y - 0.9f), pelvis.position.z);
                    settleTime = pelvisRb != null && pelvisRb.linearVelocity.magnitude < 0.35f ? settleTime + dt : 0f;
                    if (f) pendingF = true;
                    if ((settleTime > 0.8f && thrownTime > 1.5f) || thrownTime > 6f) BeginGetUp();
                    break;
                case State.GettingUp:
                    if (f) pendingF = true;
                    gt += dt / TempoLevantar;
                    if (gt >= 1f) { gt = 1f; StartWalkingHere(); }
                    break;
                case State.PickingUp:
                    pt += dt / PickupTime;
                    // vai chegando perto conforme a moto sobe
                    Vector3 from = BikeGroundAt(pickSide * 1.25f, -0.15f), to = BikeGroundAt(pickSide * 0.8f, -0.15f);
                    walker.position = Vector3.Lerp(from, to, Seg(pt, 0.3f, 0.9f));
                    moto.SetPickup(Seg(pt, 0.28f, 0.88f));
                    if (pt >= 1f)
                    {
                        moto.SetPickup(1f);
                        // moto no descanso: dá a volta até o lado esquerdo e monta
                        ResetFootMotion();
                        cc.enabled = true;
                        goal = Goal.Mount; approachTime = 0f; SetState(State.Approaching);
                        walkSpeed = animSpeed = 0f; planarVel = Vector3.zero; moveAngle = 0f;
                    }
                    break;
                case State.Mounting:
                    AvancarTransicao(tl - dt / TempoTransicao);
                    if (tl <= 0f) { tl = 0f; SetState(State.Riding); moto.SetParked(false); }
                    break;
            }
        }

        /// <summary>Coloca o piloto direto na moto (usado ao voltar para a rua).</summary>
        public void ForceRide()
        {
            // piloto novo (troca de moto) já nasce montado: mesmo assim a moto tem de sair do descanso,
            // senão fica estacionada, inclinada para a esquerda e sem acelerar (moto puxada na garagem)
            if (state == State.Riding) { if (moto != null && moto.Parked) moto.SetParked(false); return; }
            SetRagdoll(false, Vector3.zero);
            EndWalking();
            AttachToBike();
            SetState(State.Riding);
            tl = 0f;
            moto.SetParked(false);
        }

        void AttachToBike()
        {
            transform.SetParent(pivot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ queda (ragdoll)
        /// <summary>Corpo com física: pélvis, tronco, cabeça, braços e pernas ligados por juntas com limites humanos.</summary>
        void BuildRagdoll()
        {
            Vector3 R = pivot.right, U = pivot.up, F = pivot.forward;
            Transform chestT = spine2 != null ? spine2 : spine1;
            Transform chestTop = neck != null ? neck : head;

            pelvisRb = Body(pelvis, 11f, null, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f);
            Box(pelvis, (pelvis.position + (thighL.position + thighR.position) * 0.5f) * 0.5f, R, U, F, new Vector3(0.32f, 0.2f, 0.22f));

            var chest = Body(chestT, 20f, pelvisRb, U, F, 35f, 20f, 20f, 20f);
            Box(chestT, (chestT.position + chestTop.position) * 0.5f, R, U, F,
                new Vector3(0.34f, Mathf.Max(0.2f, (chestTop.position - chestT.position).magnitude), 0.22f));

            Body(head, 5.5f, chest, U, F, 40f, 30f, 30f, 45f);
            Sphere(head, head.position + U * 0.08f, 0.11f);

            foreach (var side in new[] { -1f, 1f })
            {
                Transform up_ = side < 0 ? upL : upR, lo = side < 0 ? loL : loR, hn = side < 0 ? handL : handR;
                Transform th = side < 0 ? thighL : thighR, ca = side < 0 ? calfL : calfR, ft = side < 0 ? footL : footR, bl = side < 0 ? ballL : ballR;

                Vector3 armDir = (lo.position - up_.position).normalized;
                var ua = Body(up_, 2.2f, chest, armDir, F, 100f, 50f, 80f, 45f);
                Capsule(up_, up_.position, lo.position, 0.05f);
                Vector3 foreDir = (hn.position - lo.position).normalized;
                var la = Body(lo, 1.6f, ua, foreDir, F, 140f, 2f, 4f, 4f);
                Capsule(lo, lo.position, hn.position, 0.042f);
                Sphere(hn, hn.position + foreDir * 0.07f, 0.05f);

                Vector3 legDir = (ca.position - th.position).normalized;
                var tb = Body(th, 8f, pelvisRb, legDir, F, 100f, 20f, 35f, 20f);
                Capsule(th, th.position, ca.position, 0.08f);
                Vector3 shinDir = (ft.position - ca.position).normalized;
                Body(ca, 4.5f, tb, shinDir, -F, 140f, 2f, 3f, 3f);
                Capsule(ca, ca.position, ft.position, 0.055f);
                Box(ft, (ft.position + bl.position) * 0.5f - U * 0.03f, R, U, F,
                    new Vector3(0.1f, 0.08f, (bl.position - ft.position).magnitude + 0.1f));
            }
            SetRagdoll(false, Vector3.zero);
        }

        /// <summary>Cria o corpo rígido do osso e a junta com o pai. bend = direção para onde o osso dobra (flexão).</summary>
        Rigidbody Body(Transform t, float mass, Rigidbody parent, Vector3 boneDir, Vector3 bend, float flex, float extend, float swing1, float swing2)
        {
            var rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.solverIterations = 14;
            rb.solverVelocityIterations = 4;
            ragRb.Add(rb);
            if (parent != null)
            {
                var j = t.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent;
                // girar em volta de cross(osso, flexão) leva o osso para a flexão: no CharacterJoint isso é ângulo negativo
                Vector3 axis = Vector3.Cross(boneDir, bend);
                if (axis.sqrMagnitude < 1e-6f) axis = pivot.right;
                axis.Normalize();
                Vector3 swing = Vector3.ProjectOnPlane(bend, axis);
                if (swing.sqrMagnitude < 1e-6f) swing = Vector3.Cross(axis, boneDir);
                j.axis = t.InverseTransformDirection(axis);
                j.swingAxis = t.InverseTransformDirection(swing.normalized);
                j.lowTwistLimit = new SoftJointLimit { limit = -flex };
                j.highTwistLimit = new SoftJointLimit { limit = extend };
                j.swing1Limit = new SoftJointLimit { limit = swing1 };
                j.swing2Limit = new SoftJointLimit { limit = swing2 };
                j.enableProjection = true;
                j.projectionDistance = 0.05f;
                j.projectionAngle = 20f;
            }
            return rb;
        }

        float Scale(Transform t) => Mathf.Max(1e-5f, Mathf.Abs(t.lossyScale.x));

        static int Axis(Vector3 local)
        {
            local = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
            return local.x >= local.y && local.x >= local.z ? 0 : (local.y >= local.z ? 1 : 2);
        }

        void Box(Transform t, Vector3 worldCenter, Vector3 R, Vector3 U, Vector3 F, Vector3 size)
        {
            var c = t.gameObject.AddComponent<BoxCollider>();
            float sc = Scale(t);
            var local = new Vector3(0.1f, 0.1f, 0.1f);
            local[Axis(t.InverseTransformDirection(R))] = size.x / sc;
            local[Axis(t.InverseTransformDirection(U))] = size.y / sc;
            local[Axis(t.InverseTransformDirection(F))] = size.z / sc;
            c.size = local;
            c.center = t.InverseTransformPoint(worldCenter);
            ragCol.Add(c);
        }

        void Capsule(Transform t, Vector3 a, Vector3 b, float r)
        {
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            float sc = Scale(t);
            c.direction = Axis(t.InverseTransformDirection(b - a));
            c.center = t.InverseTransformPoint((a + b) * 0.5f);
            c.radius = r / sc;
            c.height = ((b - a).magnitude + r) / sc;
            ragCol.Add(c);
        }

        void Sphere(Transform t, Vector3 center, float r)
        {
            var c = t.gameObject.AddComponent<SphereCollider>();
            c.center = t.InverseTransformPoint(center);
            c.radius = r / Scale(t);
            ragCol.Add(c);
        }

        void SetRagdoll(bool on, Vector3 velocity)
        {
            var bikeCol = moto != null ? moto.GetComponent<Collider>() : null;
            foreach (var c in ragCol)
            {
                c.enabled = on;
                if (on && bikeCol != null) Physics.IgnoreCollision(c, bikeCol, true);
            }
            foreach (var rb in ragRb)
            {
                rb.isKinematic = !on;
                rb.detectCollisions = on;
                rb.interpolation = on ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                rb.collisionDetectionMode = on ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.Discrete;
                if (on)
                {
                    rb.linearVelocity = velocity;
                    rb.angularVelocity = Random.insideUnitSphere * 2f;
                }
            }
        }

        /// <summary>A moto caiu: o piloto é arremessado com a velocidade que estava.</summary>
        void Throw(bool backwards)
        {
            if (state != State.Riding) return;
            footDrag = 0f;
            thrownBack = backwards;
            Vector3 v = moto.BodyVelocity;
            // looping: escorrega pela traseira; RL: voa por cima do guidão
            Vector3 kick = backwards ? -BikeFwd * 1.4f + Vector3.up * 0.8f : BikeFwd * 1.5f + Vector3.up * 2.4f;
            transform.SetParent(null, true);
            SetRagdoll(true, v + kick);
            SetState(State.Thrown);
            thrownTime = 0f; settleTime = 0f;
            walkYaw = Mathf.Atan2(BikeFwd.x, BikeFwd.z) * Mathf.Rad2Deg;
            walker.position = new Vector3(pelvis.position.x, GroundY(pelvis.position, pelvis.position.y - 0.9f), pelvis.position.z);
            if (chase != null) chase.walker = walker;
        }

        void BeginGetUp()
        {
            // guarda a pose em que o corpo parou para misturar com a pose de levantar
            snap.Clear();
            foreach (var b in bones) snap.Add(b.localRotation);
            snapPelvisPos = pelvis.position;
            snapPelvisRot = pelvis.rotation;
            // de barriga para cima ou de lado: senta e levanta com o clipe do Mixamo; de bruços: pose calculada
            Vector3 peitoFrente = Vector3.Cross((upR.position - upL.position).normalized, (neck.position - pelvis.position).normalized);
            levantarAnimado = animatorAPe.IsValid() && peitoFrente.y > -0.35f;
            levantarComecou = false;
            sobraLevantar.Clear();
            SetRagdoll(false, Vector3.zero);

            // de costas levanta olhando para o lado dos pés (senta e levanta); de bruços, para o lado da cabeça
            Vector3 toFeet = Flat((footL.position + footR.position) * 0.5f - head.position) * (levantarAnimado ? 1f : -1f);
            if (toFeet.magnitude > 0.3f) walkYaw = Mathf.Atan2(toFeet.x, toFeet.z) * Mathf.Rad2Deg;
            if (levantarAnimado)
            {
                // o clipe começa sentado com o quadril no ponto do corpo caído e os pés à frente
                walkYaw += LevantarPesEsquerda - LevantarRumoFinalEsquerda;
                Quaternion rumoModelo = Quaternion.Euler(0f, walkYaw + LevantarRumoFinalEsquerda, 0f);
                Vector3 p = pelvis.position + rumoModelo * LevantarQuadrilInicial;
                walker.position = new Vector3(p.x, GroundY(p, pelvis.position.y - 0.2f), p.z);
            }
            else
            {
                // de bruços o quadril sobe onde está; os pés vêm para a frente, embaixo do tronco
                Vector3 c = pelvis.position + Quaternion.Euler(0f, walkYaw, 0f) * Vector3.forward * 0.27f;
                walker.position = new Vector3(c.x, GroundY(c, c.y - 0.2f), c.z);
            }
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
            gt = 0f;
            SetState(State.GettingUp);
        }

        void StartWalkingHere()
        {
            SetState(State.Walking);
            ResetFootMotion();
            walkSpeed = animSpeed = 0f; planarVel = Vector3.zero; moveAngle = 0f; vy = 0f; gaitPhase = 0f; prevSpeed = 0f;
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
            cc.enabled = true;
            if (chase != null) chase.walker = walker;
        }

        Vector3 BikeGroundAt(float x, float z) => BikeGround(x, z);

        void ApproachTarget(out Vector3 pos, out float yaw)
        {
            if (goal == Goal.Pickup)
            {
                float sd = moto.Fallen ? moto.FallSide : pickSide;
                pos = BikeGround(sd * 1.25f, -0.15f);
                Vector3 face = -BikeRight * sd;
                yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            }
            else
            {
                pos = StandPoint();
                yaw = Mathf.Atan2(BikeFwd.x, BikeFwd.z) * Mathf.Rad2Deg;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static float GroundY(Vector3 p, float fallback)
        {
            if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit h, 3.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return h.point.y;
            return fallback;
        }

        Vector3 BikeFwd => Flat(moto.transform.forward).normalized;
        Vector3 BikeRight => Vector3.Cross(Vector3.up, BikeFwd);

        /// <summary>Ponto no chão ao redor da moto (x para a direita, z para frente, em metros).</summary>
        Vector3 BikeGround(float x, float z)
        {
            Vector3 p = moto.transform.position + BikeRight * x + BikeFwd * z;
            p.y = GroundY(p, moto.transform.position.y);
            return p;
        }

        // onde o piloto fica em pé, do lado esquerdo (lado do descanso), na altura do banco
        Vector3 StandPoint() => MontarAnimado && clipeMedido ? PontoEmPeMontar() : BikeGround(-0.74f, -0.32f);

        // ------------------------------------------------------------------ perto da moto (subir) / do amigo (garupa)
        const float MountRange = 3.5f;    // distância máx. da própria moto para aparecer "SUBIR NA MOTO"
        const float PickupRange = 6f;     // moto caída: um pouco mais (o piloto rola para longe na queda)

        /// <summary>Distância (no chão) do piloto a pé até a própria moto.</summary>
        float DistMoto()
        {
            if (walker == null || moto == null) return float.MaxValue;
            return Flat(moto.transform.position - walker.position).magnitude;
        }

        /// <summary>Online: nome do amigo com a moto bem perto (para subir na garupa), ou null.</summary>
        string AmigoPerto(out float dist)
        {
            dist = float.MaxValue;
            var o = KxOnline.Instance;
            if (o == null || remote || walker == null) return null;
            return o.GarupaPerto(walker.position, out dist);
        }

        /// <summary>
        /// Desce da moto na hora e fica em pé no ponto dado (usado ao guardar a moto na garagem).
        /// A moto fica onde está; quem chamou decide o que fazer com ela.
        /// </summary>
        public void FicarAPe(Vector3 pos, float yaw)
        {
            if (remote || pillionHost != null || walker == null) return;
            SetRagdoll(false, Vector3.zero);
            footDrag = 0f;
            pendingF = false;
            transform.SetParent(null, true);
            BeginWalkingAt(pos, yaw);
        }

        void BeginWalking() => BeginWalkingAt(StandPoint(), Mathf.Atan2(BikeFwd.x, BikeFwd.z) * Mathf.Rad2Deg);

        /// <summary>Fica em pé, parado, num ponto qualquer (descer da garupa, guardar a moto na garagem).</summary>
        void BeginWalkingAt(Vector3 pos, float yaw)
        {
            ReiniciarAnimatorAPe();
            SetState(State.Walking);
            walker.position = pos + Vector3.up * 0.02f;
            ResetFootMotion();
            walkYaw = yaw;
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
            walkSpeed = animSpeed = 0f; planarVel = Vector3.zero; moveAngle = 0f; vy = 0f; gaitPhase = 0f; prevSpeed = 0f;
            cc.enabled = true;
            if (chase != null) chase.walker = walker;
        }

        void EndWalking()
        {
            ResetFootMotion();
            if (cc != null) cc.enabled = false;
            if (chase != null) chase.walker = null;
        }

        /// <summary>Anda com o personagem. Em modo automático vai até o ponto de montar e devolve true ao chegar.</summary>
        bool UpdateWalk(float dt, MotoInput inp, bool auto)
        {
            if (dt <= 1e-5f) return false;
            Vector3 want = Vector3.zero;
            float targetSpeed = 0f;
            bool arrived = false;
            Vector3 startPos = walker.position;
            float slideV = 0f;
            float faceYaw = float.NaN;   // modo de lado: para onde o corpo olha (câmera)
            strafing = false;
            if (FootActionTraversal)
            {
                AdvanceFootTraversal(dt);
                UpdateWalkTelemetry(startPos, dt);
                return false;
            }

            if (auto)
            {
                ApproachTarget(out Vector3 apPos, out float bikeYaw);
                Vector3 to = Flat(apPos - walker.position);
                float d = to.magnitude;
                if (d < 0.4f && !FootActionInAir)
                {
                    // últimos passos: ajusta a posição devagar e vira para a moto (sem dar meia-volta)
                    if (d > 0.02f) { cc.Move(to / d * Mathf.Min(d, 0.8f * dt) + Vector3.down * 0.05f * dt); slideV = Mathf.Min(d / dt, 0.8f); }
                    planarVel = Vector3.MoveTowards(planarVel, Vector3.zero, 6f * dt);
                    walkSpeed = Mathf.MoveTowards(walkSpeed, 0f, 6f * dt);
                    walkYaw = Mathf.MoveTowardsAngle(walkYaw, bikeYaw, 240f * dt);
                    walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
                    if (d < 0.05f && Mathf.Abs(apPos.y - walker.position.y) < 0.38f &&
                        Mathf.Abs(Mathf.DeltaAngle(walkYaw, bikeYaw)) < 3f) arrived = true;
                }
                else if (d > 0.02f)
                {
                    want = to / d;
                    targetSpeed = Mathf.Min(1.25f, d * 2.2f + 0.15f);
                }
            }
            else
            {
                Vector2 mv = Hud.UiBloqueia ? Vector2.zero : inp.Move;
                bool runIn = inp.Run;
                Camera cameraPrincipal = Camera.main;
                Transform camT = cameraPrincipal != null ? cameraPrincipal.transform : walker;
                Vector3 cf = Flat(camT.forward).normalized;
                if (cf.sqrMagnitude < 0.01f) cf = walker.forward;
                Vector3 cr = Vector3.Cross(Vector3.up, cf);
                want = Vector3.ClampMagnitude(cf * mv.y + cr * mv.x, 1f);
                // Ctrl/C: anda de lado e de costas olhando para a frente (para a câmera)
                strafing = !Hud.UiBloqueia && inp.WeightShift;
                float magnitude = Mathf.InverseLerp(0.12f, 1f, want.magnitude);
                // O meio do curso analógico continua permitindo andar; o extremo alcança a corrida/sprint.
                targetSpeed = runIn && magnitude > 0.50f
                    ? Mathf.Lerp(1.45f, inp.Sprint && !strafing ? 6.2f : 4f, Mathf.InverseLerp(0.50f, 1f, magnitude))
                    : 1.45f * Mathf.Clamp01(magnitude * (runIn ? 2f : 1f));
                if (strafing)
                {
                    faceYaw = Mathf.Atan2(cf.x, cf.z) * Mathf.Rad2Deg;
                    // de lado e de costas ninguém corre tão rápido quanto para frente
                    float side = Mathf.Abs(mv.x) / Mathf.Max(0.01f, mv.magnitude), backK = Mathf.Max(0f, -mv.y) / Mathf.Max(0.01f, mv.magnitude);
                    targetSpeed *= Mathf.Lerp(1f, runIn ? 0.8f : 0.9f, side) * Mathf.Lerp(1f, runIn ? 0.72f : 0.8f, backK);
                }
                if (!Hud.UiBloqueia && FootJumpAvailable && inp.ConsumeJump())
                {
                    Vector3 heading = want.normalized;
                    if (want.sqrMagnitude > 0.09f && !strafing && TryFootTraversal(heading))
                    {
                        AdvanceFootTraversal(dt);
                        UpdateWalkTelemetry(startPos, dt);
                        return false;
                    }
                    PedirSalto();
                }
                AvancarSaltoPendente(dt);
            }

            float prevYaw = walkYaw;
            bool girouAgora = false;
            Vector3 moveDir;
            if (FootActionTurn && !auto)
            {
                AdvanceFootTurn(dt, ref targetSpeed);
                moveDir = walker.forward;
            }
            else if (!float.IsNaN(faceYaw))
            {
                // de lado/para trás: o corpo vira para a câmera e o movimento vai para onde o jogador manda
                walkYaw = Mathf.MoveTowardsAngle(walkYaw, faceYaw, 360f * dt);
                moveDir = want.sqrMagnitude > 0.0004f ? want.normalized : Vector3.zero;
            }
            else if (want.sqrMagnitude > 0.0004f)
            {
                float desiredYaw = Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(walkYaw, desiredYaw);
                // gira o corpo para onde vai: rápido parado/andando, em arco correndo (como gente de verdade)
                if (!auto && TryFootTurn(delta)) AdvanceFootTurn(dt, ref targetSpeed);
                else
                {
                    walkYaw += PassoDoGiro(delta, dt);
                    girouAgora = true;
                    targetSpeed *= Mathf.Lerp(1f, 0.30f, Mathf.InverseLerp(60f, 150f, Mathf.Abs(delta)));
                }
                moveDir = Quaternion.Euler(0f, walkYaw, 0f) * Vector3.forward;
            }
            else moveDir = Vector3.zero;
            if (!girouAgora) velGiro = 0f;
            yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(prevYaw, walkYaw) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-5f * dt));
            // aceleração humana: arranca forte e vai perdendo força perto da velocidade máxima; ~6 m/s² para parar
            // (o vetor gira junto quando muda de direção)
            if (FootActionInAir)
            {
                if (want.sqrMagnitude > 0.02f)
                {
                    Vector3 airTarget = want.normalized * Mathf.Min(targetSpeed, Mathf.Max(2.2f, walkSpeed));
                    planarVel = Vector3.MoveTowards(planarVel, airTarget, 2.2f * dt);
                }
                walkSpeed = planarVel.magnitude;
            }
            else if (!float.IsNaN(faceYaw))
            {
                // de lado/para trás: troca de direção com os pés (até ~8 m/s²)
                Vector3 targetVel = moveDir * targetSpeed;
                planarVel = Vector3.MoveTowards(planarVel, targetVel, (targetVel.sqrMagnitude > planarVel.sqrMagnitude ? 5f : 8f) * dt);
                walkSpeed = planarVel.magnitude;
            }
            else
            {
                // para frente: o corpo faz a curva e a velocidade vai junto
                bool pousoParado = PousoComPesPlantados;
                float braking = pousoParado ? 10f : 6f;
                // pouso pesado: agachado não anda; volta a andar quando já está levantando
                if (footAction == FootAction.LandHard) targetSpeed *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, footActionPhase));
                // pouso leve: os pés firmam no chão e as pernas amortecem antes de seguir
                else if (pousoParado) targetSpeed *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.9f, footActionPhase));
                walkSpeed = Mathf.MoveTowards(planarVel.magnitude, targetSpeed, (targetSpeed > walkSpeed ? Mathf.Lerp(4.6f, 2.6f, walkSpeed / 6.2f) : braking) * dt);
                Vector3 heading = Quaternion.Euler(0f, walkYaw, 0f) * Vector3.forward;
                planarVel = heading * walkSpeed;
            }

            MoveFootBody(dt, auto);
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
            UpdateWalkTelemetry(startPos, dt, slideV);

            if (walker.position.y < -50f)
            {
                walker.position = StandPoint() + Vector3.up * 0.5f;
                planarVel = Vector3.zero;
                walkSpeed = animSpeed = 0f;
                ResetFootMotion();
            }
            return arrived && !FootActionInAir;
        }

        void UpdateWalkTelemetry(Vector3 startPos, float dt, float slideV = 0f)
        {
            // velocidade real (encostou numa parede = para de andar no lugar) e direção dela em relação ao corpo
            Vector3 realV = Flat(walker.position - startPos) / Mathf.Max(dt, 1e-4f);
            float real = realV.magnitude;
            animSpeed = Mathf.Lerp(animSpeed, Mathf.Min(real, Mathf.Max(walkSpeed, slideV) + 0.05f), 1f - Mathf.Exp(-12f * dt));
            if (real > 0.15f)
            {
                float a = Mathf.DeltaAngle(walkYaw, Mathf.Atan2(realV.x, realV.z) * Mathf.Rad2Deg);
                moveAngle = Mathf.LerpAngle(moveAngle, a, 1f - Mathf.Exp(-10f * dt));
            }
            else if (animSpeed < 0.3f) moveAngle = Mathf.LerpAngle(moveAngle, 0f, 1f - Mathf.Exp(-4f * dt));
            accel = Mathf.Lerp(accel, (animSpeed - prevSpeed) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-6f * dt));
            prevSpeed = animSpeed;

            // fase da passada: comprimento do passo cresce com a velocidade (≈0,75 m andando, ≈1,5 m correndo)
            if (!FootActionInAir && !FootActionTraversal)
            {
                float step = PassoAtual(animSpeed);
                gaitPhase = Mathf.Repeat(gaitPhase + animSpeed / (2f * step) * dt, 1f);
            }
            breath += dt;
        }

        static float StepLength(float v) => Mathf.Clamp(0.3f + 0.32f * v, 0.3f, 1.55f);

        // ------------------------------------------------------------------ materiais (texturas do próprio personagem)
        void SetupMaterials(GameObject inst)
        {
            var lit = KxShaders.Lit;
            var cache = new Dictionary<string, Material>();
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string obj = smr.gameObject.name.ToLowerInvariant();
                if (obj.Contains("occlusion") || obj.Contains("tearline")) { smr.enabled = false; continue; }
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.On;
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.Replace(" (Instance)", "") : "";
                    if (!cache.TryGetValue(n, out var m)) { m = MakeMaterial(lit, n, mats[i]); cache[n] = m; }
                    mats[i] = m;
                }
                smr.sharedMaterials = mats;
            }
        }

        static Texture2D Tex(string baseName, string kind)
        {
            foreach (var p in new[] { baseName, "Std_" + baseName })
            {
                var t = Resources.Load<Texture2D>("Piloto/textures/" + p + "_" + kind);
                if (t != null) return t;
            }
            return null;
        }

        static Material MakeMaterial(Shader lit, string name, Material original)
        {
            string low = name.ToLowerInvariant();
            var m = new Material(lit) { name = "Piloto_" + name };
            string texName = name;
            if (low == "skin_leg") texName = "Skin_Body";

            if (low.Contains("cornea"))
            {
                // película transparente e brilhante por cima do olho
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.06f));
                m.SetFloat("_Smoothness", 0.98f);
                KxShaders.MakeTransparent(m);
                return m;
            }
            if (low.Contains("eyelash"))
            {
                // cílios: recorte pela máscara de opacidade
                var op = Tex("Eyelash", "Opacity");
                m.SetColor("_BaseColor", new Color(0.03f, 0.025f, 0.02f, 1f));
                if (op != null) m.SetTexture("_BaseMap", op);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.35f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);
                m.SetFloat("_Smoothness", 0.2f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
                return m;
            }

            var dif = Tex(texName, "Diffuse");
            if (dif == null && original != null)
                foreach (var p in new[] { "_BaseMap", "_MainTex" })
                    if (original.HasProperty(p) && original.GetTexture(p) is Texture2D t) { dif = t; break; }
            if (dif != null) m.SetTexture("_BaseMap", dif);
            m.SetColor("_BaseColor", Color.white);

            var nor = Tex(texName, "Normal");
            if (nor != null)
            {
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }

            float smooth = 0.25f;
            if (low.Contains("skin")) smooth = 0.4f;
            else if (low.Contains("eye")) smooth = 0.85f;
            else if (low.Contains("teeth") || low.Contains("tongue")) smooth = 0.6f;
            else if (low.Contains("nails")) smooth = 0.55f;
            else if (low.Contains("jeans")) smooth = 0.12f;
            else if (low.Contains("sweater")) smooth = 0.08f;
            else if (low.Contains("shoes")) smooth = 0.2f;
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        // ------------------------------------------------------------------ pose a cada quadro
        static readonly Unity.Profiling.ProfilerMarker marcadorPoseOcupante = new("KxMotos.PoseOcupante");
        static uint ultimaFasePoseRemota;
        uint fasePoseRemota;
        int quadroPose = -1;

        void LateUpdate() => AtualizarPoseOcupante(false);

        void AtualizarPoseOcupante(bool exigidaPeloGarupa)
        {
            if (quadroPose == Time.frameCount || !exigidaPeloGarupa && AdiarPoseRemota()) return;
            using var medicao = marcadorPoseOcupante.Auto();
            quadroPose = Time.frameCount;
            AtualizarFormaSentado();
            if (model == null) return;
            // caindo: a física move os ossos principais; aqui só a pele acompanha (coxa, canela e braço)
            if (state == State.Thrown) { DistribuirTorcoes(); return; }
            if (pillionHost != null && pillionHost.leanPivot != null)
            {
                for (int i = 0; i < bones.Count; i++) { bones[i].localRotation = rest[i]; bones[i].localPosition = restPos[i]; }
                PillionPose();
                ApplyBlend();
                DistribuirTorcoes();
                return;
            }
            if (UsesAnim(state))
            {
                if (animatorAPe.IsValid()) AtualizarAnimatorAPe();
                else UpdateAnimWeights();
                AnimPose();
                ApplyBlend();
                DistribuirTorcoes();
                return;
            }
            for (int i = 0; i < bones.Count; i++) { bones[i].localRotation = rest[i]; bones[i].localPosition = restPos[i]; }
            AtualizarErgonomiaPiloto();
            AtualizarAlvosGuidao();

            switch (state)
            {
                case State.Riding:
                    // a moto ainda sendo erguida do descanso: o pé que vai para a pedaleira não volta ao chão
                    semApoioParado = moto != null && moto.Erguendo && !peNoChaoParado;
                    RidePose(-1f);
                    semApoioParado = false;
                    if (moto != null && Mathf.Abs(moto.SpeedKmh) < .5f && Mathf.Abs(moto.Lean) < 4f) peNoChaoParado = apoioParado > .5f;
                    break;
                case State.Dismounting:
                case State.Mounting: TransitionPose(tl); break;
                case State.GettingUp: if (levantarAnimado && animatorAPe.IsValid()) PoseLevantarAnimada(gt); else GetUpPose(gt); break;
                case State.PickingUp: PickupPose(pt); break;
                default: WalkPose(); break;
            }
            ApplyBlend();
            DistribuirTorcoes();
        }

        bool AdiarPoseRemota()
        {
            if (!remote || PreviaMolejoAtiva || state != State.Riding || model == null || quadroPose < 0 || Time.deltaTime <= 0f)
                return false;
            if (cameraDoRig == null) cameraDoRig = Camera.main;
            if (cameraDoRig == null) return false;

            Vector3 ponto = pelvis != null ? pelvis.position : model.position;
            float distancia2 = (cameraDoRig.transform.position - ponto).sqrMagnitude;
            if (distancia2 < 64f) return false;
            // A margem adianta a volta à taxa cheia antes que o piloto entre na imagem.
            Vector3 tela = cameraDoRig.WorldToViewportPoint(ponto);
            bool visivel = tela.z > 0f && tela.x >= -.22f && tela.x <= 1.22f && tela.y >= -.22f && tela.y <= 1.22f;
            float distanciaLOD = Application.isMobilePlatform ? 22f : 38f;
            if (visivel && distancia2 <= distanciaLOD * distanciaLOD) return false;

            float periodo = visivel ? .031f : .049f;
            int intervalo = Mathf.Clamp(Mathf.RoundToInt(periodo / Time.deltaTime), 1, 9);
            if (fasePoseRemota == 0) fasePoseRemota = ++ultimaFasePoseRemota;
            return unchecked((uint)Time.frameCount + fasePoseRemota) % (uint)intervalo != 0;
        }

        /// <summary>Pose montado. leftFootU >= 0: pé esquerdo indo da pedaleira para o chão (descer/subir).</summary>
        // ------------------------------------------------------------------ corpo vivo em cima da moto
        // A pose principal preserva a ergonomia. As molas deslocam o corpo antes do IK dos apoios.
        float dynLean, dynBody, dynWheelie;
        float kneeLean;   // -1..1: joelho de dentro da curva aberto (usado no Leg)
        float kneeOpen;   // 0..1: joelhos abertos dos dois lados (piloto solto / no grau)
        float elbowOut;   // cotovelos mais abertos (braço relaxado)

        void UpdateRideDyn()
        {
            float dt = DeltaPoseMolejo;
            if (dt <= 1e-5f) return;
            AtualizarMolejo(dt);
            float lean = moto != null ? moto.InclinacaoCurva : 0f;   // no descanso não é curva
            float k = 1f - Mathf.Exp(-6f * dt);
            dynLean = Mathf.Lerp(dynLean, Mathf.Clamp(lean / 45f, -1.2f, 1.2f), k);
            dynBody = Mathf.Lerp(dynBody, moto != null ? moto.ApoioCorpoVisual : 0f, k);
            dynWheelie = Mathf.Lerp(dynWheelie, moto != null ? moto.Wheelie : 0f, 1f - Mathf.Exp(-10f * dt));
        }

        void RidePose(float leftFootU)
        {
            model.localRotation = modelLocal0;
            Vector3 up = pivot.up, fwd = pivot.forward, right = pivot.right;
            float lean = moto != null ? moto.InclinacaoCurva : 0f;   // no descanso não é curva
            float speed = moto != null ? moto.SpeedKmh : 0f;
            float fd = Smooth(footDrag);
            if(motoRe!=moto||resetRe!=moto.ResetSequence||(moto.transform.position-posRe).sqrMagnitude>9f||!moto.Grounded||Mathf.Abs(moto.Wheelie)>7f){LimparRe();motoRe=moto;resetRe=moto.ResetSequence;}posRe=moto.transform.position;
            bool pedindoRe=remote?(net.flags&8)!=0:moto!=null&&(moto.PreparandoRe||moto.Reversing);
            pedindoRe&=moto.Grounded&&!moto.Crashed&&Mathf.Abs(moto.Wheelie)<7f;
            if(pedindoRe&&!reAnterior){float mistura=reverseU;LimparRe();reverseU=mistura;revPhase=remote?net.phase:0;}
            reAnterior=pedindoRe;reverseU = Mathf.MoveTowards(reverseU, pedindoRe ? 1f : 0f, Time.deltaTime * 3f);
            UpdateRideDyn();
            float leanK = dynLean * (1f - fd);                         // arrastando o pé o corpo não pendura para dentro
            float back = Mathf.Max(dynBody, 0f), front = Mathf.Max(-dynBody, 0f);
            float wh = Mathf.Max(dynWheelie, 0f), rl = Mathf.Max(-dynWheelie, 0f);
            float whK = Mathf.Clamp01(wh / 40f);
            float tuck0 = Mathf.InverseLerp(90f, 190f, speed);
            float relax = (1f - tuck0) * (1f - whK) * (1f - Mathf.Clamp01(Mathf.Abs(leanK)));
            kneeOpen = Mathf.Clamp01(0.35f * relax + 1.0f * whK);
            joelhoRelax = relax; joelhoGrau = whK;
            elbowOut = 0.08f * relax + 0.05f * whK;

            // 1) quadril no banco: curva, comando de corpo e deslocamento inercial do perfil PG2.
            Vector3 deslocamentoCorporal = UsaMolejoLegado ? molejo.Quadril : DeslocamentoCorporal;
            Vector3 hipOff = new Vector3(0.06f * fd, -0.015f * fd,
                                         -0.06f * back * (1f - whK) + 0.03f * front)
                             + quadrilCurva * (1f - fd) + deslocamentoCorporal;
            float quebra = rigPG2 ? whK * Mathf.InverseLerp(.2f, .8f, Mathf.Abs(leanK))
                * Mathf.InverseLerp(.2f, .9f, Mathf.Abs(moto.Steering)) : 0f;
            // Na combinação de grau e esterço extremo, a moto exige que o corpo
            // acompanhe a barra. Mantém a bacia dentro da área útil do banco.
            float lateralQuadril = Mathf.Lerp(.16f, .055f, quebra);
            if (rigPG2) lateralQuadril = Mathf.Min(lateralQuadril, LimiteLateralBancoMotocaLoko(moto.tipoModelo));
            hipOff.z += quebra * AvancoNoQuebra(moto.tipoModelo);
            // ré: escorrega para a frente do banco (mais baixa e estreita) para os pés alcançarem o chão
            hipOff.y -= 0.07f * reverseU; hipOff.z += 0.07f * reverseU;
            hipOff.x = Mathf.Clamp(hipOff.x, -lateralQuadril, lateralQuadril);
            hipOff.y = Mathf.Clamp(hipOff.y, -.10f, .05f);
            model.position += pivot.TransformPoint(HipPoint + hipOff) - pelvis.position;

            // 2) encaixe longitudinal específico da moto e contrapeso lateral do perfil PG2.
            float tuck = Mathf.InverseLerp(90f, 190f, speed);
            Rot(pelvis, rigPG2 ? (FichaPiloto?.inclinacaoPelve ?? InclinacaoPelveMotocaLoko(moto.tipoModelo)) : 8f, right);
            float rollPelve = quadrilRoll * (1f - fd);
            if (rigPG2) rollPelve = Mathf.Clamp(rollPelve, -4f, 4f);
            Rot(pelvis, rollPelve, fwd);
            RodarCorpo(pelvis, pivot, MolejoCorporal.Regiao.Pelve, 1f - reverseU * .6f);
            // assenta a calça no banco medido desta moto (o tranco vertical do molejo ainda levanta um pouco).
            // As coxas ainda estão na pose de descanso: uma primeira passada das pernas até as pedaleiras deixa a
            // pele de baixo das coxas onde ela vai ficar, para o tronco e os braços já se ajustarem a essa altura.
            if (rigPG2 && moto != null)
            {
                PernasNasPedaleiras();
            }
            float folgaBanco = Mathf.Clamp(deslocamentoCorporal.y, 0f, .008f) * whK;
            float assento = AssentoNoBanco(folgaBanco);
            if (assento != 0f) model.position += pivot.up * assento;
            BasculaPelveNoBanco(folgaBanco, right);

            // ombros vão para um ponto atrás das manoplas: braços levemente dobrados alcançando o guidão
            Vector3 gripMid = (gripL.position + gripR.position) * 0.5f;
            // Reserva de flexão no grau para o tronco conseguir reagir enquanto as mãos apoiam no guidão.
            float recuoOmbrosNoGrau = UsaMolejoLegado ? .06f : .012f;
            Vector3 wantShoulders = gripMid - fwd * (Mathf.Lerp(.40f, .30f, tuck) + recuoOmbrosNoGrau * whK)
                + up * (Mathf.Lerp(.24f, .12f, tuck) + .05f * relax);
            float bodyLean = 8f;
            float inclinacaoNeutra = ergonomiaPiloto?.Perfil?.inclinacaoNeutraPiloto ?? 0f;
            var ficha = FichaPiloto;
            // Tronco da ficha: ângulo do quadril até a base do pescoço medido e corrigido (categoria da moto).
            // Em alta velocidade abaixa até o tuck da ficha. O alcance da manopla fica a cargo de ombros e braços.
            float troncoLimite = 68f;
            if (ficha != null)
            {
                float alvoTronco = Mathf.Lerp(ficha.troncoAlvo, ficha.troncoVelocidade, tuck) + whK * (UsaMolejoLegado ? 4f : 8f);
                troncoLimite = Mathf.Lerp(ficha.troncoMax, ficha.troncoVelocidade + 3f, tuck) + whK * 6f;
                for (int pass = 0; pass < 3; pass++)
                {
                    float falta = alvoTronco - AnguloTronco();
                    if (Mathf.Abs(falta) < .3f) break;
                    BendFwd(falta, right);
                }
                // Com a ficha a conta do tronco é o ângulo medido (a pelve já pode ter basculado no banco).
                bodyLean = AnguloTronco() + 8f;
            }
            else if (inclinacaoNeutra > 0f)
            {
                float flexao = Mathf.Lerp(inclinacaoNeutra, 43f, tuck) + whK * 4f;
                BendFwd(flexao, right);
                bodyLean += flexao;
            }
            else for (int pass = 0; pass < 2; pass++)
            {
                Vector3 shoulders = (upL.position + upR.position) * 0.5f;
                Vector3 from = Vector3.ProjectOnPlane(shoulders - spine1.position, right);
                Vector3 to = Vector3.ProjectOnPlane(wantShoulders - spine1.position, right);
                float ang = Vector3.SignedAngle(from, to, right);
                ang = Mathf.Clamp(ang, -10f, 60f);
                BendFwd(ang, right);   // do quadril, costas retas
                bodyLean += ang;
            }
            // O rig original dá alvos absolutos ao quadril e à coluna. Compensa a rotação herdada
            // do quadril para obter o mesmo contrapeso neste esqueleto, sem torcer os ombros.
            float rollTronco = (troncoRoll + molejo.Rolagem) * (1f - fd) - rollPelve - fd * 6f;
            if (!UsaMolejoLegado) rollTronco *= Mathf.Lerp(1f, .79f, whK);
            Rot(spine1, rollTronco * .55f, fwd);
            Rot(spine2 != null ? spine2 : spine1, rollTronco * .30f, fwd);
            Rot(spine3 != null ? spine3 : spine1, rollTronco * .15f, fwd);
            if (quebra > .001f)
            {
                Vector3 barra = Vector3.ProjectOnPlane(gripR.position - gripL.position, up);
                float giro = Mathf.Clamp(Vector3.SignedAngle(right, barra, up), -28f, 28f) * quebra;
                Rot(spine1, giro * .65f, up);
                Rot(spine2 != null ? spine2 : spine1, giro * .35f, up);
            }

            // se ainda não alcançar, inclina mais um pouco
            Transform chest = spine3 != null ? spine3 : (spine2 != null ? spine2 : spine1);
            float armLen = (loL.position - upL.position).magnitude + (handL.position - loL.position).magnitude;
            for (int k = 0; k < 20; k++)
            {
                float d = Mathf.Max((gripL.position - upL.position).magnitude, (gripR.position - upR.position).magnitude);
                if (d < armLen * 0.92f) break;
                // Cotovelo dobrado só dentro da faixa da ficha; o resto fica com ombros e braços.
                if (ficha != null && AnguloTronco() + 2.5f > troncoLimite) break;
                if (!AproximarOmbros(2.5f, right)) break;
                bodyLean += 2.5f;
            }
            // Braço sobrando (cotovelo além da faixa da ficha, ex. guidão alto e perto): o tronco endireita até
            // a faixa mínima da ficha (4° de tolerância) antes de o cotovelo dobrar ainda mais.
            if (ficha != null)
            {
                float troncoPiso = Mathf.Lerp(ficha.troncoMin, ficha.troncoVelocidade, tuck) - 4f;
                for (int k = 0; k < 8; k++)
                {
                    if (CotoveloPrevisto() <= ficha.cotoveloMax + 6f) break;
                    if (AnguloTronco() - 2f < troncoPiso) break;
                    BendFwd(-2f, right);
                    bodyLean -= 2f;
                }
            }
            // O alvo de alcance pode ficar no limite numa esportiva inclinada. A transição do rig
            // acompanha o alvo suavemente; a mola inercial abaixo continua com sua resposta própria.
            float encaixe = SuavizarEncaixe(bodyLean, Time.deltaTime);
            BendFwd(encaixe - bodyLean, right);
            bodyLean = encaixe;

            // A mola reage à aceleração, freada e pouso. A pose da curva acrescenta peito para frente;
            // os comandos de corpo e o RL mantêm o encaixe deste projeto.
            float pitch = peitoCurva + (UsaMolejoLegado ? molejo.Arfagem - 6f * whK : -2f * whK) - 12f * back * (1f - whK) + 6f * front
                          - Mathf.Min(rl * 0.5f, 18f);
            pitch = Mathf.Clamp(pitch, -16f, 24f);
            if (spine2 != null) Rot(spine2, pitch * 0.5f, right); else Rot(spine1, pitch * 0.5f, right);
            Rot(chest, pitch * 0.5f, right);
            bodyLean += pitch;
            Vector3 limiteTronco = new Vector3(1f, Mathf.Lerp(1f, .78f, whK), Mathf.Lerp(1f, .62f, whK));
            RodarTronco(spine1, MolejoCorporal.Regiao.Lombar, limiteTronco);
            RodarTronco(spine2, MolejoCorporal.Regiao.Coluna, limiteTronco);
            RodarTronco(spine3 != null ? spine3 : spine1, MolejoCorporal.Regiao.Peito, limiteTronco);
            RodarCorpo(clavL, pivot, MolejoCorporal.Regiao.Clavicula);
            RodarCorpo(clavR, pivot, MolejoCorporal.Regiao.Clavicula, .86f);
            // indo para trás os braços esticam: se não alcançar mais o guidão, volta só um pouco (braço reto é normal)
            int ombrosAntes = 0;
            for (int k = 0; k < (ficha != null ? 8 : 3); k++)
            {
                float d = Mathf.Max((gripL.position - upL.position).magnitude, (gripR.position - upR.position).magnitude);
                // Com ficha: o ombro (escápula, em ArmGuidao) cobre até ~3,5 cm; só o que passar disso inclina o tronco.
                if (ficha == null ? d < armLen * 0.995f : FaltaAlcancePulso() < .035f) break;
                // Com ficha os ombros vão para a frente (clavículas, até 5 x 4°) antes de dobrar o tronco além da ficha.
                if (ficha != null && ombrosAntes < 5 && clavL != null && clavR != null)
                {
                    Ombro(clavL, upL, gripL.position);
                    Ombro(clavR, upR, gripR.position);
                    ombrosAntes++;
                    k--;
                    continue;
                }
                // Manopla fora do alcance do braço esticado (guidão baixo/longe para o esqueleto): a mão não
                // pode soltar, então o tronco passa da faixa da ficha, no máximo 15°.
                if (ficha != null && AnguloTronco() + 2f > troncoLimite + 15f + Mathf.Max(0f, pitch)) break;
                if (!AproximarOmbros(2f, right)) break;
                bodyLean += 2f;
            }
            // trava de segurança: a cabeça nunca desce para dentro do tanque/guidão (o pescoço fica pelo menos 22 cm acima do quadril e 14 cm acima das manoplas; medido antes de levantar a cabeça)
            float minHead = Mathf.Max(HipPoint.y + 0.22f, pivot.InverseTransformPoint(gripMid).y + 0.14f);   // medido no pescoço
            for (int k = 0; k < 12; k++)
            {
                if (pivot.InverseTransformPoint((neck != null ? neck : head).position).y >= minHead) break;
                BendFwd(-3f, right);
                bodyLean -= 3f;
            }

            // ainda longe do guidão (esportivas): os ombros vão para frente (escápulas abertas), até ~20°
            for (int k = 0; k < 5; k++)
            {
                float d = Mathf.Max((gripL.position - upL.position).magnitude, (gripR.position - upR.position).magnitude);
                // Com ficha mede no pulso (alvo real da mão); a distância até o centro da manopla fica ~7 cm além do
                // pulso e, com o braço de comprimento real, fazia os ombros avançarem e o cotovelo dobrar demais.
                if ((ficha != null ? FaltaAlcancePulso() < -.01f : d < armLen * 0.97f) || clavL == null || clavR == null) break;
                Ombro(clavL, upL, gripL.position);
                Ombro(clavR, upR, gripR.position);
            }

            if (ficha != null) GirarTroncoParaManopla(up);

            // Limite anatômico do encaixe: alvos inalcançáveis não podem dobrar o tronco em cascata.
            float limitado=Mathf.Clamp(bodyLean,-8f,68f);BendFwd(limitado-bodyLean,right);bodyLean=limitado;
            lastRideSpine=bodyLean-8f;
            AtualizarOlhar(whK,leanK,lean,right,up,fwd);
            if (reverseU > 0.001f)
            {
                // marcha à ré: olha por cima do ombro para trás e um pouco para baixo (ombro-check), na direção
                // da manobra. Repartido pescoço/cabeça para não hiperestender. (Se virar para o lado errado,
                // basta trocar o sinal dos yaws abaixo.)
                float lk = Smooth(reverseU);
                float lado=moto.Steering>.12f?1f:-1f;olharRe=Mathf.MoveTowards(olharRe,56f*lado,100f*Time.deltaTime);
                if (neck != null) { Rot(neck, olharRe*.54f * lk, up); Rot(neck, 8f * lk, right); }
                Rot(head, olharRe*.46f * lk, up); Rot(head, 7f * lk, right);
            }

            // joelho de dentro da curva abre (Leg usa kneeLean)
            kneeLean = leanK;

            // 4) pernas
            AtualizarPedais();
            if (reverseU > 0.001f)
            {
                SoltarApoioParado();
                ReversePaddle(reverseU, up, fwd, right);
            }
            else
            {
                // pés nas pedaleiras, joelhos apertando o tanque
                if (leftFootU >= 0f)
                {
                    // pé esquerdo saindo da pedaleira e apoiando no chão (lado do descanso)
                    Vector3 pegA = PegAnkle(-1f, up, fwd);
                    Vector3 g = BikeGround(-0.40f, -0.22f) + Vector3.up * ankleH;
                    float e = Smooth(leftFootU);
                    Vector3 a = Vector3.Lerp(pegA, g, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.07f;
                    TwoBone(thighL, calfL, footL, a, thighL.position + Flat(fwd).normalized - right * 0.25f);
                    FootDir(footL, ballL, Vector3.Slerp((fwd * 0.92f - up * 0.38f).normalized, FlatFootDir(Flat(fwd).normalized, 0f), e));
                }
                else if (!ApoiarPeParado()) Leg(thighL, calfL, footL, ballL, -1f, up, fwd, right);

                if (fd > 0.001f) DragFoot(fd, up, fwd, right);
                else Leg(thighR, calfR, footR, ballR, 1f, up, fwd, right);
            }

            // O tronco dobrando gira a pelve e as coxas mudam a pele de baixo do quadril: com a pose final das
            // pernas, assenta de novo a calça no banco e refaz as pernas com os pés onde já estavam.
            // (limitado no grau, onde o tronco já está no limite do alcance das manoplas)
            // Ficha da moto: o centro do contato dos glúteos vai para o bolso do piloto medido no banco
            // (Seat Anchor). Só a parte dinâmica (molejo, comando de corpo, recuo do grau) desloca a bacia,
            // até -6/+5 cm. Avanço e altura se alternam porque o apoio dos glúteos depende dos dois.
            AncorarGluteos(hipOff.z, true);
            ReassentarPiloto(folgaBanco);
            if (AncorarGluteos(hipOff.z, false)) ReassentarPiloto(folgaBanco);

            // 5) braços: mãos nas manoplas (que viram junto com o guidão)
            // freio dianteiro (manete direito), embreagem (manete esquerdo; no scooter é o freio traseiro) e acelerador
            float dtl = Time.deltaTime;
            float wantR = moto != null ? moto.FrontBrake : 0f;
            float wantL = moto == null ? 0f : moto.Automatica ? moto.RearBrakeLever : Mathf.Max(moto.Clutch, moto.TrocandoMarcha ? 1f : 0f);
            leverR = Mathf.MoveTowards(leverR, Mathf.Clamp01(wantR), dtl * 9f);
            leverL = Mathf.MoveTowards(leverL, Mathf.Clamp01(wantL), dtl * 14f);
            acelPunho = Mathf.MoveTowards(acelPunho, moto != null ? Mathf.Clamp01(moto.Throttle) : 0f, dtl * 8f);
            if (ergonomiaPiloto != null)
            {
                leverL = ergonomiaPiloto.PressaoEsquerda;
                leverR = ergonomiaPiloto.PressaoDireita;
                acelPunho = ergonomiaPiloto.GiroAcelerador;
            }
            if (quebra > .1f && (moto.tipoModelo == 5 || moto.tipoModelo == 6))
                AjustarAlcanceQuebra(quebra);
            ArmGuidao(upL, loL, handL, gripL, -1f, palmLocalL, fingersL, thumbL, handLenL, 1f, Vector3.zero, true);
            ArmGuidao(upR, loR, handR, gripR, 1f, palmLocalR, fingersR, thumbR, handLenR, 1f, Vector3.zero, true);
            kneeLean = 0f; kneeOpen = 0f; elbowOut = 0f;
        }

        // ------------------------------------------------------------------ corpo em pé (descer, andar, correr, subir)
        struct Pose
        {
            public Quaternion frame;          // orientação do corpo (frente/cima)
            public Vector3 hip;               // onde fica a pélvis
            public float pelvisPitch, spinePitch, spineYaw, pelvisYaw, spineRoll;
            public Vector3 ankleL, ankleR, poleL, poleR;
            public Vector3 footDirL, footDirR;
            public float gripL, gripR;        // 0 = braço solto, 1 = mão na manopla
            public float swingL, swingR, elbow;
            public Transform holdL, holdR;    // segurar outra coisa em vez da manopla (levantar a moto)
        }

        void ApplyPose(in Pose p)
        {
            model.rotation = p.frame * modelLocal0;
            model.position += p.hip - pelvis.position;
            Vector3 up = p.frame * Vector3.up, fwd = p.frame * Vector3.forward, right = p.frame * Vector3.right;

            Rot(pelvis, p.pelvisPitch, right);
            Rot(pelvis, p.pelvisYaw, up);
            Transform[] spines = { spine1, spine2, spine3 };
            float[] share = { 0.4f, 0.3f, 0.3f };
            for (int i = 0; i < 3; i++)
            {
                if (spines[i] == null) continue;
                Rot(spines[i], p.spinePitch * share[i], right);
                Rot(spines[i], (p.spineYaw - p.pelvisYaw) * share[i], up);
                Rot(spines[i], p.spineRoll * share[i], fwd);
            }
            // cabeça estabilizada: olha para frente, nivelada (o labirinto compensa o tronco)
            float pitch = p.pelvisPitch + p.spinePitch;
            if (neck != null) Rot(neck, -pitch * 0.45f, right);
            Rot(head, -pitch * 0.3f, right);
            Rot(head, -p.spineYaw * 0.85f, up);
            Rot(head, -p.spineRoll * 0.6f, fwd);

            TwoBone(thighL, calfL, footL, p.ankleL, p.poleL);
            FootDir(footL, ballL, p.footDirL);
            TwoBone(thighR, calfR, footR, p.ankleR, p.poleR);
            FootDir(footR, ballR, p.footDirR);

            ArmFree(upL, loL, handL, p.holdL != null ? p.holdL : gripL, -1f, palmLocalL, fingersL, up, fwd, right, p.swingL, p.elbow, p.gripL);
            ArmFree(upR, loR, handR, p.holdR != null ? p.holdR : gripR, 1f, palmLocalR, fingersR, up, fwd, right, p.swingR, p.elbow, p.gripR);
        }

        /// <summary>Braço solto ao lado do corpo (balançando) ou indo para a manopla (grip 0..1).</summary>
        void ArmFree(Transform upper, Transform lower, Transform hand, Transform grip, float side, Vector3 palmLocal,
                     List<Transform[]> fingers, Vector3 up, Vector3 fwd, Vector3 right, float swing, float elbow, float gripW)
        {
            // braço caído (sai da pose em "A" do modelo), balançando para frente/trás
            Vector3 hang = Quaternion.AngleAxis(-swing, right) * (-up * 0.985f + right * side * 0.17f).normalized;
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, hang) * upper.rotation;
            Vector3 fore = Quaternion.AngleAxis(-elbow, right) * hang;
            fore = (fore - right * side * 0.12f * Mathf.Sin(elbow * Mathf.Deg2Rad)).normalized; // antebraço vem para dentro
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, fore) * lower.rotation;
            // palma virada para a coxa
            Transform mid = fingers.Count > 1 && fingers[1][0] != null ? fingers[1][0] : null;
            Vector3 fdir = mid != null ? (mid.position - hand.position).normalized : fore;
            hand.rotation = Quaternion.FromToRotation(fdir, (fore - fwd * 0.08f).normalized) * hand.rotation;
            Vector3 axis = (mid != null ? mid.position - hand.position : fore).normalized;
            Vector3 palm = Vector3.ProjectOnPlane(hand.TransformDirection(palmLocal), axis);
            Vector3 wantPalm = Vector3.ProjectOnPlane(-right * side - fwd * 0.25f, axis);
            if (palm.sqrMagnitude > 1e-6f && wantPalm.sqrMagnitude > 1e-6f)
                hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(palm, wantPalm, axis), axis) * hand.rotation;

            if (gripW > 0.5f)
            {
                // indo segurar a manopla: termina igual à pose de pilotagem
                float gw = Smooth((gripW - 0.5f) * 2f);
                if (grip == gripL || grip == gripR)
                    ArmGuidao(upper, lower, hand, grip, side, palmLocal, fingers, side > 0f ? thumbR : thumbL,
                              side > 0f ? handLenR : handLenL, gw, hand.position);
                else
                    Arm(upper, lower, hand, grip, side, palmLocal, fingers, pivot.up, pivot.forward, pivot.right, gw, hand.position);
                return;
            }
            CurlFingers(hand, palmLocal, fingers, 1f, 12f, 18f, 10f);
        }

        (Vector3 pulso, Vector3 dedos, Vector3 dorso, Vector3 centro, Vector3 eixo, float raio)
            AlvoMaoGuidao(Transform grip, float side, float handLen)
        {
            Vector3 up = pivot.up;
            bool dir = side > 0f;
            var contato = dir ? contatoManoplaR : contatoManoplaL;
            var eixoMedido = dir ? eixoMedidoR : eixoMedidoL;
            float raioMedido = dir ? raioMedidoR : raioMedidoL;
            Vector3 barOut = contato != null ? contato.transform.right
                : raioMedido > 0f ? eixoMedido : grip.parent.TransformDirection(dir ? barAxisR : barAxisL).normalized;
            Vector3 bar = dir ? barOut : -barOut;                                                  // mesmo eixo, apontando para a direita
            Vector3 fwdS = Vector3.Cross(bar, up).normalized;         // frente do guidão
            Vector3 upS = Vector3.Cross(fwdS, bar).normalized;
            Vector3 mm = moto != null ? moto.maoManete : new Vector3(0.01f, 0.07f, 0.025f);
            MaosFicha fm = moto != null ? moto.maos : null;
            float lever = dir ? leverR : leverL;
            float reach = Smooth(lever / MotoManetes.InicioCurso);
            // indo ao manete a mão se ajeita (medido no Blender para cada moto): gira no eixo da manopla, gira o lado
            // do mínimo para a frente (guinada), inclina, avança por cima da manopla e desliza para dentro
            Vector3 giro = fm == null ? new Vector3(18f, 0f, 0f) : (dir ? fm.giroDir : fm.giroEsq);
            Vector2 desloc = fm == null ? Vector2.zero : (dir ? fm.deslocDir : fm.deslocEsq);
            if (rigPG2)
            {
                // MotocaLoko: indo ao manete o punho rola para TRÁS (nó dos dedos sobe e fica atrás do manete) para o
                // dedo passar por cima e a polpa enganchar pela frente. O giro para a frente das fichas do rig antigo
                // levava o nó para cima da linha do manete e nenhum dedo alcançava (polpa a 4–6 cm ao frear).
                giro.x = -14f;
                desloc.x = 0f;   // sem avançar a palma por cima da manopla
            }
            Vector2 cen = fm == null ? Vector2.zero : (dir ? fm.centroDir : fm.centroEsq);
            // acelerando o punho rola para trás
            Quaternion roll = Quaternion.AngleAxis(-side * giro.y * reach, upS) *
                              Quaternion.AngleAxis((dir ? -acelPunho * 24f : 0f) + reach * giro.x, bar);
            // mão descendo do antebraço até a manopla; a manopla fica embaixo da base dos dedos (na dobra da palma)
            Vector3 fdir = (roll * (fwdS * 0.84f - upS * 0.5f + bar * side * 0.08f).normalized).normalized;   // pulso -> dedos
            roll = Quaternion.AngleAxis(side * giro.z * reach, fdir) * roll;
            Vector3 n = Vector3.ProjectOnPlane(roll * upS, fdir).normalized;                                   // manopla -> dorso da mão
            Vector3 gc = contato != null || raioMedido > 0f ? grip.position : grip.position + fwdS * cen.x + upS * cen.y;
            float raio = contato != null ? contato.raio : raioMedido > 0f ? raioMedido : fm != null ? fm.raioManopla : .016f;
            // O cilindro encontra a polpa da palma medida no bind, 90 mm à
            // frente do pulso e 29,3 mm para dentro do plano da mão.
            float raioPegada = raio + (rigPG2 ? .006f : 0f);
            if (rigPG2)
            {
                Vector3 centroPalma = gc + n * (raio + .0015f) - barOut * (mm.x + reach * desloc.y)
                    + (fwdS - upS * .35f) * (reach * desloc.x);
                return (centroPalma - fdir * .090f + n * .0293f, fdir, n, gc, bar, raioPegada);
            }
            Vector3 knuckle = gc + n * (raioPegada + .020f) - fdir * 0.018f - bar * side * (mm.x + reach * desloc.y)
                              + (fwdS - upS * 0.35f) * (reach * desloc.x);
            return (knuckle - fdir * handLen, fdir, n, gc, bar, raioPegada);
        }

        void ArmGuidao(Transform upper, Transform lower, Transform hand, Transform grip, float side, Vector3 palmLocal,
                       List<Transform[]> fingers, Transform[] thumb, float handLen, float w, Vector3 from, bool corpoMontado = false)
        {
            Vector3 up = pivot.up;
            bool dir = side > 0f;
            var (wrist, fdir, n, gc, bar, raioPegada) = AlvoMaoGuidao(grip, side, handLen);
            Vector3 barOut = bar * side;
            Vector3 fwdS = Vector3.Cross(bar, up).normalized;
            Vector3 upS = Vector3.Cross(fwdS, bar).normalized;
            Vector3 mm = moto != null ? moto.maoManete : new Vector3(.01f, .07f, .025f);
            MaosFicha fm = moto != null ? moto.maos : null;
            float lever = dir ? leverR : leverL;
            int nLever = fm == null ? (dir ? 2 : 3) : (dir ? fm.dedosDir : fm.dedosEsq);
            float reach = Smooth(lever / MotoManetes.InicioCurso);
            float pull = Mathf.InverseLerp(MotoManetes.InicioCurso, 1f, lever);
            if (w < 1f) wrist = Vector3.Lerp(from, wrist, w);
#if UNITY_EDITOR
            if (dir) alvoPulsoR = wrist; else alvoPulsoL = wrist;
#endif
            // No contrapeso, o pulso pode ficar alguns milímetros além do alcance mesmo com o
            // centro da manopla alcançável. A escápula acompanha o alvo real antes de resolver o braço.
            Transform clav = dir ? clavR : clavL;
            if (w > 0.99f && clav != null)
            {
                float alcance = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position) - 0.002f;
                for (int k = 0; k < 3 && Vector3.Distance(upper.position, wrist) > alcance; k++)
                    Ombro(clav, upper, wrist);
                // Protração da escápula nas curvas extremas: conserva a mão na manopla
                // sem hiperestender o tronco ou alongar os ossos do braço.
                Vector3 falta=wrist-upper.position;
                Vector3 dinamicaCotovelo = corpoMontado ? AnguloCorporal(MolejoCorporal.Regiao.Cotovelo) : Vector3.zero;
                float variacaoReserva = Mathf.Clamp((dinamicaCotovelo.x + dinamicaCotovelo.z * side) * .0011f, -.004f, .004f);
                float reserva = corpoMontado && !UsaMolejoLegado ? (.014f + variacaoReserva) * corpoNoGrau : 0f;
                float protract=Mathf.Clamp(falta.magnitude - alcance + reserva,0f,.055f);
                if(protract>0f)clav.position+=falta.normalized*protract;
            }
            Vector3 elbow = upper.position + pivot.right * side * (0.3f + elbowOut) - up * 0.25f - pivot.forward * 0.05f;
            if (corpoMontado) elbow += PoloCotoveloCorporal(pivot, side);
            TwoBone(upper, lower, hand, wrist, elbow);

            Quaternion before = hand.rotation;
            Transform mid = fingers.Count > 1 && fingers[1][0] != null ? fingers[1][0] : null;
            Vector3 cur = mid != null ? (mid.position - hand.position).normalized : (wrist - lower.position).normalized;
            hand.rotation = Quaternion.FromToRotation(cur, fdir) * hand.rotation;
            Vector3 palm = Vector3.ProjectOnPlane(hand.TransformDirection(palmLocal), fdir);
            Vector3 wantPalm = Vector3.ProjectOnPlane(-n, fdir);
            if (palm.sqrMagnitude > 1e-6f && wantPalm.sqrMagnitude > 1e-6f)
                hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(palm, wantPalm, fdir), fdir) * hand.rotation;
            if (w < 1f) hand.rotation = Quaternion.Slerp(before, hand.rotation, w);

            // dedos: abraçam a borracha sem atravessar (nem ficar no ar); os do manete (2 no freio, 4 na embreagem)
            // vão até ele de verdade e, puxando, fecham em volta. Obstáculos medidos na malha de cada moto.
            ob.gc = gc; ob.bar = bar;
            ob.R = raioPegada;
            ob.lr = fm != null ? fm.raioManete : 0.005f;
            Vector3[] lv = fm != null ? (dir ? fm.maneteDir : fm.maneteEsq) : null;
            ob.nLev = 0;
            if (lv != null && lv.Length == 3)
            {
                for (int i = 0; i < 3; i++) obLev[i] = grip.position + barOut * lv[i].x + fwdS * lv[i].y + upS * lv[i].z;
                ob.nLev = 3;
            }
            else
            {
                // sem ficha: manete numa linha reta à frente e abaixo do eixo (maoManete)
                obLev[0] = grip.position - barOut * 0.06f + fwdS * (mm.y + 0.008f) - upS * mm.z;
                obLev[1] = grip.position - barOut * 0.015f + fwdS * (mm.y + 0.008f) - upS * mm.z;
                obLev[2] = grip.position + barOut * 0.03f + fwdS * (mm.y + 0.008f) - upS * mm.z;
                ob.nLev = 3;
            }
            if (ergonomiaPiloto != null)
                for (int i = 0; i < ob.nLev; i++) obLev[i] = ergonomiaPiloto.MoverManete(dir, i, obLev[i]);
#if UNITY_EDITOR
            System.Array.Copy(obLev, dir ? linhaManeteEditorR : linhaManeteEditorL, ob.nLev);
#endif
            Vector3 palmNow = hand.TransformDirection(palmLocal);
            if (rigPG2)
            {
                AjustarDedosMotoca(dir, fingers, thumb, nLever, palmNow, fwdS, reach, pull, w);
                return;
            }
            if (ReduzirDetalheDosDedos())
            {
                CurlFingers(hand, palmLocal, fingers, w, 50f, 60f, 37f);
                DobrarDedo(thumb, palmNow, w, 8f, 36f, 24f);
                return;
            }
            for (int i = 0; i < fingers.Count && i < 4; i++)
            {
                var ch = fingers[i];
                if (ch == null || ch.Length < 3 || ch[0] == null || ch[1] == null || ch[2] == null) continue;
                float[] raios = RaioDedos[i];
                if (!PrepDedo(ch, 3, ComprimentoPonta(dir, i + 1), raios[2], palmNow, out Vector3 axis, out float sign)) continue;
                float k = i < nLever && ob.nLev > 0 ? reach : 0f;
                float a0 = 0f, a1 = 0f, a2 = 0f;
                if (k < 0.999f) DedoAbraca(3, axis, sign, raios, 90f, 110f, 80f, -20f, out a0, out a1, out a2);
                if (k > 0.001f)
                {
                    DedoManete((dir ? 4 : 0) + i, axis, sign, raios, pull, fwdS, upS, out float b0, out float b1, out float b2);
                    a0 = Mathf.Lerp(a0, b0, k); a1 = Mathf.Lerp(a1, b1, k); a2 = Mathf.Lerp(a2, b2, k);
                }
                Rot(ch[0], sign * a0 * w, axis);
                Rot(ch[1], sign * a1 * w, axis);
                Rot(ch[2], sign * a2 * w, axis);
            }
            if (thumb != null && thumb.Length == 3 && thumb[1] != null && thumb[2] != null)
            {
                FecharBasePolegar(thumb, gc, bar, w);
                polegarCh[0] = thumb[1]; polegarCh[1] = thumb[2];
                if (PrepDedo(polegarCh, 2, ComprimentoPonta(dir, 0), RaioPolegar[1], palmNow, out Vector3 axis, out float sign))
                {
                    // polegar fecha por baixo da manopla
                    DedoAbraca(2, axis, sign, RaioPolegar, 70f, 70f, 70f, 0f, out float a0, out float a1, out _);
                    Rot(thumb[1], sign * a0 * w, axis);
                    Rot(thumb[2], sign * a1 * w, axis);
                }
            }
        }

        // ------------------------------------------------------------------ dedos na manopla e no manete
        // Mesma lógica do KxBlender/kx_piloto.py (dedo_abraca / dedo_manete), conferida lá com a malha real:
        // o dedo é uma corrente de juntas que dobra num eixo só (como o Rot faz); a pele de cada falange é um
        // raio em volta do osso; a borracha é um cilindro no eixo da manopla e o manete uma linha de 3 pontos.

        // pele do lado da palma em volta do osso (medida no Mozo_x, p95 + 2,5 mm): base, meio, ponta
        static readonly float[][] RaioDedos =
        {
            new[] { 0.0116f, 0.0104f, 0.0103f },   // indicador
            new[] { 0.0113f, 0.0095f, 0.0131f },   // médio
            new[] { 0.0083f, 0.0085f, 0.0114f },   // anelar
            new[] { 0.0091f, 0.0083f, 0.0097f },   // mínimo
        };
        static readonly float[] RaioPolegar = { 0.0146f, 0.0108f, 0.0108f };
        static readonly float[] Amostras = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        static readonly float[] Sinergia = { 1f, 1.1f, 0.75f };            // juntas fechando juntas (base, meio, ponta)
        static readonly float[] SinergiaCurta = { 0.55f, 1.25f, 1f };      // ponta dobra antes (arco mais curto)
        static readonly float[] SinergiaPolegar = { 1f, 0.8f, 0f };
        const float FolgaManete = 0.004f;    // abraçando a manopla, a pele fica pelo menos 4 mm longe do manete
        const float MargemPele = 0.002f;     // folga extra na pele contra a borracha (as juntas dobradas incham um pouco)
        const float MargemManete = 0.001f;   // e contra o manete

        struct ObstMao { public Vector3 gc, bar; public float R, lr; public int nLev; }
        ObstMao ob;
        readonly Vector3[] obLev = new Vector3[3];
        readonly Vector3[] dPs = new Vector3[4], dQ = new Vector3[4];      // juntas do dedo (+ ponta) e depois de dobrar
        readonly float[] dAng = new float[3];
        readonly Transform[] polegarCh = new Transform[2];

        /// <summary>Juntas, ponta medida na malha e eixo/sentido de fechamento.</summary>
        bool PrepDedo(Transform[] ch, int n, float ponta, float raioPonta, Vector3 palm, out Vector3 axis, out float sign)
        {
            for (int i = 0; i < n; i++) dPs[i] = ch[i].position;
            Vector3 distal = dPs[n - 1] - dPs[n - 2];
            // A medida termina na pele. A amostra capsular precisa terminar no centro da polpa.
            float comprimento = Mathf.Max(distal.magnitude * ponta - (rigPG2 ? raioPonta : 0f), .001f);
            dPs[n] = dPs[n - 1] + distal.normalized * comprimento;
            Vector3 d = (dPs[1] - dPs[0]).normalized;
            axis = Vector3.Cross(d, palm);
            sign = 1f;
            if (axis.sqrMagnitude < 1e-12f) return false;
            axis.Normalize();
            sign = Vector3.Dot(Quaternion.AngleAxis(10f, axis) * d, palm) > Vector3.Dot(d, palm) ? 1f : -1f;
            return true;
        }

        /// <summary>Posições do dedo com cada junta k dobrada dAng[k] graus (todas no mesmo eixo).</summary>
        void Fk(int n, Vector3 axis, float sign)
        {
            dQ[0] = dPs[0];
            float acc = 0f;
            for (int k = 0; k < n; k++)
            {
                acc += dAng[k];
                dQ[k + 1] = dQ[k] + Quaternion.AngleAxis(sign * acc, axis) * (dPs[k + 1] - dPs[k]);
            }
        }

        /// <summary>Folga da pele (raio rf em volta do osso) até a borracha (dg) e até o manete (dl). Negativo = dentro.
        /// lrExtra &lt; 0: ignora o manete (só a borracha).</summary>
        void DistObst(Vector3 p, float rf, float lrExtra, out float dg, out float dl)
        {
            dg = Vector3.Cross(p - ob.gc, ob.bar).magnitude - ob.R - rf - MargemPele;
            dl = 1e9f;
            if (lrExtra < 0f) return;
            rf += MargemManete;
            for (int i = 0; i + 1 < ob.nLev; i++)
            {
                Vector3 ab = obLev[i + 1] - obLev[i];
                float t = Mathf.Clamp01(Vector3.Dot(p - obLev[i], ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f));
                dl = Mathf.Min(dl, (p - (obLev[i] + ab * t)).magnitude - ob.lr - lrExtra - rf);
            }
        }

        /// <summary>Menor folga das falanges 'de' até a ponta (a base do dedo, o nó, não conta).</summary>
        float FolgaDedo(int n, Vector3 axis, float sign, float[] rfs, int de, float lrExtra, out float fg, out float fl)
        {
            Fk(n, axis, sign);
            fg = 1e9f; fl = 1e9f;
            for (int k = de; k < n; k++)
                for (int s = 0; s < Amostras.Length; s++)
                {
                    if (k == 0 && s == 0) continue;
                    DistObst(dQ[k] + (dQ[k + 1] - dQ[k]) * Amostras[s], rfs[k], lrExtra, out float dg, out float dl);
                    if (dg < fg) fg = dg;
                    if (dl < fl) fl = dl;
                }
            return Mathf.Min(fg, fl);
        }

        /// <summary>Fecha o dedo em volta da manopla como uma mão de verdade: as juntas dobram juntas (sinergia) a
        /// partir de um pouco aberto até a pele encostar na borracha; depois as juntas de cima fecham mais, cada uma
        /// até encostar. Se começar encostando, segue fechando até sair e encostar de novo. O manete não atrapalha o
        /// caminho (a ponta passa por trás dele), mas a pose final fica a 4 mm dele; se não der, fecha parando no
        /// manete. Tenta também com a ponta dobrando antes (arco mais curto) e fica com o que abraça mais a borracha
        /// sem parar no manete (na CG o manete fica colado na manopla).</summary>
        void DedoAbraca(int n, Vector3 axis, float sign, float[] rfs, float max0, float max1, float max2, float cmin,
                        out float a0, out float a1, out float a2)
        {
            a0 = a1 = a2 = 0f;
            bool tem = false, melhorOk = false;
            float melhorSoma = 0f;
            int nw = n == 3 ? 2 : 1;
            for (int iw = 0; iw < nw; iw++)
            {
                float[] sw = n == 3 ? (iw == 0 ? Sinergia : SinergiaCurta) : SinergiaPolegar;
                Fecha(n, axis, sign, rfs, sw, max0, max1, max2, cmin, -1f);          // só a borracha
                FolgaDedo(n, axis, sign, rfs, 0, FolgaManete, out float fg, out float fl);
                if (fl <= 0f)
                {
                    // a pose só na borracha bate no manete: fecha parando nele
                    Fecha(n, axis, sign, rfs, sw, max0, max1, max2, cmin, FolgaManete);
                    FolgaDedo(n, axis, sign, rfs, 0, FolgaManete, out fg, out fl);
                }
                bool ok = fl >= fg || fl > 0.003f;            // não ficou parado no manete
                float soma = dAng[0] + dAng[1] + (n > 2 ? dAng[2] : 0f);
                if (!tem || (ok && !melhorOk) || (ok == melhorOk && soma > melhorSoma))
                {
                    tem = true; melhorOk = ok; melhorSoma = soma;
                    a0 = dAng[0]; a1 = dAng[1]; a2 = n > 2 ? dAng[2] : 0f;
                }
            }
        }

        void Fecha(int n, Vector3 axis, float sign, float[] rfs, float[] sw, float max0, float max1, float max2, float cmin, float lrExtra)
        {
            const float passo = 2f;
            float best = 0f, fmax = -1e9f, cmaxF = cmin;
            bool achou = false, livre = false;
            for (float c = cmin; c <= 110f + 1e-4f; c += passo)
            {
                SetAng(n, sw, c, max0, max1, max2);
                float f = FolgaDedo(n, axis, sign, rfs, 0, lrExtra, out _, out _);
                if (f > fmax) { fmax = f; cmaxF = c; }
                if (f > 0f) { livre = true; best = c; achou = true; }
                else if (livre) break;
            }
            SetAng(n, sw, achou ? best : cmaxF, max0, max1, max2);
            // as juntas de cima fecham mais até encostar (sem atravessar)
            for (int j = 1; j < n; j++)
            {
                float mx = j == 1 ? max1 : max2;
                float a = dAng[j];
                while (a + passo <= mx)
                {
                    dAng[j] = a + passo;
                    if (FolgaDedo(n, axis, sign, rfs, j, lrExtra, out _, out _) <= 0f) break;
                    a += passo;
                }
                dAng[j] = a;
            }
        }

        void SetAng(int n, float[] sw, float c, float max0, float max1, float max2)
        {
            dAng[0] = Mathf.Clamp(c * sw[0], -30f, max0);
            dAng[1] = n > 1 ? Mathf.Clamp(c * sw[1], -30f, max1) : 0f;
            dAng[2] = n > 2 ? Mathf.Clamp(c * sw[2], -30f, max2) : 0f;
        }

        /// <summary>Dedo no manete: busca (base do dedo, dobra) para a pele da ponta encostar no manete pela frente
        /// (gancho); puxando, a falange do meio também encosta (fecha em volta). Nunca atravessa borracha/manete.</summary>
        // A falange da ponta (DIP) dobra separada da do meio (PIP): no manete o dedo passa por cima dele, desce pela
        // frente com a polpa apoiada e a ponta curva por baixo, em vez de ficar esticada pendurada abaixo do manete.
        static readonly float[] RazaoPonta = { .55f, .8f, 1.05f, 1.3f };
        // Última solução de cada dedo (4 da esquerda, 4 da direita): de um quadro para o outro o manete anda pouco,
        // então só refina em volta dela; a busca completa roda quando o dedo chega no manete e a cada 20 quadros.
        readonly Vector3[] manetePrev = new Vector3[8];
        readonly int[] maneteQuadro = new int[8];
        void DedoManete(int cache, Vector3 axis, float sign, float[] rfs, float pull, Vector3 fwdS, Vector3 upS,
                        out float a0, out float c, out float a2)
        {
            float bestA = 0f, bestC = 0f, bestR = .8f, bc = 1e18f;
            bool quente = Time.frameCount - maneteQuadro[cache] <= 1 && Time.frameCount % 20 != cache;
            if (quente)
            {
                bestA = manetePrev[cache].x; bestC = manetePrev[cache].y; bestR = manetePrev[cache].z;
                bc = CustoManete(axis, sign, rfs, pull, fwdS, upS, bestA, bestC, bestC * bestR);
            }
            else for (int ir = 0; ir < RazaoPonta.Length; ir++)
                for (int ia = -24; ia <= 90; ia += 6)
                    for (int ic = 0; ic <= 100; ic += 8)
                    {
                        float v = CustoManete(axis, sign, rfs, pull, fwdS, upS, ia, ic, ic * RazaoPonta[ir]);
                        if (v < bc) { bc = v; bestA = ia; bestC = ic; bestR = RazaoPonta[ir]; }
                    }
            float a0b = bestA, cb = bestC, rb = bestR;
            for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                    for (int r = -1; r <= 1; r++)
                    {
                        float aa = Mathf.Clamp(a0b + i * 1.5f, -25f, 90f);
                        float cc = Mathf.Clamp(cb + j * 2f, 0f, 100f);
                        float rr = Mathf.Clamp(rb + r * .1f, .4f, 1.45f);
                        float v = CustoManete(axis, sign, rfs, pull, fwdS, upS, aa, cc, cc * rr);
                        if (v < bc) { bc = v; bestA = aa; bestC = cc; bestR = rr; }
                    }
            a0 = bestA; c = bestC; a2 = Mathf.Min(bestC * bestR, 95f);
            manetePrev[cache] = new Vector3(bestA, bestC, bestR);
            maneteQuadro[cache] = Time.frameCount;
        }

        float CustoManete(Vector3 axis, float sign, float[] rfs, float pull, Vector3 fwdS, Vector3 upS,
                          float a0, float c, float a2)
        {
            dAng[0] = a0; dAng[1] = c; dAng[2] = Mathf.Min(a2, 95f);
            Fk(3, axis, sign);
            float pen = 0f, gM = 1e9f, gD = 1e9f;
            for (int k = 0; k < 3; k++)
                for (int s = 0; s < Amostras.Length; s++)
                {
                    if (k == 0 && s == 0) continue;
                    DistObst(dQ[k] + (dQ[k + 1] - dQ[k]) * Amostras[s], rfs[k], 0f, out float dg, out float dl);
                    if (dg < 0f) pen += dg * dg;
                    if (dl < 0f) pen += dl * dl;
                    if (k == 1 && dl < gM) gM = dl;
                    if (k == 2 && dl < gD) gD = dl;
                }
            // ponta na frente do manete (o dedo passa por cima e engancha)
            Vector3 tip = dQ[3], perto = obLev[0];
            float bd = 1e9f;
            for (int i = 0; i + 1 < ob.nLev; i++)
            {
                Vector3 ab = obLev[i + 1] - obLev[i];
                float t = Mathf.Clamp01(Vector3.Dot(tip - obLev[i], ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f));
                Vector3 q = obLev[i] + ab * t;
                float dd = (tip - q).magnitude;
                if (dd < bd) { bd = dd; perto = q; }
            }
            float fr = Vector3.Dot(tip - perto, fwdS);
            float hook = fr < 0f ? fr * fr : 0f;
            // a ponta não fica pendurada abaixo do manete: no máximo ~1 cm abaixo do eixo dele, curvando por baixo,
            // e fica perto dele (polpa e ponta abraçando o manete)
            float abaixo = Mathf.Max(0f, Vector3.Dot(perto - tip, upS) - (rfs[2] + ob.lr + .004f));
            float longe = Mathf.Max(0f, bd - (rfs[2] + ob.lr + .006f));
            return 4000f * pen + gD * gD + pull * gM * gM + hook + 6f * abaixo * abaixo + 2f * longe * longe;
        }

        void CurlFingers(Transform hand, Vector3 palmLocal, List<Transform[]> fingers, float k, float c0, float c1, float c2)
        {
            Vector3 palm = hand.TransformDirection(palmLocal);
            foreach (var chain in fingers)
                DobrarDedo(chain, palm, k, c0, c1, c2);
        }

        /// <summary>
        /// Descer (u: 0→1) ou subir (u: 1→0) pelo lado esquerdo, como na vida real: pé esquerdo no chão,
        /// levanta apoiado no guidão, passa a perna direita por cima da rabeta e fica em pé ao lado da moto.
        /// </summary>
        /// <summary>Até aqui (fração de descer/subir) o corpo ainda está na pose de pilotagem.</summary>
        const float TransicaoPilotando = 0.18f;

        /// <summary>Ao cruzar da pose de pilotagem para a de descer/subir (e vice-versa) mistura: cabeça e braços pulavam 54°.</summary>
        void AvancarTransicao(float novo)
        {
            if (!MontarAnimado && tl < TransicaoPilotando != novo < TransicaoPilotando) TakeBlendSnapshot(0.25f);
            tl = novo;
        }

        const float AberturaPernaAoMontar = 0.16f;

        void TransitionPose(float u)
        {
            if (MontarAnimado) { PoseMontar(u, state == State.Mounting); return; }
            const float A = TransicaoPilotando;
            if (u < A) { RidePose(u / A); return; }

            Vector3 bf = BikeFwd, br = BikeRight;
            Quaternion upright = Quaternion.LookRotation(bf, Vector3.up);
            float stand = Seg(u, A, 0.45f);

            Vector3 seatHip = pivot.TransformPoint(HipPoint);
            Vector3 h1 = seatHip + pivot.TransformVector(new Vector3(-.08f, .065f, -.025f));
            Vector3 h2 = BikeGround(-.42f, HipPoint.z - .05f) + Vector3.up * (hipH - .11f);
            Vector3 sp = StandPoint();
            Vector3 h3 = sp + Vector3.up * (hipH - StandDrop);                                      // em pé ao lado
            Vector3 hip = u < 0.45f ? Vector3.Lerp(seatHip, h1, stand)
                        : u < 0.72f ? Vector3.Lerp(h1, h2, Seg(u, 0.45f, 0.72f))
                        : Vector3.Lerp(h2, h3, Seg(u, 0.72f, 1f));

            var p = new Pose();
            p.frame = Quaternion.Slerp(pivot.rotation, upright, stand);
            p.hip = hip;
            p.pelvisPitch = Mathf.Lerp(8f, 0f, stand);
            p.spinePitch = u < 0.45f ? Mathf.Lerp(lastRideSpine, 16f, stand)
                         : u < 0.62f ? Mathf.Lerp(16f, 30f, Seg(u, 0.45f, 0.62f))
                         : Mathf.Lerp(30f, 3f, Seg(u, 0.62f, 1f));
            p.spineRoll = -6f * Mathf.Sin(Seg(u, 0.45f, 0.9f) * Mathf.PI);

            // pé esquerdo: no chão; no fim dá um passo para o lado
            Vector3 g1 = BikeGround(-0.40f, -0.22f) + Vector3.up * ankleH;
            Vector3 fl = sp - br * FootSide + bf * 0.02f;
            fl.y = GroundY(fl, sp.y) + ankleH;
            float stepL = Seg(u, 0.80f, 0.95f);
            p.ankleL = Vector3.Lerp(g1, fl, stepL) + Vector3.up * Mathf.Sin(stepL * Mathf.PI) * 0.07f;
            p.poleL = hip + bf * 1f - br * 0.15f;
            p.footDirL = FlatFootDir(bf, 0f);

            // pé direito: pedaleira → por cima da rabeta → chão
            Vector3 pegR = PegAnkle(1f, pivot.up, pivot.forward);
            Vector3 fr = sp + br * FootSide + bf * 0.02f;
            fr.y = GroundY(fr, sp.y) + ankleH;
            float cruzamento = Mathf.Lerp(TailGrab.z, HipPoint.z, .3f);
            foreach (var candidato in ativos)
                if (candidato != null && candidato.pillionHost == moto && candidato.gameObject.activeInHierarchy)
                {
                    cruzamento = HipPoint.z + .05f;
                    break;
                }
            // sem garupa a perna passa mais atrás, por cima da rabeta: perto demais do quadril ela chicoteava
            if (cruzamento < HipPoint.z) cruzamento -= AberturaPernaAoMontar;
            float alturaCruzar = Mathf.Max(1.36f, HipPoint.y + .44f);
            Vector3 c1 = BikeGround(.28f, cruzamento); c1.y += alturaCruzar;
            Vector3 c2 = BikeGround(-.45f, cruzamento - .06f); c2.y += alturaCruzar - .06f;
            float sw = Seg(u, 0.43f, 0.80f);
            float o = 1f - sw;
            p.ankleR = u < 0.43f ? pegR : o * o * o * pegR + 3f * o * o * sw * c1 + 3f * o * sw * sw * c2 + sw * sw * sw * fr;
            // o joelho vira para baixo aos poucos enquanto a perna passa por cima (trocar de uma vez dava um estalo de 50°)
            float noAlto = Seg(u, 0.43f, 0.56f) * (1f - Seg(u, 0.62f, 0.78f));
            p.poleR = Vector3.Lerp(hip + bf * 1f + br * 0.15f, (hip + p.ankleR) * 0.5f - Vector3.up * 0.6f + bf * 0.2f, noAlto);
            p.footDirR = u < 0.52f ? Vector3.Slerp((pivot.forward * 0.92f - pivot.up * 0.38f).normalized, (bf * 0.6f - Vector3.up * 0.8f).normalized, Seg(u, 0.36f, 0.52f))
                       : Vector3.Slerp((bf * 0.6f - Vector3.up * 0.8f).normalized, FlatFootDir(bf, 0f), Seg(u, 0.66f, 0.8f));

            // mãos: a direita solta primeiro, a esquerda segura o guidão até o fim
            p.gripR = 1f - Seg(u, 0.55f, 0.75f);
            p.gripL = 1f - Seg(u, 0.78f, 0.96f);
            p.elbow = 12f;
            ApplyPose(p);
            // no alto o pé fica solto, alinhado com a canela (apontado para baixo ele virava contra o próprio joelho e rodava
            // 150° num quadro); perto da pedaleira e do chão vale a direção da sola
            Quaternion solto = calfR.rotation * rest[bones.IndexOf(footR)];
            footR.rotation = Quaternion.Slerp(footR.rotation, solto, noAlto);
        }

        /// <summary>Pose em pé/agachado no lugar do personagem (c = 0 em pé, 1 agachado).</summary>
        Pose StandPose(float c, Vector3 at, float yawDeg)
        {
            Quaternion yaw = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = yaw * Vector3.forward, right = yaw * Vector3.right;
            float gy = GroundY(at, at.y);
            var p = new Pose { frame = yaw };
            p.hip = new Vector3(at.x, gy + Mathf.Lerp(hipH - StandDrop, 0.5f, c), at.z) - fwd * 0.12f * c;
            p.pelvisPitch = 22f * c;
            p.spinePitch = Mathf.Lerp(3f, 32f, c);
            float spread = Mathf.Lerp(FootSide, FootSide * 1.5f, c);
            Vector3 fl = at - right * spread + fwd * Mathf.Lerp(0.02f, 0.14f, c);
            Vector3 fr = at + right * spread + fwd * Mathf.Lerp(0.02f, -0.08f, c);
            p.ankleL = new Vector3(fl.x, GroundY(fl, gy) + ankleH, fl.z);
            p.ankleR = new Vector3(fr.x, GroundY(fr, gy) + ankleH, fr.z);
            p.poleL = p.hip + fwd * 1f - right * (0.12f + 0.2f * c);
            p.poleR = p.hip + fwd * 1f + right * (0.12f + 0.2f * c);
            p.footDirL = FlatFootDir(fwd, 0f);
            p.footDirR = FlatFootDir(fwd, 0f);
            p.swingL = p.swingR = 38f * c;      // mãos nos joelhos ao levantar
            p.elbow = Mathf.Lerp(12f, 45f, c);
            return p;
        }

        /// <summary>Levantando a moto caída: agacha com as costas retas, segura guidão e alça e sobe com as pernas.</summary>
        void PickupPose(float u)
        {
            Vector3 face = -BikeRight * pickSide;
            float yawDeg = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            float c = u < 0.28f ? Seg(u, 0f, 0.25f) : 1f - Seg(u, 0.3f, 0.92f) * 0.85f;
            var p = StandPose(c * 0.85f, walker.position, yawDeg);
            p.swingL = p.swingR = Mathf.Lerp(0f, 25f, c);
            p.spinePitch = Mathf.Lerp(3f, 22f, c);      // costas retas: força nas pernas
            float hold = Seg(u, 0.04f, 0.24f) * (1f - Seg(u, 0.9f, 1f));
            p.gripL = p.gripR = hold;
            // de frente para a moto: a mão do lado da frente vai no guidão, a outra na alça da rabeta
            if (pickSide < 0f) { p.holdL = gripR; p.holdR = tailGrabR; }
            else { p.holdR = gripL; p.holdL = tailGrabL; }
            p.elbow = 25f;
            ApplyPose(p);
        }

        /// <summary>Andar e correr procedurais: passada com pés plantados, quadril subindo e descendo, braços em oposição.</summary>
        void WalkPose()
        {
            float v = animSpeed;
            float k = Mathf.Clamp01(v / 0.3f);
            float runK = Mathf.InverseLerp(2.1f, 3.4f, v);
            float L = StepLength(v);
            float beta = Mathf.Lerp(0.62f, 0.36f, runK);    // fração de apoio: 62% andando, ~36% correndo
            float ph = gaitPhase;

            // inclina na curva como qualquer corpo em movimento: tan(θ) = v·ω / g
            float roll = Mathf.Clamp(Mathf.Atan(v * yawRate * Mathf.Deg2Rad / 9.81f) * Mathf.Rad2Deg * 0.6f, -10f, 10f);
            Quaternion yaw = Quaternion.Euler(0f, walkYaw, 0f);
            Vector3 fwd = yaw * Vector3.forward, right = yaw * Vector3.right;
            var p = new Pose { frame = Quaternion.AngleAxis(-roll, fwd) * yaw };

            Vector3 basePos = walker.position;
            float gy = GroundY(basePos, basePos.y);
            float lift = Mathf.Lerp(0.085f, 0.32f, runK) * Mathf.Min(1f, L / 0.55f);

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float pp = Mathf.Repeat(ph + (i == 0 ? 0f : 0.5f), 1f);
                float off, up = 0f, toe;
                if (pp < beta)
                {
                    // apoio: o pé fica parado no chão enquanto o corpo passa por cima
                    float s = pp / beta;
                    off = Mathf.Lerp(beta * L, -beta * L, s);
                    toe = s > 0.7f ? (s - 0.7f) / 0.3f * 30f : s < 0.12f ? -(1f - s / 0.12f) * 14f : 0f;
                }
                else
                {
                    // balanço: o pé passa para frente, arqueando
                    float s = (pp - beta) / (1f - beta);
                    off = Mathf.Lerp(-beta * L, beta * L, Smooth(s));
                    // correndo o calcanhar sobe para trás logo depois de sair do chão (pico no início do balanço)
                    up = Mathf.Sin(Mathf.Pow(s, Mathf.Lerp(1f, 0.6f, runK)) * Mathf.PI) * lift;
                    toe = Mathf.Lerp(30f, -14f, Smooth(s));
                }
                off *= k; up *= k; toe *= k;
                Vector3 fp = basePos + fwd * (off + 0.02f) + right * side * FootSide;
                float fy = GroundY(fp, gy);
                float heel = Mathf.Max(0f, toe) * Mathf.Deg2Rad * footLen * 0.85f;   // calcanhar sobe na saída do passo
                Vector3 ankle = new Vector3(fp.x, fy + ankleH + up + heel, fp.z);
                Vector3 dir = FlatFootDir(fwd, toe);
                if (i == 0) { p.ankleL = ankle; p.footDirL = dir; } else { p.ankleR = ankle; p.footDirR = dir; }
            }

            // quadril: mais alto no meio do apoio andando, mais baixo no apoio correndo; balança para o pé de apoio
            float c = Mathf.Cos(4f * Mathf.PI * (ph - beta * 0.5f));
            float bob = Mathf.Lerp(0.022f, -0.03f, runK) * c * k;
            float sway = -0.028f * (1f - runK) * Mathf.Cos(2f * Mathf.PI * (ph - beta * 0.5f)) * k;
            float drop = StandDrop + 0.012f * k + 0.025f * runK;
            p.hip = new Vector3(basePos.x, gy + hipH - drop + bob, basePos.z) + right * sway;
            p.poleL = p.hip + fwd * 1f - right * 0.12f;
            p.poleR = p.hip + fwd * 1f + right * 0.12f;

            // tronco: inclina para frente correndo e ao acelerar; ombros giram contra o quadril
            float sb = Mathf.Sin(breath * 1.6f) * 0.8f * (1f - k);    // respiração parado
            p.pelvisPitch = runK * 5f;
            p.spinePitch = Mathf.Lerp(2f, 9f, runK) * k + Mathf.Clamp(accel * 2.2f, -6f, 9f) + sb;
            float arm = Mathf.Lerp(16f, 50f, runK) * Mathf.Clamp01(v / 1.2f);
            float cw = Mathf.Cos(2f * Mathf.PI * ph);                 // fase 0: pé esquerdo na frente
            p.swingR = arm * cw;
            p.swingL = -arm * cw;
            float twist = Mathf.Lerp(6f, 11f, runK) * k;
            p.spineYaw = -twist * cw;
            p.pelvisYaw = twist * 0.6f * cw;
            p.spineRoll = -roll * 0.3f;
            p.elbow = Mathf.Lerp(14f, 80f, runK) + 4f * k + 12f * runK * cw * cw;
            ApplyPose(p);
        }

        /// <summary>Inclina o tronco para frente (+) ou para trás (-) a partir do quadril: a bacia gira junto
        /// (as pernas são encaixadas depois), e o resto se divide pela coluna, como um piloto de verdade
        /// (costas quase retas, sem corcunda).</summary>
        void BendFwd(float deg, Vector3 right)
        {
            float bacia = rigPG2 ? .04f : .4f;
            Rot(pelvis, deg * bacia, right);
            Rot(spine1, deg * (rigPG2 ? .42f : .3f), right);
            Rot(spine2 != null ? spine2 : spine1, deg * (rigPG2 ? .32f : .2f), right);
            Rot(spine3 != null ? spine3 : (spine2 != null ? spine2 : spine1), deg * (rigPG2 ? .22f : .1f), right);
        }

        bool AproximarOmbros(float deg, Vector3 right)
        {
            float antes = Mathf.Max(Vector3.Distance(gripL.position, upL.position), Vector3.Distance(gripR.position, upR.position));
            BendFwd(deg, right);
            float depois = Mathf.Max(Vector3.Distance(gripL.position, upL.position), Vector3.Distance(gripR.position, upR.position));
            if (depois < antes) return true;
            // Depois do ponto mais próximo, dobrar mais afasta o ombro e causa uma correção em cascata.
            BendFwd(-deg, right);
            return false;
        }

        /// <summary>Gira a clavícula 4° levando o ombro na direção da manopla.</summary>
        static void Ombro(Transform clav, Transform upper, Vector3 alvo)
        {
            Quaternion q = Quaternion.FromToRotation(upper.position - clav.position, alvo - clav.position);
            clav.rotation = Quaternion.RotateTowards(Quaternion.identity, q, 4f) * clav.rotation;
        }

        static void Rot(Transform t, float deg, Vector3 axis)
        {
            if (t != null) t.rotation = Quaternion.AngleAxis(deg, axis) * t.rotation;
        }

        Vector3 PegAnkle(float side, Vector3 up, Vector3 fwd)
        {AlvoPe(moto,false,side,out var alvo,out _);return alvo;}

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static float Seg(float u, float a, float b) => Smooth((u - a) / (b - a));

        // direção calcanhar→ponta para o pé ficar chato no chão (+toe = ponta para baixo)
        Vector3 FlatFootDir(Vector3 fwdFlat, float toe)
        {
            float a = (footPitch0 + toe) * Mathf.Deg2Rad;
            return (fwdFlat * Mathf.Cos(a) - Vector3.up * Mathf.Sin(a)).normalized;
        }

        static void FootDir(Transform foot, Transform ball, Vector3 want)
        {
            foot.rotation = Quaternion.FromToRotation(ball.position - foot.position, want) * foot.rotation;
        }

        /// <summary>Pé direito arrastando no asfalto (com a "pedra de faísca" no tênis).</summary>
        void DragFoot(float fd, Vector3 up, Vector3 fwd, Vector3 right)
        {
            Vector3 ff = Flat(fwd).sqrMagnitude > 1e-4f ? Flat(fwd).normalized : moto.transform.forward;
            Vector3 fr = Vector3.Cross(Vector3.up, ff);
            Vector3 hip = pelvis.position;
            Vector3 g = Flat(hip) + ff * 0.16f + fr * 0.40f;
            g.y = GroundY(g, moto.transform.position.y);
            Vector3 dragAnkle = g + Vector3.up * (ankleH - 0.01f);
            Vector3 target = Vector3.Lerp(PegAnkle(1f, up, fwd), dragAnkle, fd);
            TwoBone(thighR, calfR, footR, target, hip + ff * 0.6f + fr * 0.55f + Vector3.up * 0.1f);
            FootDir(footR, ballR, Vector3.Slerp((fwd * 0.92f - up * 0.38f).normalized, FlatFootDir(ff, -8f), fd));

            // sola de borracha arrastando no chão: só poeira, nunca faísca
            if (moto.scrapeFx != null && fd > 0.6f)
            {
                Vector3 sole = ballR.position;
                float gy = GroundY(sole, g.y);
                if (sole.y - ballH - gy < 0.05f)
                    moto.scrapeFx.Scrape(new Vector3(sole.x, gy + 0.01f, sole.z), 0.35f, Vector3.up, 0f);
            }
        }

        void Leg(Transform thigh, Transform calf, Transform foot, Transform ball, float side, Vector3 up, Vector3 fwd, Vector3 right)
        {
            Vector3 polo = JoelhoMontado(moto, false, side);
            if (JoelhoLateralPiloto(moto) > 0f)
            {
                AlvoPe(moto, false, side, out var tornozelo, out _);
                polo = PoloJoelhoNoTanque(moto, side, thigh, calf, foot, tornozelo, polo);
            }
            PernaApoiada(moto, false, side, thigh, calf, foot, polo);
        }

        /// <summary>
        /// Marcha à ré a pé: os dois pés paddleiam no chão e empurram a moto para trás, alternados.
        /// A largura dos pés acompanha a pedaleira da moto (per-bike). A cadência anda com a distância
        /// percorrida, então parado os pés ficam plantados (sem pisar no lugar) e o passo nunca "corre".
        /// </summary>
        void ReversePaddle(float rev, Vector3 up, Vector3 fwd, Vector3 right)
        {
            apoioRe=0;
            float v = moto != null ? Mathf.Abs(moto.ForwardSpeed) : 0f;     // velocidade de ré (m/s)
            revPhase += v * Time.deltaTime / 0.7f;     // passada de 0,7 m (ré mais rápida)
            revPhase -= Mathf.Floor(revPhase);
            float footX = Mathf.Max(0.22f, PegPoint.x + 0.01f);
            // pés 180° fora de fase: um apoia e empurra enquanto o outro balança para reposicionar
            PaddleFoot(-1f,(revPhase+.5f)%1f,rev,footX,up,fwd,right,ref revStanceL,ref revPlantL,ref revLiftL,ref revSwingL,ref revQL,ref revRotL,revStanceR,thighL,calfL,footL,ballL);
            PaddleFoot(1f,revPhase,rev,footX,up,fwd,right,ref revStanceR,ref revPlantR,ref revLiftR,ref revSwingR,ref revQR,ref revRotR,revStanceL,thighR,calfR,footR,ballR);
            // nenhum pé alcança o chão (nem na ponta): a partir daí a moto inclina e o pé de baixo empurra
            quadrosSemAlcanceRe=rev>.95f&&revPlantL==Vector3.zero&&revPlantR==Vector3.zero?quadrosSemAlcanceRe+1:0;
            if(quadrosSemAlcanceRe>20)inclinarRe=true;
        }

        void PaddleFoot(float side, float q, float rev, float footX, Vector3 up, Vector3 fwd, Vector3 right,
                        ref float wasStance, ref Vector3 plant, ref Vector3 liftFrom,ref float swing,ref float qAnterior,ref Quaternion rotPlant,float outroApoiado,
                        Transform thigh, Transform calf, Transform foot, Transform ball)
        {
            const float stanceFrac = 0.62f;        // fração da passada com o pé no chão
            float zPlant = HipPoint.z+.10f;
            bool temChao=AmostraChaoRe(footX*side,zPlant,out var chao,out var normal);
            var calcado=side<0?calcadoL:calcadoR;Vector3 ff=Flat(fwd).sqrMagnitude>1e-4f?Flat(fwd).normalized:moto.transform.forward;
            Vector3 rumoChao=Vector3.ProjectOnPlane(ff,normal).normalized;if(rumoChao.sqrMagnitude<.01f)rumoChao=ff;
            Quaternion noChao=Quaternion.LookRotation(rumoChao,normal)*Quaternion.Inverse(calcado.baseLocal);
            Vector3 nextPlant=chao-noChao*calcado.sola;
            float alcance=Vector3.Distance(thigh.position,calf.position)+Vector3.Distance(calf.position,foot.position);
            // Moto alta: com o pé chato a perna não chega ao chão. O piloto apoia na ponta do pé — o calçado gira
            // sobre a bola do pé (a sola medida fica no chão) até o tornozelo subir o bastante, até 64°.
            if(temChao&&Vector3.Distance(thigh.position,nextPlant)>=alcance*.93f)
            {
                Vector3 eixoLado=Vector3.Cross(normal,rumoChao).normalized;
                for(float ponta=8f;ponta<=64f;ponta+=8f)
                {
                    var r=Quaternion.AngleAxis(ponta,eixoLado)*noChao;var p=chao-r*calcado.sola;
                    if(Vector3.Distance(thigh.position,p)<alcance*.93f){noChao=r;nextPlant=p;break;}
                    if(ponta>=64f){noChao=r;nextPlant=p;}
                }
            }
            // na ponta do pé o piloto alcança até ~5 cm além da perna esticada (tornozelo e quadril cedem)
            temChao&=Vector3.Distance(thigh.position,nextPlant)<alcance*1.06f;
            if(!temChao){plant=liftFrom=Vector3.zero;wasStance=0;PernaApoiada(moto,false,side,thigh,calf,foot,thigh.position+ff*.4f+right*side*.3f);return;}
            if(plant==Vector3.zero){plant=liftFrom=nextPlant;rotPlant=noChao;swing=-1f;}
            Vector3 solaPlant=plant+rotPlant*calcado.sola,rel=solaPlant-moto.transform.position;
            bool aindaTemChao=AmostraChaoRe(Vector3.Dot(rel,BikeRight),Vector3.Dot(rel,BikeFwd),out var suporte,out _)&&Mathf.Abs(suporte.y-solaPlant.y)<.025f;
            // passo seguinte: a perna esticou além do apoio (ou o pé ficou longe à frente com a moto indo para trás)
            float distPe=Vector3.Distance(thigh.position,plant);
            bool esticando=distPe>alcance*.96f&&(distPe>alcance*1.09f||Vector3.Dot(plant-thigh.position,ff)>.2f);
            bool iniciarFase=qAnterior<stanceFrac&&q>=stanceFrac&&Mathf.Abs(moto.ForwardSpeed)>.03f;qAnterior=q;
            bool outroEmPasso=side<0?revSwingR>=0:revSwingL>=0;
            if(swing<0f&&(iniciarFase||esticando||!aindaTemChao)&&(outroApoiado>.5f||side<0&&!outroEmPasso)){swing=0;liftFrom=plant;}
            Vector3 target=plant;Quaternion rotAlvo=rotPlant;bool inStance=swing<0f&&aindaTemChao&&!esticando;
            if(swing>=0f)
            {
                // Uma passada iniciada termina mesmo quando a moto para, sem congelar um pé no ar.
                swing=Mathf.Min(1,swing+Time.deltaTime/.22f);float s=Smooth(swing);target=Vector3.Lerp(liftFrom,nextPlant,s)+Vector3.up*(Mathf.Sin(s*Mathf.PI)*.065f);rotAlvo=Quaternion.Slerp(rotPlant,noChao,s);
                if(swing>=1f){plant=nextPlant;rotPlant=noChao;swing=-1f;inStance=true;}
            }
            wasStance=inStance?1f:0f;
            // entra suave vindo da pedaleira conforme rev (transição parada->ré sem salto)
            Vector3 a = Vector3.Lerp(PegAnkle(side, up, fwd), target, Smooth(rev));
            Vector3 pole = pelvis.position + ff * 0.2f + right * (side * 0.5f) + Vector3.up * 0.05f;   // joelho para frente/fora
            // o joelho sai do tanque aos poucos, junto com o pé (antes abria 30 cm no primeiro quadro da ré)
            Vector3 poloMontado = JoelhoMontado(moto, false, side);
            if (JoelhoLateralPiloto(moto) > 0f) poloMontado = PoloJoelhoNoTanque(moto, side, thigh, calf, foot, a, poloMontado);
            pole = Vector3.Lerp(poloMontado, pole, Smooth(rev));
            TwoBone(thigh, calf, foot, a, pole);
            AlvoPe(moto,false,side,out _,out var noApoio);foot.rotation=Quaternion.Slerp(noApoio,rotAlvo,Smooth(rev));
            if(inStance&&Vector3.Distance(foot.position,target)<.055f)apoioRe=Mathf.Max(apoioRe,Smooth(rev));
        }
        bool ChaoRe(float x,float z,out Vector3 ponto)
            =>AmostraChaoRe(x,z,out ponto,out _);
        bool AmostraChaoRe(float x,float z,out Vector3 ponto,out Vector3 normal)
        {
            var p=moto.transform.position+BikeRight*x+BikeFwd*z;int n=Physics.RaycastNonAlloc(p+Vector3.up*.65f,Vector3.down,hitsRe,1.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);float perto=float.MaxValue;ponto=p;normal=Vector3.up;
            for(int i=0;i<n;i++){var h=hitsRe[i];if(h.normal.y<.65f||h.collider.transform.IsChildOf(moto.transform)||h.collider.GetComponentInParent<Rider>()!=null||h.distance>=perto)continue;perto=h.distance;ponto=h.point;normal=h.normal;}
            return perto<float.MaxValue;
        }

        void Arm(Transform upper, Transform lower, Transform hand, Transform grip, float side, Vector3 palmLocal,
                 List<Transform[]> fingers, Vector3 up, Vector3 fwd, Vector3 right)
            => Arm(upper, lower, hand, grip, side, palmLocal, fingers, up, fwd, right, 1f, Vector3.zero);

        void Arm(Transform upper, Transform lower, Transform hand, Transform grip, float side, Vector3 palmLocal,
                 List<Transform[]> fingers, Vector3 up, Vector3 fwd, Vector3 right, float w, Vector3 from)
        {
            Vector3 wrist = grip.position - fwd * 0.055f + up * 0.03f - right * side * 0.02f;
            if (w < 1f) wrist = Vector3.Lerp(from, wrist, w);
            Vector3 elbow = upper.position + right * side * (0.3f + elbowOut) - up * 0.25f - fwd * 0.05f;
            TwoBone(upper, lower, hand, wrist, elbow);

            // mão por cima da manopla: dedos para frente/baixo, palma para baixo
            Quaternion before = hand.rotation;
            Transform mid = fingers.Count > 1 && fingers[1][0] != null ? fingers[1][0] : null;
            Vector3 fdir = mid != null ? (mid.position - hand.position).normalized : (wrist - lower.position).normalized;
            Vector3 wantF = (fwd * 0.8f - up * 0.45f + right * side * 0.2f).normalized;
            hand.rotation = Quaternion.FromToRotation(fdir, wantF) * hand.rotation;
            Vector3 palm = hand.TransformDirection(palmLocal);
            Vector3 wantPalm = Vector3.ProjectOnPlane(-up * 0.7f - fwd * 0.3f - right * side * 0.3f, wantF);
            if (wantPalm.sqrMagnitude > 1e-6f)
                hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(palm, wantF), wantPalm, wantF), wantF) * hand.rotation;
            if (w < 1f) hand.rotation = Quaternion.Slerp(before, hand.rotation, w);

            // dedos fechados em volta da manopla
            CurlFingers(hand, palmLocal, fingers, 1f, Mathf.Lerp(12f, 45f, w), Mathf.Lerp(18f, 60f, w), Mathf.Lerp(10f, 40f, w));
        }

        /// <summary>IK de dois ossos: posiciona o joelho/cotovelo no plano do "pole" e a ponta no alvo.</summary>
        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            Vector3 A = a.position;
            float lab = (b.position - A).magnitude, lbc = (c.position - b.position).magnitude;
            if (lab <= .001f || lbc <= .001f || !float.IsFinite(lab + lbc + target.sqrMagnitude + pole.sqrMagnitude)) return;
            ResolverDoisOssos(A, b.position, a.forward, lab, lbc, target, pole, out Vector3 Bd, out Vector3 T);
            a.rotation = Quaternion.FromToRotation(b.position - A, Bd - A) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, T - b.position) * b.rotation;
        }

        static void ResolverDoisOssos(Vector3 A, Vector3 joelhoAtual, Vector3 frente,
            float lab, float lbc, Vector3 target, Vector3 pole, out Vector3 Bd, out Vector3 T)
        {
            if (lab <= .001f || lbc <= .001f || !float.IsFinite(lab + lbc + target.sqrMagnitude + pole.sqrMagnitude))
            {
                Bd = joelhoAtual;
                T = joelhoAtual + frente * lbc;
                return;
            }
            Vector3 toT = target - A;
            float lat = Mathf.Clamp(toT.magnitude, Mathf.Abs(lab - lbc) + 0.001f, lab + lbc - 0.001f);
            Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : frente;
            float cosA = Mathf.Clamp((lab * lab + lat * lat - lbc * lbc) / (2f * lab * lat), -1f, 1f);
            Vector3 bend = Vector3.ProjectOnPlane(pole - A, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(joelhoAtual - A, dir);
            if (bend.sqrMagnitude < 1e-8f)
                bend = Vector3.ProjectOnPlane(Mathf.Abs(dir.y) < .9f ? Vector3.up : Vector3.forward, dir);
            bend.Normalize();
            Bd = A + dir * (cosA * lab) + bend * (Mathf.Sqrt(1f - cosA * cosA) * lab);
            T = A + dir * lat;
        }
    }
}
