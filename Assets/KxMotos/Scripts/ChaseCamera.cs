using UnityEngine;
using UnityEngine.InputSystem;

namespace KxMotos
{
    /// <summary>
    /// Câmera do jogo, estável (sem balanço):
    ///  - perseguição: presa atrás da moto, horizonte sempre reto, distância fixa; a altura é filtrada para
    ///    buraco, meio-fio e grau não sacudirem a imagem; só treme em batida forte (queda);
    ///  - primeira pessoa: olhos do piloto fixos na moto (a animação da cabeça não mexe a câmera), com o
    ///    guidão e o painel à frente; o horizonte quase não inclina nas curvas;
    ///  - a pé: terceira pessoa atrás do ombro, ou primeira pessoa.
    /// Arraste com o mouse (ou o dedo na parte de cima da tela) para olhar em volta; roda do mouse
    /// (ou pinça) para zoom. Tecla V (ou o botão de câmera do HUD) troca a câmera.
    /// </summary>
    [DefaultExecutionOrder(200)]   // depois da moto e da pose do piloto: sem tremedeira de um quadro
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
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

        public bool FirstPerson => view == ViewFirst;

        /// <summary>Botão de câmera do painel / tecla V: perseguição, longe, perto e primeira pessoa.</summary>
        public string CycleView()
        {
            view = (view + 1) % viewName.Length;
            zoom = viewZoom[view];
            orbitYaw = orbitPitch = pendYaw = pendPitch = 0f;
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
        float shake;

        float orbitYaw, orbitPitch, zoom = 1f, idleTimer;
        float lastPinch = -1f;

        // perseguição
        float camYaw, camYawVel, pivotY, pivotYVel, camDist = -1f, zoomS = 1f;
        bool chaseReady;
        // arraste do dedo/mouse ainda não aplicado (entra suave, sem tremer)
        float pendYaw, pendPitch;
        // primeira pessoa
        Vector3 fpLocal;
        bool fpReady;
        Transform hiddenHead;
        Vector3 hiddenHeadScale = Vector3.one;
        // tremor suave (ruído contínuo, não pulos aleatórios)
        float noiseT, buzzT;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1500f;
        }

        void OnDisable() => ShowHead();

        /// <summary>Tremor de impacto. Só batidas fortes (queda) tremem; estouro do escape e pouso do grau não.</summary>
        public void Shake(float amount)
        {
            if (amount < 0.2f) return;
            shake = Mathf.Max(shake, amount * 0.6f);
        }

