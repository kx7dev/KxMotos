#if UNITY_EDITOR
using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace KxMotos
{
    public partial class KxOnline
    {
        /// <summary>Valida o pacote v5, a interpolação e a pose remota sem abrir uma sala.</summary>
        public static void TestarPacotesLocomocao()
        {
            TestarPacotesErgonomia();
            var antigo = new Packet
            {
                owner = 11,
                pillionOf = NoPillion,
                name = "Ensaio locomoção",
                hasRider = true,
                rider = new RiderNet { state = 2, phase = .64f, flags = 2, walkPos = new Vector3(5f, 1f, -3f) },
                moto = new MotoNet { rot = Quaternion.identity, temErgonomia = true, embreagem = .62f }
            };
            Packet lido = TransferirEstado(antigo, out int bytesLegados);
            ConferirLocomocaoNet(lido.rider.FootCode == 0 && lido.rider.flags == antigo.rider.flags, "pacote legado");

            for (byte codigo = 1; codigo <= 10; codigo++)
            {
                var acao = antigo;
                acao.rider.SetFootCode(codigo);
                lido = TransferirEstado(acao, out int bytes);
                ConferirLocomocaoNet(bytes == bytesLegados && lido.rider.FootCode == codigo, $"formato da ação {codigo}");
                ConferirLocomocaoNet((lido.rider.flags & 0x0F) == 2 && lido.rider.phase == acao.rider.phase
                    && lido.rider.walkPos == acao.rider.walkPos && lido.pillionOf == acao.pillionOf
                    && Mathf.Abs(lido.moto.embreagem - acao.moto.embreagem) < .002f, $"dados da ação {codigo}");
            }

            var a = antigo;
            var b = antigo;
            b.time = .05f;
            a.rider.SetFootCode(RiderNet.GroundGaitCode);
            b.rider.SetFootCode(RiderNet.GroundGaitCode);
            a.rider.phase = .9f;
            b.rider.phase = .1f;
            a.rider.walkYaw = 175f;
            b.rider.walkYaw = -175f;
            var meio = Lerp(a, b, .5f);
            ConferirLocomocaoNet(Mathf.Abs(Mathf.DeltaAngle(meio.rider.phase * 360f, 0f)) < .01f, "passada atravessando o fim do ciclo");
            ConferirLocomocaoNet(Mathf.Abs(Mathf.DeltaAngle(meio.rider.walkYaw, 180f)) < .01f, "yaw pelo arco curto");

            a.rider.SetFootCode(1);
            b.rider.SetFootCode(1);
            a.rider.phase = .1f;
            b.rider.phase = .7f;
            b.rider.walkPos.y = 2f;
            meio = Lerp(a, b, .5f);
            ConferirLocomocaoNet(Mathf.Abs(meio.rider.phase - .4f) < .0001f && meio.rider.walkPos.y == 1.5f, "fase e altura de salto");
            b.rider.SetFootCode(2);
            meio = Lerp(a, b, .5f);
            ConferirLocomocaoNet(meio.rider.FootCode == 1 && meio.rider.phase == a.rider.phase, "mudança discreta de salto para queda");

            Rider.TestarPassadaRemota();
            Debug.Log($"[KxMotos] Rede de locomoção: formato v5 de {bytesLegados} bytes confirmado para as 10 ações do ensaio, com fase de passada e altura interpoladas.");
        }

        static Packet TransferirEstado(in Packet origem, out int bytes)
        {
            var writer = new FastBufferWriter(192, Allocator.Temp);
            try
            {
                Write(ref writer, origem);
                bytes = writer.Length;
                var reader = new FastBufferReader(writer, Allocator.Temp);
                try
                {
                    ConferirLocomocaoNet(Read(ref reader, out var destino) == 0, "leitura do pacote v5");
                    return destino;
                }
                finally { reader.Dispose(); }
            }
            finally { writer.Dispose(); }
        }

        internal static void ConferirLocomocaoNet(bool valido, string caso)
        {
            if (!valido) throw new InvalidOperationException("Rede da locomoção: " + caso);
        }
    }

    public partial class Rider
    {
        internal static void TestarPassadaRemota()
        {
            var go = new GameObject("Ensaio rede a pé");
            try
            {
                var rider = go.AddComponent<Rider>();
                var pacote = new RiderNet { state = (byte)State.Walking, phase = .98f, animSpeed = 2f };
                pacote.SetFootCode(RiderNet.GroundGaitCode);
                rider.ReadNet(pacote);
                rider.animSpeed = pacote.animSpeed;
                rider.FollowNetFootMotion(.02f);
                KxOnline.ConferirLocomocaoNet(Mathf.Abs(rider.gaitPhase - .98f) < .0001f, "entrada na passada remota");
                pacote.phase = .03f;
                rider.ReadNet(pacote);
                rider.FollowNetFootMotion(.025f);
                float fase = rider.gaitPhase;
                KxOnline.ConferirLocomocaoNet(fase < .04f, "passada remota avança pelo fim do ciclo");
                pacote.phase = .96f;
                rider.ReadNet(pacote);
                rider.FollowNetFootMotion(.02f);
                KxOnline.ConferirLocomocaoNet(fase == rider.gaitPhase, "correção não faz a passada voltar");

                pacote.SetFootCode((byte)FootAction.Vault);
                pacote.phase = .37f;
                rider.ReadNet(pacote);
                rider.FollowNetFootMotion(.02f);
                KxOnline.ConferirLocomocaoNet(rider.footAction == FootAction.Vault && rider.footActionPhase == .37f, "transposição na pose remota");

                pacote.SetFootCode(0);
                fase = rider.gaitPhase;
                rider.ReadNet(pacote);
                rider.FollowNetFootMotion(.02f);
                KxOnline.ConferirLocomocaoNet(rider.footAction == FootAction.Grounded && rider.footActionPhase == 0f && !rider.hasRemoteGaitPhase
                    && Mathf.DeltaAngle(fase * 360f, rider.gaitPhase * 360f) > 0f, "passada estimada com o cliente legado");
            }
            finally { DestroyImmediate(go); }
        }
    }
}
#endif
