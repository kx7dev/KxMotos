using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Câmera do jogo, estável (sem balanço):
    ///  - perseguição: distância e FOV fixos, horizonte nivelado e altura referenciada à rua, sem seguir saltos;
    ///  - primeira pessoa: ponto de visão fixo, independente de animação, suspensão, grau e inclinação;
    ///  - a pé: terceira pessoa atrás do ombro, ou primeira pessoa.
    /// Arraste com o mouse (ou o dedo na parte de cima da tela) para olhar em volta; roda do mouse
    /// (ou pinça) para zoom. Tecla V (ou o botão de câmera do HUD) troca a câmera.
    /// </summary>
    [DefaultExecutionOrder(200)]   // depois da moto e da pose do piloto: sem tremedeira de um quadro
    [RequireComponent(typeof(Camera))]
    public partial class ChaseCamera : MonoBehaviour
    {
        /// <summary>Ajuste do campo de visão escolhido no menu de gráficos (graus).</summary>
        public static float FovOffset;
        /// <summary>Avisa o HUD quando a câmera muda (mostra o nome).</summary>
        public static System.Action<string> ViewChanged;
        /// <summary>Sensibilidade do mouse no PC (1 = padrão). Ajustável no menu de opções.</summary>
        public static float MouseSensibilidade = 1f;
        /// <summary>Sensibilidade do arraste com o dedo (1 = padrão). Menu Configurações > Câmera.</summary>
        public static float ToqueSensibilidade = 1f;
        /// <summary>Inverte o eixo vertical da câmera (dedo e mouse).</summary>
        public static bool InverterY;
        public static readonly string[] NomesVista = { "Perseguição", "Longe", "Perto", "1ª pessoa" };
        /// <summary>Vista atual (0 perseguição, 1 longe, 2 perto, 3 primeira pessoa).</summary>
        public int Vista => view;
        /// <summary>Escolhe a vista direto (seletor do menu), igual a apertar V até chegar nela.</summary>
        public string DefinirVista(int v)
        {
            v = Mathf.Clamp(v, 0, viewName.Length - 1);
            if (v == view) return viewName[view];
            view = (v + viewName.Length - 1) % viewName.Length;
            return CycleView();
        }

        static readonly float[] viewZoom = { 1f, 1.45f, 0.72f, 1f };
        static readonly string[] viewName = { "Perseguição", "Longe", "Perto", "Primeira pessoa" };
        const int ViewFirst = 3;
        int view;
        bool mouseOnUI;
        bool janelaComFoco=true,uiAnterior;
        int ignorarEntrada=2;

        public bool FirstPerson => view == ViewFirst;

        /// <summary>Botão de câmera do painel / tecla V: perseguição, longe, perto e primeira pessoa.</summary>
        public string CycleView()
        {
            view = (view + 1) % viewName.Length;
            zoom = viewZoom[view];
            orbitYaw = orbitPitch = pendYaw = pendPitch = 0f;
            ReiniciarEntrada();
            fpReady = false;
            ViewChanged?.Invoke(viewName[view]);
            return viewName[view];
        }

        static bool OverUI(int pointerId = -1)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            return es != null && (pointerId < 0 ? es.IsPointerOverGameObject() : es.IsPointerOverGameObject(pointerId));
        }

        public MotoController moto;
        /// <summary>Quando o piloto está a pé, a câmera segue ele.</summary>
        public Transform walker;
        float walkCamYaw;
        bool wasWalking;
        Camera cam;
        Vector3 vel;

        float orbitYaw, orbitPitch, zoom = 1f, idleTimer;
        float lastPinch = -1f;

        // perseguição
        float camYaw,pivotY,pivotX,pivotZ,camDist=-1f,zoomS=1f;
        bool chaseReady;
        bool alturaPronta,cameraApoiada;float alturaSobreRua,fpWalkHeight=1.65f,offsetOlhosYaw;
        readonly RaycastHit[] paredeHits=new RaycastHit[32];
        // arraste do dedo/mouse ainda não aplicado (entra suave, sem tremer)
        float pendYaw, pendPitch;
        // primeira pessoa
        bool fpReady;
        Transform hiddenHead;
        Vector3 hiddenHeadScale = Vector3.one;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1500f;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += AntesDaCameraFP;
            RenderPipelineManager.endCameraRendering += DepoisDaCameraFP;
            RenderPipelineManager.endContextRendering += AposDesenhar;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= AntesDaCameraFP;
            RenderPipelineManager.endCameraRendering -= DepoisDaCameraFP;
            RenderPipelineManager.endContextRendering -= AposDesenhar;
            visaoMontada = false;
            LiberarMalhasPrimeiraPessoa();
            ShowHead();
        }

        /// <summary>Compatibilidade com emissores de impacto. A câmera fixa não recebe tremores.</summary>
        public void Shake(float amount)
        {
            // A câmera fixa não recebe impulsos de suspensão, salto, motor ou colisão.
        }

        public void Snap()
        {
            if (moto == null) return;
            vel = Vector3.zero;
            orbitYaw = orbitPitch = pendYaw = pendPitch = 0f;
            ReiniciarEntrada();
            Vector3 f = Vector3.ProjectOnPlane(moto.transform.forward, Vector3.up).normalized;
            camYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            pivotX = moto.transform.position.x; pivotZ = moto.transform.position.z; pivotY = moto.transform.position.y;
            camDist = -1f; zoomS = zoom;
            chaseReady = true; fpReady = false;
            ReiniciarTerreno();alturaPronta=false;cameraApoiada=moto.Grounded;offsetOlhosYaw=0f;AlturaDaRua(0f);
            Vector3 foco=new Vector3(pivotX,pivotY+.95f,pivotZ);
            transform.position = foco - f * 3.6f * zoom + Vector3.up * .32f;
            transform.position=ProtegerSolo(foco,transform.position);
            transform.rotation = Quaternion.LookRotation(foco-transform.position,Vector3.up);
        }

        float AlturaDaRua(float dt)=>AtualizarPlanoCamera(dt);
        void AcompanharRumo(float rumo)
        {
            if(!moto.Crashed&&moto.Grounded)
            {
                // Absorve a rotação ocorrida no ar no offset da órbita, preservando o enquadramento no pouso.
                if(!cameraApoiada){float diferenca=Mathf.DeltaAngle(rumo,camYaw);orbitYaw+=diferenca;offsetOlhosYaw+=diferenca;}
                camYaw=rumo;
            }
            cameraApoiada=moto.Grounded&&!moto.Crashed;
        }

        // ------------------------------------------------------------------ quadro
        void LateUpdate()
        {
            UpdateCursorLock();     // antes de qualquer return: o cursor precisa ser tratado até pausado
            if (moto == null) { visaoMontada = false; ShowHead(); return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;   // pausado

            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame) CycleView();

            var rider = Rider.Instance;
            Transform head = rider != null ? rider.Head : null;
            bool fp = FirstPerson && head != null && !moto.Crashed;
            visaoMontada = fp && walker == null;

            if (walker != null)
            {
                chaseReady = false;   // ao voltar para a moto, começa atrás dela (sem girar a tela)
                if (fp) FirstPersonWalk(dt, head); else { ShowHead(); WalkerCamera(dt); }
                return;
            }
            wasWalking = false;
            if (fp) { chaseReady = false; FirstPersonBike(dt, head); }
            else { ShowHead(); BikeChase(dt); }
        }

        // ------------------------------------------------------------------ perseguição (moto)
        void BikeChase(float dt)
        {
            ReadOrbitInput(dt, -6f, 8f);
            cam.nearClipPlane = 0.1f;
            zoomS = zoom;

            Transform t = moto.transform;
            Vector3 f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = transform.forward;
            f.Normalize();
            float bikeYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (!chaseReady)
            {
                camYaw = bikeYaw;
                pivotX = t.position.x; pivotZ = t.position.z; pivotY = t.position.y;
                camDist = -1f;
                chaseReady = true;
            }

            // Direção: segue o rumo da moto de perto (sem "abrir" nas curvas). No AR (salto) a câmera NÃO persegue
            // o rumo — a moto balança/gira no ar e isso giraria a imagem; a órbita absorve essa diferença ao pousar.
            // Caída, a moto rola e a câmera também não gira junto.
            AcompanharRumo(bikeYaw);
            // X/Z acompanham a pose interpolada do rigidbody, sem uma segunda mola de perseguição.
            pivotX=t.position.x;pivotZ=t.position.z;AlturaDaRua(dt);
            Vector3 focus = new Vector3(pivotX, pivotY + 0.95f, pivotZ);

            // distância e altura fixas (não mudam com velocidade, freada ou grau)
            float dist = 3.6f * zoomS;
            float height = 1.27f; // zoom altera a distância, preservando a altura de perseguição
            Quaternion q = Quaternion.Euler(orbitPitch, camYaw + orbitYaw, 0f);
            Vector3 desired = focus - q * Vector3.forward * dist + Vector3.up * (height - 0.95f);

            // parede atrás: aproxima rápido e volta devagar (sem pulos)
            Vector3 arm = desired - focus;
            float full = arm.magnitude;
            float want = (AvoidWalls(focus, desired) - focus).magnitude;
            if (camDist < 0f) camDist = want;
            camDist = want < camDist ? want : Mathf.Lerp(camDist,want,1f-Mathf.Exp(-4f*dt));
            Vector3 pos = full > 1e-4f ? focus + arm / full * camDist : desired;
            if (pos.y < pivotY + 0.3f) pos.y = pivotY + 0.3f;
            pos=ProtegerSolo(focus,pos);

            // Um único foco, inclusive durante a órbita; não muda o alvo quando o mouse começa a mover.
            Vector3 look = focus;
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);   // horizonte sempre reto
            vel = Vector3.zero;

            // A velocidade não altera a perspectiva escolhida.
            cam.fieldOfView = 60f + FovOffset;

        }

        // não deixa a câmera atravessar prédios e muros (ignora a própria moto e o piloto)
        Vector3 AvoidWalls(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return to;
            int hits=Physics.SphereCastNonAlloc(from,RaioCamera,d/len,paredeHits,len,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best = len;
            Transform riderT = Rider.Instance != null ? Rider.Instance.transform : null;
            for(int i=0;i<hits;i++)
            {
                var h=paredeHits[i];
                if (h.distance <= 0f) continue;
                Transform ht = h.collider.transform;
                if (ht.IsChildOf(moto.transform) || (riderT != null && ht.IsChildOf(riderT)) || (walker != null && ht.IsChildOf(walker))) continue;
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;   // objetos soltos
                best = Mathf.Min(best, h.distance);
            }
            return best < len ? from + d / len * Mathf.Max(0.4f, best - 0.1f) : to;
        }

        // ------------------------------------------------------------------ primeira pessoa (moto)
        // Suporte de visão no chassi. A ficha de ergonomia determina a posição neutra por moto.
        const float FpInclinacao = 24f;
        const float FpSegueGrau = .6f;
        const float FpOlharCorpoMax = 36f;
        MotoController fpMoto;
        uint fpReset;
        bool fpGarupa;
        Vector3 fpOffset;
        float fpArfagem;

        Vector3 CalcularVisaoMoto(bool garupa)
        {
            var ficha = ErgonomiaFichas.De(moto.tipoModelo);
            float inclinacao = (garupa ? 16f : Mathf.Clamp(ficha?.troncoAlvo ?? 24f, 12f, 48f)) * Mathf.Deg2Rad;
            Vector3 quadril = garupa ? moto.GarupaHip : moto.riderHip;
            // Nestas três fichas a manga entra no plano próximo durante o contrapeso alto.
            float folgaManga = !garupa && moto.tipoModelo is 0 or 4 or 7
                ? .10f * Mathf.InverseLerp(16f, 45f, moto.Wheelie) : 0f;
            return new Vector3(quadril.x, quadril.y + .485f * Mathf.Cos(inclinacao),
                quadril.z + .49f * Mathf.Sin(inclinacao) + .125f + folgaManga);
        }

        void FirstPersonBike(float dt, Transform head)
        {
            ReadOrbitInput(dt, -35f, 45f);
            cam.nearClipPlane = 0.03f;
            Transform lp = moto.leanPivot != null ? moto.leanPivot : moto.transform;

            // Recorte na renderização da câmera local. O rig continua inteiro para a física e o online.
            if (PrepararMalhaPrimeiraPessoa(Rider.Instance)) ShowHead();
            else HideHead(BaseDoPescoco(head));
            bool garupa = Rider.Instance != null && Rider.Instance.IsPillion;
            Vector3 alvo = lp.TransformPoint(CalcularVisaoMoto(garupa)) - moto.transform.position;
            float arfagem = Mathf.Asin(Mathf.Clamp(lp.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float rumo = moto.transform.eulerAngles.y;
            if (!fpReady || fpMoto != moto || fpReset != moto.ResetSequence || fpGarupa != garupa)
            {
                fpOffset = alvo;
                fpArfagem = arfagem;
                camYaw = rumo;
                fpMoto = moto;
                fpReset = moto.ResetSequence;
                fpGarupa = garupa;
                fpReady = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-dt / .10f);
                fpOffset = Vector3.Lerp(fpOffset, alvo, k);
                fpArfagem = Mathf.Lerp(fpArfagem, arfagem, k);
                camYaw = Mathf.LerpAngle(camYaw, rumo, 1f - Mathf.Exp(-(moto.Grounded ? 22f : 6f) * dt));
            }
            Vector3 olhos = moto.transform.position + fpOffset;

            // visão: rumo da moto, horizonte reto, olhando um pouco para baixo; acompanha parte do grau
            float empinada = fpArfagem;
            float paraBaixo = Mathf.Min(FpInclinacao + empinada * (1f - FpSegueGrau), FpOlharCorpoMax);   // em relação à moto
            Quaternion target = Quaternion.Euler(0, camYaw, 0) * Quaternion.Euler(orbitPitch + paraBaixo - empinada, orbitYaw, 0f);

            Vector3 baseFixa = moto.transform.position; baseFixa.y = AlturaDaRua(dt);
            transform.position = ProtegerSolo(baseFixa + Vector3.up * .8f, olhos);
            transform.rotation = target;
            vel = Vector3.zero;

            cam.fieldOfView = 72f + FovOffset;

        }

        // ------------------------------------------------------------------ primeira pessoa (a pé)
        void FirstPersonWalk(float dt, Transform head)
        {
            AlturaDaRua(dt);
            if (!wasWalking)
            {
                wasWalking = true;
                Vector3 cf = transform.forward; cf.y = 0f;
                walkCamYaw = cf.sqrMagnitude > 1e-4f ? Mathf.Atan2(cf.x, cf.z) * Mathf.Rad2Deg : walker.eulerAngles.y;
                orbitYaw = 0f; orbitPitch = 0f;
                lastWalker = walker.position;
                fpWalkHeight=Mathf.Clamp(head.position.y-walker.position.y+.09f,1.4f,1.9f);
            }
            float before = orbitYaw;
            ReadOrbitInput(dt, -60f, 70f);
            walkCamYaw += orbitYaw - before;
            orbitYaw = before;
            lastWalker = walker.position;

            cam.nearClipPlane = 0.03f;
            HideHead(head);
            Vector3 fwd = Quaternion.Euler(0f, walkCamYaw, 0f) * Vector3.forward;
            Vector3 basePessoa=new Vector3(walker.position.x,Mathf.Max(walker.position.y,pivotY),walker.position.z);
            Vector3 olhos=basePessoa + Vector3.up * fpWalkHeight + fwd * 0.12f;
            transform.position=ProtegerSolo(basePessoa+Vector3.up,olhos);
            transform.rotation = Quaternion.Euler(orbitPitch, walkCamYaw, 0f);
            vel = Vector3.zero;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 70f + FovOffset, dt * 3f);
        }

        // primeiro osso do pescoço (logo acima da coluna/peito); sem coluna reconhecível, a própria cabeça
        Transform BaseDoPescoco(Transform head)
        {
            if (head == baseCabeca) return basePescocoCache;
            baseCabeca = head; basePescocoCache = head;
            for (Transform t = head, p = head.parent; p != null; t = p, p = p.parent)
            {
                string n = p.name.ToLowerInvariant();
                if (n.Contains("spine") || n.Contains("chest") || n.Contains("peito")) { basePescocoCache = t; break; }
            }
            return basePescocoCache;
        }
        Transform baseCabeca, basePescocoCache;

        // O osso escondido volta ao tamanho normal logo depois de desenhar: a lógica do piloto (postura, colisores,
        // jogo online) roda no quadro seguinte com o esqueleto inteiro, e o LateUpdate da câmera esconde de novo.
        void AposDesenhar(ScriptableRenderContext ctx, List<Camera> cams)
        {
            if (hiddenHead != null) hiddenHead.localScale = hiddenHeadScale;
        }

        void HideHead(Transform head)
        {
            if (hiddenHead != head)
            {
                ShowHead();
                hiddenHead = head;
                hiddenHeadScale = head.localScale;
            }
            head.localScale = hiddenHeadScale * 0.001f;   // a cada quadro: a animação pode reescrever a escala
        }

        void ShowHead()
        {
            if (hiddenHead != null) hiddenHead.localScale = hiddenHeadScale;
            hiddenHead = null;
        }


        // ------------------------------------------------------------------ terceira pessoa a pé
        // câmera livre atrás do ombro. O ponto que ela segue é suavizado, mas o giro do mouse é direto (sem "nadar" atrás).
        // Andando para o lado, a câmera é puxada pelo personagem como se estivesse presa a uma corda: a curva fica aberta e
        // contínua. (Perseguir as costas dele a até 240°/s realimentava o W+D: ele rodava em círculos a 150°/s sem parar.)
        const float CordaCameraAPe = 4.2f;          // m: quanto menor, mais rápido ela vai para trás do personagem
        const float PitchMinimoAPe = -28f, PitchMaximoAPe = 48f;
        float velCamYaw, acelCamYaw, bracoAPe;
        Vector3 focoAPe, velFocoAPe, entradaPos;
        Quaternion entradaRot = Quaternion.identity;
        float entradaAPe = 1f;

        void WalkerCamera(float dt)
        {
            AlturaDaRua(dt);
            cam.nearClipPlane = 0.1f;
            bool entrou = !wasWalking;
            if (!wasWalking)
            {
                wasWalking = true;
                Vector3 cf = transform.forward; cf.y = 0f;
                walkCamYaw = cf.sqrMagnitude > 1e-4f ? Mathf.Atan2(cf.x, cf.z) * Mathf.Rad2Deg : walker.eulerAngles.y;
                orbitYaw = 0f;
                orbitPitch = 8f;
                lastWalker = walker.position;
                velCamYaw = acelCamYaw = 0f;
                bracoAPe = -1f;
            }
            float before = orbitYaw;
            ReadOrbitInput(dt, PitchMinimoAPe, PitchMaximoAPe);
            walkCamYaw += orbitYaw - before;   // arrastar gira a câmera de verdade (não volta sozinha)
            orbitYaw = before;
            Vector3 wv = walker.position - lastWalker;
            lastWalker = walker.position;
            wv.y = 0f;
            float spd = wv.magnitude / Mathf.Max(dt, 1e-4f);
            float dif = Mathf.DeltaAngle(walkCamYaw, walker.eulerAngles.y);
            float livre = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2f, idleTimer));   // mexeu no mouse: quem manda é ele
            float puxa = spd > 20f ? 0f : livre * spd * Mathf.Sin(dif * Mathf.Deg2Rad) / CordaCameraAPe * Mathf.Rad2Deg;
            velCamYaw = Mathf.SmoothDamp(velCamYaw, Mathf.Clamp(puxa, -75f, 75f), ref acelCamYaw, 0.22f, Mathf.Infinity, dt);
            walkCamYaw += velCamYaw * dt;

            // foco: acompanha de perto no chão e amacia degrau, salto e pouso
            Vector3 alvo = new Vector3(walker.position.x, Mathf.Max(walker.position.y, pivotY) + 1.5f, walker.position.z);
            if (entrou || (alvo - focoAPe).sqrMagnitude > 9f) { focoAPe = alvo; velFocoAPe = Vector3.zero; }
            focoAPe.x = Mathf.SmoothDamp(focoAPe.x, alvo.x, ref velFocoAPe.x, 0.06f, Mathf.Infinity, dt);
            focoAPe.z = Mathf.SmoothDamp(focoAPe.z, alvo.z, ref velFocoAPe.z, 0.06f, Mathf.Infinity, dt);
            focoAPe.y = Mathf.SmoothDamp(focoAPe.y, alvo.y, ref velFocoAPe.y, 0.12f, Mathf.Infinity, dt);

            Quaternion q = Quaternion.Euler(orbitPitch, walkCamYaw, 0f);
            Vector3 desired = focoAPe - q * Vector3.forward * (3.0f * zoom) + q * Vector3.right * 0.35f;
            // parede atrás: chega perto depressa e se afasta devagar, sem pular
            Vector3 braco = desired - focoAPe;
            float cheio = braco.magnitude, cabe = (AvoidWalls(focoAPe, desired) - focoAPe).magnitude;
            bracoAPe = bracoAPe < 0f ? cabe : Mathf.Lerp(bracoAPe, cabe, 1f - Mathf.Exp(-(cabe < bracoAPe ? 22f : 3.5f) * dt));
            Vector3 pos = focoAPe + braco / Mathf.Max(0.01f, cheio) * Mathf.Min(bracoAPe, cheio);
            if (pos.y < pivotY + 0.3f) pos.y = pivotY + 0.3f;
            pos = ProtegerSolo(focoAPe, pos);

            // vindo da moto (ou da primeira pessoa): desliza até o ombro em vez de cortar
            if (entrou)
            {
                entradaPos = transform.position - pos;
                entradaRot = Quaternion.Inverse(q) * transform.rotation;
                entradaAPe = entradaPos.sqrMagnitude < 100f ? 0f : 1f;
            }
            if (entradaAPe < 1f)
            {
                entradaAPe = Mathf.Min(1f, entradaAPe + dt / 0.6f);
                float resta = 1f - Mathf.SmoothStep(0f, 1f, entradaAPe);
                pos += entradaPos * resta;
                q *= Quaternion.Slerp(Quaternion.identity, entradaRot, resta);
            }
            transform.SetPositionAndRotation(pos, q);
            vel = Vector3.zero;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 60f + FovOffset, 1f - Mathf.Exp(-3f * dt));
        }

        Vector3 lastWalker;

        /// <summary>No PC: esconde e trava o cursor durante o jogo; libera quando há menu/mapa/pausa aberto.
        /// No celular não mexe. Alt+Tab: o Unity libera sozinho ao perder o foco; ao voltar, trava de novo.</summary>
        void UpdateCursorLock()
        {
            bool ui=Hud.UiBloqueia;
            if(ui!=uiAnterior){uiAnterior=ui;ReiniciarEntrada();}
            if (Application.isMobilePlatform || Mouse.current == null) return;
            bool livre = ui||!janelaComFoco;
            var alvo = livre ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != alvo){ReiniciarEntrada();Cursor.lockState = alvo;}
            if (Cursor.visible != livre) Cursor.visible = livre;
        }

        void OnApplicationFocus(bool focus)
        {
            janelaComFoco=focus;ReiniciarEntrada();
            if (!focus || Application.isMobilePlatform || Mouse.current == null) return;
            if (!Hud.UiBloqueia) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void ReiniciarEntrada(){pendYaw=pendPitch=0f;lastPinch=-1f;mouseOnUI=false;ignorarEntrada=2;}

        static Vector2 DeltaSeguro(Vector2 delta,float escala)
        {
            // Um salto de coordenadas ao prender o cursor não representa um arraste do jogador.
            float limite=Mathf.Max(500f,Screen.height*.75f);
            if(!float.IsFinite(delta.x)||!float.IsFinite(delta.y)||Mathf.Abs(delta.x)>limite||Mathf.Abs(delta.y)>limite)return Vector2.zero;
            delta*=escala;
            return new Vector2(Mathf.Clamp(delta.x,-18f,18f),Mathf.Clamp(delta.y,-10f,10f));
        }

        void ReadOrbitInput(float dt, float minPitch, float maxPitch)
        {
            // Corrige também uma órbita antiga já presa no alto, sem exigir respawn.
            orbitPitch=float.IsFinite(orbitPitch)?Mathf.Clamp(orbitPitch,minPitch,maxPitch):0f;
            zoom=float.IsFinite(zoom)?Mathf.Clamp(zoom,.5f,1.65f):1f;
            if(!janelaComFoco||Hud.UiBloqueia){pendYaw=pendPitch=0f;lastPinch=-1f;return;}
            if(ignorarEntrada>0){ignorarEntrada--;pendYaw=pendPitch=0f;lastPinch=-1f;return;}
            Vector2 delta = Vector2.zero;
            bool dragging = false;

            var mouse = Mouse.current;
            bool pcTravado = !Application.isMobilePlatform && Cursor.lockState == CursorLockMode.Locked && !Hud.UiBloqueia;
            if (mouse != null && !Hud.UiBloqueia)
            {
                if (pcTravado)
                {
                    // PC jogando: cursor preso, olha com o mouse SEM segurar botão (mouse-look livre)
                    delta += DeltaSeguro(mouse.delta.ReadValue(),.15f*Mathf.Clamp(MouseSensibilidade,.1f,3f));
                    if (delta.sqrMagnitude > 1e-6f) dragging = true;
                }
                else
                {
                    // cursor livre: gira só arrastando com o botão, e não enquanto clica num botão da tela
                    if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) mouseOnUI = OverUI();
                    if ((mouse.leftButton.isPressed || mouse.rightButton.isPressed) && !mouseOnUI)
                    {
                        delta += DeltaSeguro(mouse.delta.ReadValue(),.15f*Mathf.Clamp(MouseSensibilidade,.1f,3f));
                        dragging = true;
                    }
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (!FirstPerson && Mathf.Abs(scroll) > 0.01f && (pcTravado || !OverUI())) zoom = Mathf.Clamp(zoom - Mathf.Sign(scroll) * 0.1f, 0.5f, 1.65f);
            }

            var ts = Touchscreen.current;
            if (ts != null)
            {
                // mesma sensação em qualquer tela: arrastar a altura inteira da tela gira ~160 graus
                float touchScale = 160f / Mathf.Max(400f, Screen.height) * ToqueSensibilidade;
                int active = 0;
                Vector2 p0 = Vector2.zero, p1 = Vector2.zero,arraste=Vector2.zero;
                foreach (var t in ts.touches)
                {
                    if (!t.isInProgress) continue;
                    // botões ficam na parte de baixo; a parte de cima da tela gira a câmera
                    if (t.startPosition.ReadValue().y < Screen.height * 0.45f) continue;
                    if (OverUI(t.touchId.ReadValue())) continue;
                    if (active == 0) { p0 = t.position.ReadValue();arraste=t.delta.ReadValue(); }
                    else if (active == 1) p1 = t.position.ReadValue();
                    active++;
                    dragging = true;
                }
                if (active >= 2 && !FirstPerson)
                {
                    float d = Vector2.Distance(p0, p1);
                    if (lastPinch > 0f) zoom = Mathf.Clamp(zoom - (d - lastPinch) * (2.4f / Mathf.Max(400f, Screen.height)), 0.5f, 1.65f);
                    lastPinch = d;
                }
                else {if(active==1&&lastPinch<0f)delta+=DeltaSeguro(arraste,touchScale);lastPinch=-1f;}
            }

            if (dragging)
            {
                pendYaw += delta.x;
                pendPitch -= InverterY ? -delta.y : delta.y;
                idleTimer = 0f;
            }
            else idleTimer += dt;

            // Integra uma vez por quadro, sem mola nem retorno automático na moto.
            orbitYaw+=pendYaw;orbitPitch=Mathf.Clamp(orbitPitch+pendPitch,minPitch,maxPitch);pendYaw=pendPitch=0f;

            // O enquadramento escolhido permanece até outro comando explícito do jogador.
        }
    }
}