        public void Snap()
        {
            if (moto == null) return;
            vel = Vector3.zero;
            orbitYaw = orbitPitch = pendYaw = pendPitch = 0f;
            Vector3 f = Vector3.ProjectOnPlane(moto.transform.forward, Vector3.up).normalized;
            camYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; camYawVel = 0f;
            pivotY = moto.transform.position.y; pivotYVel = 0f; camDist = -1f; zoomS = zoom;
            chaseReady = true; fpReady = false;
            transform.position = moto.transform.position - f * 3.6f * zoom + Vector3.up * 1.3f;
            transform.rotation = Quaternion.LookRotation(moto.transform.position + Vector3.up * 0.9f + f * 4f - transform.position);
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
            ReadOrbitInput(dt, -10f, 60f);
            cam.nearClipPlane = 0.1f;
            zoomS = Mathf.Lerp(zoomS, zoom, 1f - Mathf.Exp(-8f * dt));   // zoom de pinça/roda entra suave

            float spd = moto.SpeedKmh;
            Transform t = moto.transform;
            Vector3 f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = transform.forward;
            f.Normalize();
            float bikeYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (!chaseReady)
            {
                camYaw = bikeYaw; camYawVel = 0f;
                pivotY = t.position.y; pivotYVel = 0f; camDist = -1f;
                chaseReady = true;
            }

            // segue a direção da moto de perto (sem "abrir" nas curvas); caída, a moto rola e a câmera não gira junto
            if (!moto.Crashed) camYaw = Mathf.SmoothDampAngle(camYaw, bikeYaw, ref camYawVel, 0.12f, Mathf.Infinity, dt);
            else camYawVel = 0f;
            // altura filtrada: buraco, meio-fio, suspensão e grau não sacodem a imagem
            pivotY = Mathf.SmoothDamp(pivotY, t.position.y, ref pivotYVel, 0.2f, Mathf.Infinity, dt);
            Vector3 focus = new Vector3(t.position.x, pivotY + 0.95f, t.position.z);

            // distância e altura fixas (não mudam com velocidade, freada ou grau)
            float dist = 3.6f * zoomS;
            float height = 0.32f + 0.95f * Mathf.Pow(zoomS, 0.8f);
            Quaternion q = Quaternion.Euler(orbitPitch, camYaw + orbitYaw, 0f);
            Vector3 desired = focus - q * Vector3.forward * dist + Vector3.up * (height - 0.95f);

            // parede atrás: aproxima rápido e volta devagar (sem pulos)
            Vector3 arm = desired - focus;
            float full = arm.magnitude;
            float want = (AvoidWalls(focus, desired) - focus).magnitude;
            if (camDist < 0f) camDist = want;
            camDist = Mathf.Lerp(camDist, want, 1f - Mathf.Exp((want < camDist ? -25f : -4f) * dt));
            Vector3 pos = full > 1e-4f ? focus + arm / full * camDist : desired;
            if (pos.y < t.position.y + 0.3f) pos.y = t.position.y + 0.3f;

            // olha um pouco à frente da moto; arrastando, passa a olhar para a moto (transição contínua)
            float orbitAmt = Mathf.Clamp01((Mathf.Abs(orbitYaw) + Mathf.Abs(orbitPitch)) / 25f);
            Vector3 camF = Quaternion.Euler(0f, camYaw, 0f) * Vector3.forward;
            Vector3 look = focus + (camF * 4.5f - Vector3.up * 0.25f) * (1f - orbitAmt);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);   // horizonte sempre reto
            vel = Vector3.zero;

