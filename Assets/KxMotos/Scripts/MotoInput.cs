using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace KxMotos
{
    /// <summary>
    /// Em que tipo de aparelho o jogo está rodando. Decide o jeito de jogar e o HUD:
    ///  - toque (iPhone/iPad): joystick, pedais, grau, correr, garupa... na tela;
    ///  - PC (Windows): teclado, mouse e controle; os botões de toque nem são criados.
    /// No editor segue a plataforma escolhida em Build Profiles (iOS = HUD de toque, para testar).
    /// </summary>
    public static class Plataforma
    {
        /// <summary>true = celular/tablet (botões de toque). false = PC (teclado/mouse/controle).</summary>
#if UNITY_EDITOR
        /// <summary>Só no editor (ferramentas de teste): força o HUD de toque (true) ou de PC (false).</summary>
        public static bool? TesteToque;
#endif
        public static bool Toque
        {
            get
            {
#if UNITY_EDITOR
                if (TesteToque.HasValue) return TesteToque.Value;
#endif
#if UNITY_IOS || UNITY_ANDROID
                return true;
#elif UNITY_STANDALONE
                return false;
#else
                return Application.isMobilePlatform;
#endif
            }
        }
    }

    /// <summary>Junta teclado, controle e botões de toque (iPhone). No PC os botões de toque ficam null.</summary>
    public class MotoInput : MonoBehaviour
    {
        public TouchButton left, right, gas, brake, rearBrake, clutch, weight, reset, shiftUp, shiftDown, foot, dismount;
        public TouchButton garupa;       // subir/descer da garupa de um amigo (online)
        public TouchButton drift;        // derrapar com a roda de trás (segurar)
        public TouchButton local;        // abrir a garagem / oficina quando está na porta
        public TouchButton runBtn;       // botão de correr (a pé). No celular: alterna correr/andar
        public TouchButton jumpBtn;      // salto ou transposição, só a pé
        /// <summary>Celular: true = andando devagar. O padrão no celular é correr.</summary>
        public static bool WalkMode;
        /// <summary>Avisa a tela quando o botão troca entre correr (true) e andar (false).</summary>
        public static System.Action<bool> RunModeChanged;
        public VirtualStick stick;       // joystick da tela: a pé anda; na moto vira (x) e joga o corpo (y)
        /// <summary>Multiplica a direção (0,6 a 1,4) — Configurações > Controles. Salvo em PlayerPrefs pelo HUD.</summary>
        public static float SensDirecao = 1f;

        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Steer { get; private set; }
        public float RearBrake { get; private set; }
        /// <summary>1 = embreagem puxada.</summary>
        public float Clutch { get; private set; }
        /// <summary>Piloto joga o corpo: para trás acelerando (grau) ou para frente freando (RL).</summary>
        public bool WeightShift { get; private set; }
        /// <summary>Corpo do piloto: +1 = todo para trás (empinar), -1 = todo para frente.</summary>
        public float Body { get; private set; }
        /// <summary>Pé direito no chão (arrastar o tênis e soltar faísca).</summary>
        public bool FootDown { get; private set; }
        /// <summary>A pé: x = lados, y = frente/trás (relativo à câmera).</summary>
        public Vector2 Move { get; private set; }
        /// <summary>A pé: correr.</summary>
        public bool Run { get; private set; }
        public bool Sprint { get; private set; }
        /// <summary>Derrapar: solta a traseira (roda de trás travada ou girando em falso). Tecla Z / botão DERRAPAR.</summary>
        public bool Drift { get; private set; }

        bool resetReq, upReq, downReq, autoReq, dismountReq, garupaReq, localReq;
        float jumpDeadline = float.NegativeInfinity;
        float touchSprintTime;

        public bool ConsumeReset() { bool r = resetReq; resetReq = false; return r; }
        public bool ConsumeShiftUp() { bool r = upReq; upReq = false; return r; }
        public bool ConsumeShiftDown() { bool r = downReq; downReq = false; return r; }
        public bool ConsumeDismount() { bool r = dismountReq; dismountReq = false; return r; }
        public bool ConsumeToggleAuto() { bool r = autoReq; autoReq = false; return r; }
        /// <summary>Tecla G / seta-baixo do controle / botão: subir ou descer da garupa de um amigo.</summary>
        public bool ConsumeGarupa() { bool r = garupaReq; garupaReq = false; return r; }
        /// <summary>O botão de ação (F) perto da moto de um amigo pede a garupa (o KxOnline faz o resto).</summary>
        public void PedirGarupa() => garupaReq = true;
        /// <summary>Tecla T / seta-direita do controle / botão na tela: abrir a garagem ou a oficina.</summary>
        public bool ConsumeLocal() { bool r = localReq; localReq = false; return r; }

        public bool ConsumeJump()
        {
            bool requested = Time.unscaledTime <= jumpDeadline;
            jumpDeadline = float.NegativeInfinity;
            return requested;
        }

        void Update()
        {
            float t = 0f, b = 0f, s = 0f, rb = 0f, c = 0f;
            bool w = false, footDown = false, run = false, sprint = false, drf = false, jump = false;
            float body = 0f;
            Vector2 mv = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) t = 1f;
                if (kb.upArrowKey.isPressed) body = 1f;      // empinar
                if (kb.downArrowKey.isPressed) body = -1f;   // corpo para frente
                if (kb.sKey.isPressed) b = 1f;
                if (kb.spaceKey.isPressed) rb = 1f;
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) c = 1f;
                if (kb.leftCtrlKey.isPressed || kb.cKey.isPressed) w = true;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) s -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) s += 1f;
                if (kb.rKey.wasPressedThisFrame) resetReq = true;
                if (kb.eKey.wasPressedThisFrame) upReq = true;
                if (kb.qKey.wasPressedThisFrame) downReq = true;
                if (kb.mKey.wasPressedThisFrame) autoReq = true;
                if (kb.fKey.wasPressedThisFrame) dismountReq = true;
                if (kb.gKey.wasPressedThisFrame) garupaReq = true;
                if (kb.xKey.isPressed) footDown = true;
                if (kb.zKey.isPressed) drf = true;                       // derrapar
                if (kb.tKey.wasPressedThisFrame) localReq = true;        // garagem / oficina
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
                {
                    run = true;
                    sprint = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
                }
                jump = kb.spaceKey.wasPressedThisFrame;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1f;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                t = Mathf.Max(t, gp.rightTrigger.ReadValue());
                b = Mathf.Max(b, gp.leftTrigger.ReadValue());
                float gs = gp.leftStick.x.ReadValue();
                if (Mathf.Abs(gs) > Mathf.Abs(s)) s = gs;
                if (gp.buttonNorth.wasPressedThisFrame) resetReq = true;
                if (gp.buttonEast.isPressed) rb = 1f;
                if (gp.buttonSouth.isPressed) c = 1f;
                if (gp.buttonWest.isPressed) w = true;
                float ry = gp.rightStick.y.ReadValue();          // analógico: para baixo = corpo para trás
                if (Mathf.Abs(ry) > 0.15f && Mathf.Abs(ry) > Mathf.Abs(body)) body = -ry;
                if (gp.rightShoulder.wasPressedThisFrame) upReq = true;
                if (gp.leftShoulder.wasPressedThisFrame) downReq = true;
                if (gp.dpad.up.wasPressedThisFrame) dismountReq = true;
                if (gp.dpad.down.wasPressedThisFrame) garupaReq = true;
                if (gp.rightStickButton.isPressed) footDown = true;
                if (gp.dpad.left.isPressed) drf = true;
                if (gp.dpad.right.wasPressedThisFrame) localReq = true;
                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.sqrMagnitude > mv.sqrMagnitude) mv = ls;
                if (ls.magnitude > 0.9f || gp.leftStickButton.isPressed) run = true;
                sprint |= gp.leftStickButton.isPressed && ls.sqrMagnitude > 0.64f;
                jump |= gp.buttonSouth.wasPressedThisFrame;
            }

            if (gas != null && gas.Pressed) t = 1f;
            if (brake != null && brake.Pressed) b = 1f;
            if (rearBrake != null && rearBrake.Pressed) rb = 1f;
            if (clutch != null && clutch.Pressed) c = 1f;
            if (weight != null && weight.Pressed) w = true;
            if (left != null && left.Pressed) s -= 1f;
            if (right != null && right.Pressed) s += 1f;
            if (reset != null && reset.ConsumeTap()) resetReq = true;
            if (shiftUp != null && shiftUp.ConsumeTap()) upReq = true;
            if (shiftDown != null && shiftDown.ConsumeTap()) downReq = true;
            if (foot != null && foot.Pressed) footDown = true;
            if (dismount != null && dismount.ConsumeTap()) dismountReq = true;
            if (garupa != null && garupa.ConsumeTap()) garupaReq = true;
            if (drift != null && drift.Pressed) drf = true;
            if (local != null && local.ConsumeTap()) localReq = true;
            if (gas != null && gas.Pressed) mv.y = 1f;
            if (brake != null && brake.Pressed) mv.y = -1f;
            if (left != null && left.Pressed) mv.x = -1f;
            if (right != null && right.Pressed) mv.x = 1f;
            if (clutch != null && clutch.Pressed) run = true;
            if (runBtn != null)
            {
                if (Plataforma.Toque)
                {
                    if (runBtn.ConsumeTap()) { WalkMode = !WalkMode; RunModeChanged?.Invoke(!WalkMode); }
                }
                else if (runBtn.Pressed) run = true;
            }
            // no celular o personagem corre por padrão (o joystick inclinado pouco ainda vai devagar)
            if (Plataforma.Toque && !WalkMode) run = true;
            if (stick != null)
            {
                Vector2 sv = stick.Value;
                if (sv.sqrMagnitude > 0.0001f)
                {
                    if (Mathf.Abs(sv.x) > Mathf.Abs(s)) s = sv.x;
                    if (Mathf.Abs(sv.y) > 0.5f && Mathf.Abs(body) < 0.01f) body = Mathf.Sign(sv.y) * Mathf.InverseLerp(0.5f, 1f, Mathf.Abs(sv.y));
                    if (sv.sqrMagnitude > mv.sqrMagnitude) mv = sv;
                }
                // No toque, mantenha o joystick no limite para passar da corrida ao sprint.
                bool podeSprintar = Plataforma.Toque && !WalkMode && !Hud.UiBloqueia &&
                    Rider.Instance != null && Rider.Instance.AndandoAPe && sv.sqrMagnitude > 0.94f * 0.94f;
                touchSprintTime = podeSprintar ? touchSprintTime + Time.deltaTime : 0f;
                sprint |= touchSprintTime >= 0.75f;
            }
            if (jumpBtn != null) jump |= jumpBtn.ConsumeTap();
            if (Hud.UiBloqueia || Rider.Instance == null || !Rider.Instance.AndandoAPe)
                jumpDeadline = float.NegativeInfinity;
            else if (jump) jumpDeadline = Time.unscaledTime + 0.15f;

            // menu/mapa aberto (no online o jogo não pausa): nenhum comando local continua valendo
            if (Hud.ComandosBloqueados)
            {
                t = b = rb = c = s = body = 0f; w = footDown = run = sprint = drf = false; mv = Vector2.zero;
                resetReq = upReq = downReq = autoReq = dismountReq = garupaReq = localReq = false;
                jumpDeadline = float.NegativeInfinity;
            }
            s *= SensDirecao;

            Throttle = t;
            Brake = b;
            RearBrake = rb;
            Clutch = c;
            WeightShift = w;
            if (w && Mathf.Abs(body) < 0.01f) body = b > 0.1f ? -1f : 1f; // Ctrl / GRAU: depende se está freando
            Body = Mathf.Clamp(body, -1f, 1f);
            Steer = Mathf.Clamp(s, -1f, 1f);
            FootDown = footDown;
            Move = Vector2.ClampMagnitude(mv, 1f);
            Run = run;
            Sprint = sprint;
            Drift = drf;
        }
    }

    /// <summary>Botão na tela que funciona com vários dedos ao mesmo tempo.</summary>
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        int pointers;
        bool tapped;
        public bool Pressed => pointers > 0;
        public bool ConsumeTap() { bool r = tapped; tapped = false; return r; }
        public void OnPointerDown(PointerEventData e) { pointers++; tapped = true; }
        public void OnPointerUp(PointerEventData e) { pointers = Mathf.Max(0, pointers - 1); }
        /// <summary>Solta o botão na hora (troca de estado do HUD, menu aberto, app em segundo plano).</summary>
        public void Soltar() { pointers = 0; tapped = false; }
        void OnDisable() { pointers = 0; tapped = false; }
    }
}
