using UnityEngine;

namespace KxMotos
{
    /// <summary>O que a moto manda pela internet no modo online (20 vezes por segundo).</summary>
    public struct MotoNet
    {
        public Vector3 pos, vel;
        public Quaternion rot;
        public float lean, wheelie, speed, steer, rpm, throttle, fallLean;
        public float gastoRabeta, suspensao, arfagem;
        public float cargaAudio;
        public float frente, traseiro, embreagem, apoioCorpo, estercoVisual, velocidadeArfagem;
        public sbyte pedalCambio;
        public bool temErgonomia;
        public byte flags;   // 1 motor ligado · 2 caída · 4 rodas no chão · 8 no descanso · 16 rabeta no chão · 32 derrapando · 64 guardada · 128 corte de ignição
    }

    /// <summary>
    /// Modo online: a moto do jogador escreve o estado dela, e a moto de um amigo (remote = true)
    /// só repete o que chega pela rede. Ela não tem física nem controles; o visual (inclinação, grau,
    /// rodas girando, guidão, faíscas e o som do motor) continua sendo feito pelo próprio MotoController.
    /// </summary>
    public partial class MotoController
    {
        /// <summary>Moto de outro jogador: sem física e sem controles, segue o que chega pela rede.</summary>
        [System.NonSerialized] public bool remote;
        Vector3 remoteVel;
        float cargaAudioRemota=1f;
        bool temErgonomiaRemota;
        float estercoVisualRemoto, apoioCorpoRemoto, velocidadeArfagemRemota;
        sbyte sentidoCambio;

        internal float ApoioCorpoVisual => remote ? apoioCorpoRemoto : input != null ? input.Body : 0f;
        internal float VelocidadeArfagemVisual => remote ? velocidadeArfagemRemota : PitchRate;
        internal sbyte SentidoCambioVisual => remote || TrocandoMarcha ? sentidoCambio : (sbyte)0;

        /// <summary>Velocidade da moto: a da física local ou, na moto do amigo, a que veio pela rede.</summary>
        public Vector3 BodyVelocity => remote ? remoteVel : (rb != null ? rb.linearVelocity : Vector3.zero);

        public void WriteNet(ref MotoNet s)
        {
            s.pos = transform.position;
            s.rot = transform.rotation;
            s.vel = rb != null ? rb.linearVelocity : Vector3.zero;
            s.lean = lean;
            s.wheelie = wheelie;
            s.speed = forwardSpeed;
            s.steer = steer;
            s.rpm = rpm;
            s.throttle = engineAudio != null ? engineAudio.throttle : throttle;   // inclui a acelerada do autoblip   // o corte vai no bit próprio, sem modular a borboleta duas vezes
            s.fallLean = fallLean;
            s.gastoRabeta=Rabeta!=null?Rabeta.Gasto:0f;s.suspensao=heave;s.arfagem=suspArf;
            s.cargaAudio=neutral||clutch>.85f||!grounded?.18f:Mathf.Lerp(.45f,1f,throttle);
            s.frente = brake;
            s.traseiro = rearBrake;
            s.embreagem = Mathf.Max(clutch, TrocandoMarcha ? 1f : 0f);
            s.apoioCorpo = ApoioCorpoVisual;
            s.estercoVisual = visSteer;
            s.velocidadeArfagem = PitchRate;
            s.pedalCambio = SentidoCambioVisual;
            s.temErgonomia = true;
            byte f = 0;
            if (engineOn) f |= 1;
            if (fallen) f |= 2;
            if (grounded) f |= 4;
            if (parked) f |= 8;
            if (tailContact) f |= 16;
            if (drift > 0.3f) f |= 32;
            if (Guardada) f |= 64;
            if (limiterCut||shiftIgnicaoTimer>0f)f|=128;
            s.flags = f;
        }

        public void ReadNet(in MotoNet s)
        {
            if (!remote) return;
            remoteVel = s.vel;
            cargaAudioRemota=float.IsFinite(s.cargaAudio)?Mathf.Clamp01(s.cargaAudio):.5f;
            lean = s.lean;
            wheelie = s.wheelie;
            forwardSpeed = s.speed;
            steer = s.steer;
            rpm = s.rpm;
            throttle = s.throttle;
            fallLean = s.fallLean;
            if(Rabeta!=null)Rabeta.Receber(s.gastoRabeta);
            ReceberSuspensao(s.suspensao,s.arfagem);
            engineOn = (s.flags & 1) != 0;
            fallen = (s.flags & 2) != 0;
            grounded = (s.flags & 4) != 0;
            parked = (s.flags & 8) != 0;
            tailContact = (s.flags & 16) != 0;
            netDrift = (s.flags & 32) != 0;   // a moto do amigo solta fumaça e marca o pneu também
            Guardada = (s.flags & 64) != 0;
            shiftTimer = shiftIgnicaoTimer = 0f;
            temErgonomiaRemota = s.temErgonomia;
            brake = s.temErgonomia ? Mathf.Clamp01(s.frente) : 0f;
            rearBrake = s.temErgonomia ? Mathf.Clamp01(s.traseiro) : 0f;
            clutch = s.temErgonomia ? Mathf.Clamp01(s.embreagem) : 0f;
            apoioCorpoRemoto = s.temErgonomia ? Mathf.Clamp(s.apoioCorpo, -1f, 1f) : 0f;
            estercoVisualRemoto = s.estercoVisual;
            velocidadeArfagemRemota = s.temErgonomia ? s.velocidadeArfagem : 0f;
            sentidoCambio = s.temErgonomia ? (sbyte)Mathf.Clamp(s.pedalCambio, -1, 1) : (sbyte)0;
            limiterCut=(s.flags&128)!=0;
            AtualizarEstadoAudio();
        }
    }
}
