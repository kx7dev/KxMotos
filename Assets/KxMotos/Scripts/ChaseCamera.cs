using UnityEngine;
using UnityEngine.InputSystem;

namespace KxMotos
{
    /// <summary>
    /// Câmera do jogo, no estilo dos jogos de moto:
    ///  - perseguição: atrasa um pouco a rotação nas curvas, inclina o horizonte junto com a moto,
    ///    afasta ao acelerar e aproxima ao frear (força G), sobe no grau e treme suave em alta velocidade;
    ///  - primeira pessoa: nos olhos do piloto (a cabeça some para não tapar a visão), com o guidão e
    ///    o painel à frente; a cabeça compensa metade da inclinação, como um piloto de verdade;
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
            orbitYaw = orbitPitch = 0f;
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
        float camYaw, camYawVel, accelS, lastFwd, rollS;
        bool chaseReady;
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

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        public void Snap()
        {
            if (moto == null) return;
            vel = Vector3.zero;
            orbitYaw = orbitPitch = 0f;
            Vector3 f = Vector3.ProjectOnPlane(moto.transform.forward, Vector3.up).normalized;
            camYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; camYawVel = 0f;
            lastFwd = moto.ForwardSpeed; accelS = 0f; chaseReady = true; fpReady = false;
            transform.position = moto.transform.position - f * 3.6f * zoom + Vector3.up * 1.3f;
            transform.rotation = Quaternion.LookRotation(moto.transform.position + Vector3.up * 0.9f + f * 4f - transform.position);
        }

