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
        Vector3 fpLocal;
        bool fpReady;
        Transform hiddenHead;
        Vector3 hiddenHeadScale = Vector3.one;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1500f;
        }

        void OnEnable() => RenderPipelineManager.endContextRendering += AposDesenhar;
        void OnDisable() { RenderPipelineManager.endContextRendering -= AposDesenhar; ShowHead(); }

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
            if (moto == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;   // pausado

            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame) CycleView();

            var rider = Rider.Instance;
            Transform head = rider != null ? rider.Head : null;
            bool fp = FirstPerson && head != null && !moto.Crashed;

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
        // Câmera "no peito": fica no alto do peito, na altura das clavículas, logo à FRENTE da gola da jaqueta
        // (no lugar do queixo; a cabeça continua escondida). Assim o corpo fica todo atrás da câmera e aparecem o
        // tanque, o painel, os braços e as mãos no guidão. O ponto é medido na malha do piloto de cada moto e
        // anda junto com o osso do peito (molejo, grau, inclinação), então o tronco não "entra" na imagem.
        // Por dentro da jaqueta ou mais baixo a câmera fica cercada pela gola e pelas mangas (testado).
        const float FpFrentePeito = .03f;    // quanto a câmera fica à frente da gola/peito (m)
        const float FpInclinacao = 24f;      // olhar para baixo, para pegar tanque e painel (graus)
        const float FpSegueGrau = .6f;       // parte da empinada/descida da moto que a visão acompanha
        const float FpOlharCorpoMax = 36f;   // no grau alto, o máximo que a visão desce em relação à moto (não olha para o próprio corpo)
        Vector3 fpOsso;                      // ponto da câmera no referencial do osso do peito
        Transform fpPeito;
        MotoController fpMoto;
        Vector3 fpSuave;bool fpSuaveOk;
        Mesh fpMalha;
        readonly System.Collections.Generic.List<Vector3> fpVerts = new System.Collections.Generic.List<Vector3>();

        // Mede o tronco do piloto (malha deformada no quadro atual) e devolve o ponto da câmera no referencial do
        // pivô de inclinação da moto: no alto do peito, na altura da base do pescoço (clavículas), FpFrentePeito
        // à frente do corpo.
        // Os vértices da cabeça não entram (a cabeça escondida vira um ponto e puxaria a medida para frente).
        // Se a malha não der uma medida confiável, usa o próprio osso (avançado 6 cm).
        bool MedirPeito(Transform lp, Transform head, out Vector3 local, out Transform peito)
        {
            // osso do peito: o primeiro ancestral da cabeça que é coluna/peito (os rigs têm 1 a 3 ossos de pescoço)
            peito = null; Transform basePescoco = head;
            for (Transform t = head.parent; t != null; basePescoco = t, t = t.parent)
            {
                string nome = t.name.ToLowerInvariant();
                if (nome.Contains("spine") || nome.Contains("chest") || nome.Contains("peito")) { peito = t; break; }
            }
            if (peito == null) { peito = head.parent != null && head.parent.parent != null ? head.parent.parent : head.parent; basePescoco = head; }
            local = Vector3.zero;
            if (peito == null) return false;
            Vector3 p = lp.InverseTransformPoint(peito.position), n = lp.InverseTransformPoint(basePescoco.position);
            float yc = n.y + .01f, xc = p.x;
            float frente = float.MinValue, costas = float.MaxValue; int pontos = 0;
            var rider = Rider.Instance;
            if (rider != null)
                foreach (var smr in rider.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
                    // ossos ignorados: a cabeça e tudo abaixo dela (cabelo, capacete, olhos)
                    var ossos = smr.bones;
                    var fora = new bool[ossos.Length];
                    for (int i = 0; i < ossos.Length; i++)
                        fora[i] = ossos[i] != null && ossos[i].IsChildOf(head);
                    var pesos = smr.sharedMesh.boneWeights;
                    if (fpMalha == null) fpMalha = new Mesh { name = "KxPeitoMedida" };
                    smr.BakeMesh(fpMalha, true);
                    fpMalha.GetVertices(fpVerts);
                    var m = smr.transform.localToWorldMatrix;
                    for (int i = 0; i < fpVerts.Count; i++)
                    {
                        if (i < pesos.Length) { int b = pesos[i].boneIndex0; if (b >= 0 && b < fora.Length && fora[b]) continue; }
                        Vector3 q = lp.InverseTransformPoint(m.MultiplyPoint3x4(fpVerts[i]));
                        if (Mathf.Abs(q.x - xc) > .07f || Mathf.Abs(q.y - yc) > .05f) continue;
                        frente = Mathf.Max(frente, q.z); costas = Mathf.Min(costas, q.z); pontos++;
                    }
                }
            float fundo = frente - costas;
            if (pontos >= 6 && fundo > .1f && fundo < .7f)
                local = new Vector3(xc, yc, frente + FpFrentePeito);
            else
                local = new Vector3(xc, yc, Mathf.Max(p.z, n.z) + .06f);
            return true;
        }

        void FirstPersonBike(float dt, Transform head)
        {
            ReadOrbitInput(dt, -35f, 45f);
            cam.nearClipPlane = 0.03f;
            Transform lp = moto.leanPivot != null ? moto.leanPivot : moto.transform;

            // mede o peito ao entrar (e ao trocar de moto); depois o ponto anda junto com o osso do peito
            if (!fpReady || fpMoto != moto || fpPeito == null)
            {
                fpPeito = null;
                if (MedirPeito(lp, head, out var ponto, out var osso)) { fpPeito = osso; fpOsso = osso.InverseTransformPoint(lp.TransformPoint(ponto)); }
                fpLocal = fpPeito != null ? ponto : moto.riderHip + new Vector3(0f, .45f, .22f);
                fpMoto = moto; fpSuaveOk = false;
                fpReady = true;
            }
            // some a partir da base do pescoço: só a cabeça encolhida deixava a pele do pescoço esticada até
            // ela, cruzando a frente da câmera no grau alto
            HideHead(BaseDoPescoco(head));

            // ponto no referencial da moto: segue o peito (molejo, grau, inclinação) com um filtro curto contra tremor
            Vector3 alvo = fpPeito != null ? lp.InverseTransformPoint(fpPeito.TransformPoint(fpOsso)) : fpLocal;
            fpSuave = fpSuaveOk ? Vector3.Lerp(fpSuave, alvo, 1f - Mathf.Exp(-dt / .08f)) : alvo;
            fpSuaveOk = true;
            Vector3 olhos = lp.TransformPoint(fpSuave);

            // visão: rumo da moto, horizonte reto, olhando um pouco para baixo; acompanha parte do grau
            AcompanharRumo(moto.transform.eulerAngles.y);
            Vector3 fw = lp.forward;
            float empinada = Mathf.Asin(Mathf.Clamp(fw.y, -1f, 1f)) * Mathf.Rad2Deg;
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
        // câmera livre atrás do ombro; volta devagar para trás do personagem quando ele anda
        void WalkerCamera(float dt)
        {
            AlturaDaRua(dt);
            cam.nearClipPlane = 0.1f;
            if (!wasWalking)
            {
                wasWalking = true;
                Vector3 cf = transform.forward; cf.y = 0f;
                walkCamYaw = cf.sqrMagnitude > 1e-4f ? Mathf.Atan2(cf.x, cf.z) * Mathf.Rad2Deg : walker.eulerAngles.y;
                orbitYaw = 0f;
                orbitPitch = 8f;
                lastWalker = walker.position;
            }
            float before = orbitYaw;
            ReadOrbitInput(dt, -6f, 8f);
            walkCamYaw += orbitYaw - before;   // arrastar gira a câmera de verdade (não volta sozinha)
            orbitYaw = before;
            Vector3 wv = walker.position - lastWalker;
            lastWalker = walker.position;
            wv.y = 0f;
            float spd = wv.magnitude / Mathf.Max(dt, 1e-4f);
            // como nos jogos atuais: andando ou correndo, a câmera vai aos poucos para trás do personagem
            // (para os lados ela gira junto); só vindo na direção da câmera (de frente) ela fica parada
            float off = Mathf.Abs(Mathf.DeltaAngle(walkCamYaw, walker.eulerAngles.y));
            if (idleTimer > 0.6f && spd > 0.5f && off < 140f)
            {
                float rate = Mathf.Lerp(40f, 150f, Mathf.Clamp01(spd / 4f)) * Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(30f, 110f, off));
                walkCamYaw = Mathf.MoveTowardsAngle(walkCamYaw, walker.eulerAngles.y, rate * dt);
            }

            Vector3 focus = new Vector3(walker.position.x,Mathf.Max(walker.position.y,pivotY)+1.5f,walker.position.z);
            Quaternion q = Quaternion.Euler(orbitPitch, walkCamYaw, 0f);
            float dist = 3.0f * zoom;
            Vector3 desired = focus - q * Vector3.forward * dist + q * Vector3.right * 0.35f;
            if (Physics.Linecast(focus, desired, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                desired = hit.point + (focus - desired).normalized * 0.2f;
            if (desired.y < pivotY + 0.3f) desired.y = pivotY + 0.3f;
            transform.position = ProtegerSolo(focus,Vector3.SmoothDamp(transform.position, desired, ref vel, 0.08f));
            Quaternion rot = Quaternion.LookRotation(focus + q * Vector3.right * 0.35f - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-14f * dt));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 60f + FovOffset, dt * 3f);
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
                float touchScale = 160f / Mathf.Max(400f, Screen.height);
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
                pendPitch -= delta.y;
                idleTimer = 0f;
            }
            else idleTimer += dt;

            // Integra uma vez por quadro, sem mola nem retorno automático na moto.
            orbitYaw+=pendYaw;orbitPitch=Mathf.Clamp(orbitPitch+pendPitch,minPitch,maxPitch);pendYaw=pendPitch=0f;

            // O enquadramento escolhido permanece até outro comando explícito do jogador.
        }
    }
}