            // um pouco mais de campo de visão em alta velocidade, mudando devagar
            float fov = 60f + FovOffset + Mathf.Clamp01(spd / 220f) * 8f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-1.5f * dt));

            ApplyShake(dt, 0f);
        }

        // não deixa a câmera atravessar prédios e muros (ignora a própria moto e o piloto)
        Vector3 AvoidWalls(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return to;
            var hits = Physics.SphereCastAll(from, 0.18f, d / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = len;
            Transform riderT = Rider.Instance != null ? Rider.Instance.transform : null;
            foreach (var h in hits)
            {
                if (h.distance <= 0f) continue;
                Transform ht = h.collider.transform;
                if (ht.IsChildOf(moto.transform) || (riderT != null && ht.IsChildOf(riderT)) || (walker != null && ht.IsChildOf(walker))) continue;
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;   // objetos soltos
                best = Mathf.Min(best, h.distance);
            }
            return best < len ? from + d / len * Mathf.Max(0.4f, best - 0.1f) : to;
        }

        // ------------------------------------------------------------------ primeira pessoa (moto)
        void FirstPersonBike(float dt, Transform head)
        {
            ReadOrbitInput(dt, -35f, 45f);
            cam.nearClipPlane = 0.03f;
            Transform lp = moto.leanPivot != null ? moto.leanPivot : moto.transform;

            // olhos um pouco à frente e acima da cabeça; o ponto é fixado na moto ao entrar
            // (a animação da cabeça não balança a câmera)
            if (!fpReady)
            {
                Vector3 eye = head.position + lp.up * 0.09f + lp.forward * 0.11f;
                fpLocal = lp.InverseTransformPoint(eye);
                fpReady = true;
            }
            HideHead(head);

            float spd = moto.SpeedKmh;
            Vector3 f = lp.forward;
            Quaternion full = Quaternion.LookRotation(f, lp.up);
            Quaternion level = Quaternion.LookRotation(f, Vector3.up);
            Quaternion bike = Quaternion.Slerp(level, full, 0.15f);   // o piloto deixa a cabeça quase reta nas curvas
            Quaternion target = bike * Quaternion.Euler(orbitPitch + 7f, orbitYaw, 0f);

            transform.position = lp.TransformPoint(fpLocal);
            transform.rotation = !wasFp ? target : Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-22f * dt));
            wasFp = true;
            vel = Vector3.zero;

            float fov = 72f + FovOffset + Mathf.Clamp01(spd / 220f) * 12f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, dt * 3f);

            ApplyShake(dt, 0f, 0.5f);   // sem vibração contínua; só em batida forte
        }
        bool wasFp;

        // ------------------------------------------------------------------ primeira pessoa (a pé)
        void FirstPersonWalk(float dt, Transform head)
        {
            if (!wasWalking)
            {
                wasWalking = true;
                Vector3 cf = transform.forward; cf.y = 0f;
                walkCamYaw = cf.sqrMagnitude > 1e-4f ? Mathf.Atan2(cf.x, cf.z) * Mathf.Rad2Deg : walker.eulerAngles.y;
                orbitYaw = 0f; orbitPitch = 0f;
                lastWalker = walker.position;
            }
            float before = orbitYaw;
            ReadOrbitInput(dt, -60f, 70f);
            walkCamYaw += orbitYaw - before;
            orbitYaw = before;
            lastWalker = walker.position;

            cam.nearClipPlane = 0.03f;
            HideHead(head);
            Vector3 fwd = Quaternion.Euler(0f, walkCamYaw, 0f) * Vector3.forward;
            transform.position = head.position + Vector3.up * 0.09f + fwd * 0.12f;
            transform.rotation = Quaternion.Euler(orbitPitch, walkCamYaw, 0f);
            vel = Vector3.zero;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 70f + FovOffset, dt * 3f);
            ApplyShake(dt, 0f);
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
            wasFp = false;
            if (hiddenHead != null) hiddenHead.localScale = hiddenHeadScale;
            hiddenHead = null;
        }

        void ApplyShake(float dt, float continuous, float impulseScale = 1f)
        {
            noiseT += dt * 22f;
            buzzT += dt * 55f;
            float s = shake * impulseScale;
            if (s > 0f)
                transform.position += new Vector3(Mathf.PerlinNoise(noiseT, 0.37f) - 0.5f, Mathf.PerlinNoise(2.1f, noiseT) - 0.5f, Mathf.PerlinNoise(noiseT, 7.3f) - 0.5f) * 2f * s;
            if (continuous > 0f)
                transform.position += (transform.up * (Mathf.PerlinNoise(buzzT, 3.3f) - 0.5f) + transform.right * (Mathf.PerlinNoise(5.9f, buzzT) - 0.5f) * 0.6f) * 2f * continuous;
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.5f);
        }

        // ------------------------------------------------------------------ terceira pessoa a pé
        // câmera livre atrás do ombro; volta devagar para trás do personagem quando ele anda
        void WalkerCamera(float dt)
        {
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
            ReadOrbitInput(dt, -30f, 60f);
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

            Vector3 focus = walker.position + Vector3.up * 1.5f;
            Quaternion q = Quaternion.Euler(orbitPitch, walkCamYaw, 0f);
            float dist = 3.0f * zoom;
            Vector3 desired = focus - q * Vector3.forward * dist + q * Vector3.right * 0.35f;
            if (Physics.Linecast(focus, desired, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                desired = hit.point + (focus - desired).normalized * 0.2f;
            if (desired.y < walker.position.y + 0.3f) desired.y = walker.position.y + 0.3f;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref vel, 0.08f);
            Quaternion rot = Quaternion.LookRotation(focus + q * Vector3.right * 0.35f - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-14f * dt));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 60f + FovOffset, dt * 3f);
            ApplyShake(dt, 0f);
        }

        Vector3 lastWalker;

        /// <summary>No PC: esconde e trava o cursor durante o jogo; libera quando há menu/mapa/pausa aberto.
        /// No celular não mexe. Alt+Tab: o Unity libera sozinho ao perder o foco; ao voltar, trava de novo.</summary>
        void UpdateCursorLock()
        {
            if (Application.isMobilePlatform || Mouse.current == null) return;
            bool livre = Hud.UiBloqueia;
            var alvo = livre ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != alvo) Cursor.lockState = alvo;
            if (Cursor.visible != livre) Cursor.visible = livre;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus || Application.isMobilePlatform || Mouse.current == null) return;
            if (!Hud.UiBloqueia) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void ReadOrbitInput(float dt, float minPitch, float maxPitch)
        {
            Vector2 delta = Vector2.zero;
            bool dragging = false;

            var mouse = Mouse.current;
            bool pcTravado = !Application.isMobilePlatform && Cursor.lockState == CursorLockMode.Locked && !Hud.UiBloqueia;
            if (mouse != null && !Hud.UiBloqueia)
            {
                if (pcTravado)
                {
                    // PC jogando: cursor preso, olha com o mouse SEM segurar botão (mouse-look livre)
                    delta += mouse.delta.ReadValue() * 0.15f * MouseSensibilidade;
                    if (delta.sqrMagnitude > 1e-6f) dragging = true;
                }
                else
                {
                    // cursor livre: gira só arrastando com o botão, e não enquanto clica num botão da tela
                    if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) mouseOnUI = OverUI();
                    if ((mouse.leftButton.isPressed || mouse.rightButton.isPressed) && !mouseOnUI)
                    {
                        delta += mouse.delta.ReadValue() * 0.15f * MouseSensibilidade;
                        dragging = true;
                    }
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (!FirstPerson && Mathf.Abs(scroll) > 0.01f && (pcTravado || !OverUI())) zoom = Mathf.Clamp(zoom - Mathf.Sign(scroll) * 0.1f, 0.5f, 2.5f);   // a roda em cima do mapa grande dá zoom no mapa, não na câmera
            }

            var ts = Touchscreen.current;
            if (ts != null)
            {
                // mesma sensação em qualquer tela: arrastar a altura inteira da tela gira ~160 graus
                float touchScale = 160f / Mathf.Max(400f, Screen.height);
                int active = 0;
                Vector2 p0 = Vector2.zero, p1 = Vector2.zero;
                foreach (var t in ts.touches)
                {
                    if (!t.isInProgress) continue;
                    // botões ficam na parte de baixo; a parte de cima da tela gira a câmera
                    if (t.startPosition.ReadValue().y < Screen.height * 0.45f) continue;
                    if (OverUI(t.touchId.ReadValue())) continue;
                    if (active == 0) { p0 = t.position.ReadValue(); delta += t.delta.ReadValue() * touchScale; }
                    else if (active == 1) p1 = t.position.ReadValue();
                    active++;
                    dragging = true;
                }
                if (active >= 2 && !FirstPerson)
                {
                    float d = Vector2.Distance(p0, p1);
                    if (lastPinch > 0f) zoom = Mathf.Clamp(zoom - (d - lastPinch) * (2.4f / Mathf.Max(400f, Screen.height)), 0.5f, 2.5f);
                    lastPinch = d;
                }
                else lastPinch = -1f;
            }

            if (dragging)
            {
                pendYaw += delta.x;
                pendPitch -= delta.y;
                idleTimer = 0f;
            }
            else idleTimer += dt;

            // o arraste entra suave (tira o tremido do dedo), sem perder nada do movimento
            float k = 1f - Mathf.Exp(-18f * dt);
            float dYaw = pendYaw * k, dPitch = pendPitch * k;
            pendYaw -= dYaw; pendPitch -= dPitch;
            orbitYaw += dYaw;
            orbitPitch = Mathf.Clamp(orbitPitch + dPitch, minPitch, maxPitch);
            if ((orbitPitch <= minPitch && pendPitch < 0f) || (orbitPitch >= maxPitch && pendPitch > 0f)) pendPitch = 0f;

            // na moto: sem mexer por 1,2 s, volta devagar para trás dela
            if (!dragging && walker == null && idleTimer > 1.2f)
            {
                float r = 1f - Mathf.Exp(-2f * dt);
                orbitYaw = Mathf.LerpAngle(orbitYaw, 0f, r);
                orbitPitch = Mathf.Lerp(orbitPitch, 0f, r);
                pendYaw = pendPitch = 0f;
            }
        }
    }
}