        // ------------------------------------------------------------------ quadro
        void LateUpdate()
        {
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
                if (fp) FirstPersonWalk(dt, head); else { ShowHead(); WalkerCamera(dt); }
                return;
            }
            wasWalking = false;
            if (fp) FirstPersonBike(dt, head);
            else { ShowHead(); BikeChase(dt); }
        }

        // ------------------------------------------------------------------ perseguição (moto)
        void BikeChase(float dt)
        {
            ReadOrbitInput(dt, -10f, 60f);
            cam.nearClipPlane = 0.1f;

            float spd = moto.SpeedKmh;
            Transform t = moto.transform;
            Vector3 f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = transform.forward;
            f.Normalize();
            float bikeYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (!chaseReady) { camYaw = bikeYaw; camYawVel = 0f; lastFwd = moto.ForwardSpeed; chaseReady = true; }

            // atraso de rotação: nas curvas a câmera "abre" um pouco e mostra a moto de lado, como nos jogos
            float lag = Mathf.Lerp(0.24f, 0.13f, Mathf.Clamp01(spd / 150f));
            camYaw = Mathf.SmoothDampAngle(camYaw, bikeYaw, ref camYawVel, lag, Mathf.Infinity, dt);

            // força G: acelerando a câmera fica para trás, freando ela chega perto
            float fs = moto.ForwardSpeed;
            float acc = (fs - lastFwd) / dt; lastFwd = fs;
            accelS = Mathf.Lerp(accelS, Mathf.Clamp(acc, -14f, 10f), 1f - Mathf.Exp(-2.5f * dt));

            float wheelie = Mathf.Max(0f, moto.Wheelie);
            float wUp = Mathf.Sin(wheelie * Mathf.Deg2Rad);
            float dist = (3.3f + Mathf.Clamp01(spd / 200f) * 0.8f + accelS * 0.03f + wUp * 0.6f) * zoom;
            float height = 0.32f + 0.95f * Mathf.Pow(zoom, 0.8f) + wUp * 0.35f;
            Vector3 focus = t.position + Vector3.up * (0.95f + wUp * 0.55f);

            Quaternion q = Quaternion.Euler(orbitPitch, camYaw + orbitYaw, 0f);
            Vector3 desired = focus - q * Vector3.forward * dist + Vector3.up * (height - 0.95f);
            desired = AvoidWalls(focus, desired);
            if (desired.y < t.position.y + 0.3f) desired.y = t.position.y + 0.3f;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref vel, 0.045f);

            bool orbiting = Mathf.Abs(orbitYaw) > 3f || Mathf.Abs(orbitPitch) > 3f;
            Vector3 camF = Quaternion.Euler(0f, camYaw, 0f) * Vector3.forward;
            Vector3 look = orbiting ? focus : focus + camF * 4.5f - Vector3.up * 0.25f;
            // horizonte inclina junto com a moto (um terço da inclinação)
            rollS = Mathf.Lerp(rollS, orbiting ? 0f : -moto.Lean * 0.3f, 1f - Mathf.Exp(-8f * dt));
            Quaternion rot = Quaternion.LookRotation(look - transform.position, Vector3.up) * Quaternion.Euler(0f, 0f, rollS);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-14f * dt));

            float fov = 60f + FovOffset + Mathf.Clamp01(spd / 220f) * 16f + Mathf.Clamp(accelS, 0f, 8f) * 0.35f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, dt * 3f);

            ApplyShake(dt, Mathf.Clamp01((spd - 90f) / 150f) * 0.014f);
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

            // olhos um pouco à frente e acima da base da cabeça; suavizado no espaço da moto
            Vector3 eye = head.position + lp.up * 0.09f + lp.forward * 0.11f;
            Vector3 local = lp.InverseTransformPoint(eye);
            fpLocal = fpReady ? Vector3.Lerp(fpLocal, local, 1f - Mathf.Exp(-12f * dt)) : local;
            fpReady = true;
            HideHead(head);

            float spd = moto.SpeedKmh;
            Vector3 f = lp.forward;
            Quaternion full = Quaternion.LookRotation(f, lp.up);
            Quaternion level = Quaternion.LookRotation(f, Vector3.up);
            Quaternion bike = Quaternion.Slerp(level, full, 0.5f);   // o piloto compensa metade da inclinação com o pescoço
            Quaternion target = bike * Quaternion.Euler(orbitPitch + 7f, orbitYaw, 0f);

            transform.position = lp.TransformPoint(fpLocal);
            transform.rotation = !wasFp ? target : Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-22f * dt));
            wasFp = true;
            vel = Vector3.zero;

            float fov = 72f + FovOffset + Mathf.Clamp01(spd / 220f) * 12f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, dt * 3f);

            // vibração do motor e da pista
            float buzz = 0.0012f + Mathf.Clamp01(moto.Rpm / MotoController.Redline) * 0.0018f + Mathf.Clamp01(spd / 200f) * 0.004f;
            ApplyShake(dt, buzz, 0.5f);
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

        void ReadOrbitInput(float dt, float minPitch, float maxPitch)
        {
            Vector2 delta = Vector2.zero;
            bool dragging = false;

            var mouse = Mouse.current;
            if (mouse != null)
            {
                // clicou num botão da tela: não gira a câmera enquanto segura
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) mouseOnUI = OverUI();
                if ((mouse.leftButton.isPressed || mouse.rightButton.isPressed) && !mouseOnUI)
                {
                    delta += mouse.delta.ReadValue() * 0.25f;
                    dragging = true;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (!FirstPerson && Mathf.Abs(scroll) > 0.01f) zoom = Mathf.Clamp(zoom - Mathf.Sign(scroll) * 0.1f, 0.5f, 2.5f);
            }

            var ts = Touchscreen.current;
            if (ts != null)
            {
                int active = 0;
                Vector2 p0 = Vector2.zero, p1 = Vector2.zero;
                foreach (var t in ts.touches)
                {
                    if (!t.isInProgress) continue;
                    // botões ficam na parte de baixo; a parte de cima da tela gira a câmera
                    if (t.startPosition.ReadValue().y < Screen.height * 0.45f) continue;
                    if (OverUI(t.touchId.ReadValue())) continue;
                    if (active == 0) { p0 = t.position.ReadValue(); delta += t.delta.ReadValue() * 0.2f; }
                    else if (active == 1) p1 = t.position.ReadValue();
                    active++;
                    dragging = true;
                }
                if (active >= 2 && !FirstPerson)
                {
                    float d = Vector2.Distance(p0, p1);
                    if (lastPinch > 0f) zoom = Mathf.Clamp(zoom - (d - lastPinch) * 0.004f, 0.5f, 2.5f);
                    lastPinch = d;
                }
                else lastPinch = -1f;
            }

            if (dragging)
            {
                orbitYaw += delta.x;
                orbitPitch = Mathf.Clamp(orbitPitch - delta.y, minPitch, maxPitch);
                idleTimer = 0f;
            }
            else
            {
                idleTimer += dt;
                // depois de 1,5 s sem mexer (ou andando rápido), volta a olhar para a frente da moto
                if (walker == null && (idleTimer > 1.5f || moto.SpeedKmh > 30f))
                {
                    orbitYaw = Mathf.LerpAngle(orbitYaw, 0f, dt * 2.5f);
                    orbitPitch = Mathf.Lerp(orbitPitch, 0f, dt * 2.5f);
                }
            }
        }
    }
}
