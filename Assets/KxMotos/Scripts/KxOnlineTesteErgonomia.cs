#if UNITY_EDITOR
using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace KxMotos
{
    public partial class KxOnline
    {
        public static void TestarPacotesErgonomia()
        {
            for (byte tipo = 0; tipo < KxGame.MotoNomes.Length; tipo++)
            {
                var original = new Packet
                {
                    bike = tipo,
                    hasRider = true,
                    pillionOf = 284ul,
                    luzes = 0x17,   // alerta + farol alto + farol
                    rider = new RiderNet { state = 1, phase = .73f, flags = 8 },
                    moto = new MotoNet
                    {
                        rot = Quaternion.identity, wheelie = 48f, lean = -29f, throttle = .8f,
                        frente = .28f, traseiro = .77f, embreagem = .59f, apoioCorpo = -.68f,
                        estercoVisual = 26.13f, velocidadeArfagem = -74.7f, pedalCambio = -1, temErgonomia = true
                    }
                };
                for (int historico = 0; historico < 2; historico++)
                {
                    original.moto.temErgonomia = historico == 0;
                    FastBufferWriter writer = new FastBufferWriter(192, Allocator.Temp);
                    try
                    {
                        Write(ref writer, original);
                        FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp);
                        try
                        {
                            int status = Read(ref reader, out var recebido);
                            if (status != 0 || recebido.bike != tipo || recebido.pillionOf != original.pillionOf
                                || recebido.rider.phase != original.rider.phase || recebido.rider.flags != original.rider.flags
                                || recebido.moto.wheelie != original.moto.wheelie || recebido.moto.lean != original.moto.lean
                                || recebido.moto.temErgonomia != original.moto.temErgonomia)
                                throw new InvalidOperationException($"Estado remoto divergente: moto {tipo}, extensão {historico}.");
                            if (recebido.temLuzes != original.moto.temErgonomia || recebido.temLuzes && recebido.luzes != original.luzes)
                                throw new InvalidOperationException($"Luzes remotas divergentes: moto {tipo}.");
                            if (historico == 1) continue;
                            if (Mathf.Abs(recebido.moto.frente - original.moto.frente) > .002f
                                || Mathf.Abs(recebido.moto.traseiro - original.moto.traseiro) > .002f
                                || Mathf.Abs(recebido.moto.embreagem - original.moto.embreagem) > .002f
                                || Mathf.Abs(recebido.moto.apoioCorpo - original.moto.apoioCorpo) > .004f
                                || Mathf.Abs(recebido.moto.estercoVisual - original.moto.estercoVisual) > .006f
                                || Mathf.Abs(recebido.moto.velocidadeArfagem - original.moto.velocidadeArfagem) > .051f
                                || recebido.moto.pedalCambio != original.moto.pedalCambio)
                                throw new InvalidOperationException($"Comandos remotos divergentes: moto {tipo}.");
                        }
                        finally { reader.Dispose(); }
                    }
                    finally { writer.Dispose(); }
                }
            }
            Debug.Log($"Ergonomia de rede: {KxGame.MotoNomes.Length * 2} pacotes legados e estendidos conferidos.");
        }
    }
}
#endif
