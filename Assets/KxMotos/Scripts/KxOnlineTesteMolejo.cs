#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    public partial class KxOnline
    {
        [MenuItem("KxMotos/Molejo/Testar protocolo de rede")]
        public static void TestarPacotesMolejo()
        {
            var perfil = PerfilMolejo.ObterPredefinido(PredefinicaoMolejo.GrauBrasileiro);
            var p = new Packet
            {
                owner = 5, name = "PilotoExemplo1", bike = 8, hasRider = true, pillionOf = NoPillion,
                luzes = 0x91, temLuzes = true, popPacote = 0x01234567, calor = 0x89ABCDEF, temEscape = true,
                moto = new MotoNet { rot = Quaternion.identity, temErgonomia = true },
                rider = new RiderNet
                {
                    temMolejo = true, perfilMolejo = perfil,
                    entradaMolejo = new MolejoCorporal.Entrada
                    {
                        acel = new Vector3(-3.5f, 13f, 9f), giro = new Vector3(-31f, 115f, -83f),
                        acelAngular = new Vector3(324f, -110f, 215f), grau = .76f,
                        quebrao = -.65f, zerinho = .53f, impacto = 1.24f
                    }
                }
            };

            var anterior = p;
            anterior.rider.temMolejo = false;
            byte[] legado = BytesMolejoTeste(anterior);
            byte[] preset = BytesMolejoTeste(p);
            ExigirMolejoTeste(preset.Length - legado.Length == 17, "tamanho de preset");
            ExigirMolejoTeste(VoltaMolejoTeste(legado, legado.Length).temEscape, "v5 anterior preserva escape");
            ExigirMolejoTeste(!VoltaMolejoTeste(legado, legado.Length - 8).temEscape, "v5 sem escape");
            ExigirMolejoTeste(!VoltaMolejoTeste(legado, legado.Length - 9).temLuzes, "v5 sem luzes");
            for (int n = legado.Length; n < preset.Length; n++)
            {
                var truncado = VoltaMolejoTeste(preset, n);
                ExigirMolejoTeste(truncado.temEscape && !truncado.rider.temMolejo, "extensão truncada alterou a base");
            }

            var presetRecebido = VoltaMolejoTeste(preset, preset.Length);
            ExigirMolejoTeste(presetRecebido.luzes == p.luzes && presetRecebido.popPacote == p.popPacote &&
                presetRecebido.calor == p.calor && presetRecebido.rider.temMolejo && presetRecebido.rider.perfilMolejo.Igual(perfil),
                "preset ou campos anteriores mudaram na leitura");
            var original = p.rider.entradaMolejo;
            var recuperado = presetRecebido.rider.entradaMolejo;
            ExigirMolejoTeste((original.acel - recuperado.acel).magnitude < .32f && (original.giro - recuperado.giro).magnitude < 3.7f &&
                (original.acelAngular - recuperado.acelAngular).magnitude < 8.3f && Mathf.Abs(original.impacto - recuperado.impacto) < .004f &&
                Mathf.Abs(original.grau - recuperado.grau) < .002f && Mathf.Abs(original.quebrao - recuperado.quebrao) < .004f &&
                Mathf.Abs(original.zerinho - recuperado.zerinho) < .002f, "erro da quantização");

            perfil.Set(ItemMolejo.Cotovelos, .467f);
            perfil.Set(ItemMolejo.Impactos, 1.884f);
            p.rider.perfilMolejo = perfil;
            byte[] custom = BytesMolejoTeste(p);
            ExigirMolejoTeste(custom.Length - legado.Length == 49, "tamanho de perfil personalizado");
            var comPerfil = VoltaMolejoTeste(custom, custom.Length);
            ExigirMolejoTeste(comPerfil.rider.temMolejo && comPerfil.rider.perfilMolejo.Predefinicao == PredefinicaoMolejo.Personalizado &&
                Mathf.Abs(comPerfil.rider.perfilMolejo.Cotovelos - .467f) < .004f && Mathf.Abs(comPerfil.rider.perfilMolejo.Impactos - 1.884f) < .004f,
                "perfil personalizado mudou na leitura");

            // Host reescreve o dono antes de reenviar pelo mesmo Write. A carga fica intacta.
            comPerfil.owner = 9;
            byte[] relay = BytesMolejoTeste(comPerfil);
            var repassado = VoltaMolejoTeste(relay, relay.Length);
            ExigirMolejoTeste(repassado.owner == 9 && repassado.rider.perfilMolejo.Igual(comPerfil.rider.perfilMolejo) &&
                (repassado.rider.entradaMolejo.acel - comPerfil.rider.entradaMolejo.acel).sqrMagnitude < 1e-8f,
                "perfil ou entrada mudou no relay");

            custom[legado.Length + 1] = 99;
            var desconhecido = VoltaMolejoTeste(custom, custom.Length);
            ExigirMolejoTeste(desconhecido.temEscape && !desconhecido.rider.temMolejo, "versão desconhecida do molejo");
            preset[legado.Length + 3 + BytesEntradaMolejo] = 255;
            var idInvalido = VoltaMolejoTeste(preset, preset.Length);
            ExigirMolejoTeste(idInvalido.temEscape && !idInvalido.rider.temMolejo, "id desconhecido foi aceito");
            p.rider.entradaMolejo.acel = new Vector3(float.NaN, 0f, float.PositiveInfinity);
            p.rider.entradaMolejo.giro = Vector3.one * 100000f;
            p.rider.entradaMolejo.grau = float.NegativeInfinity;
            var limite = BytesMolejoTeste(p);
            var limitado = VoltaMolejoTeste(limite, limite.Length).rider.entradaMolejo;
            ExigirMolejoTeste(limitado.acel == Vector3.zero && limitado.grau == 0f && limitado.giro.magnitude <= GiroMaxRede + .001f,
                "vetor malformado ou inválido escapou dos limites");

            TestarAmostragemMolejo(presetRecebido);
            Debug.Log($"[MOLEJO REDE] Codec v5, leituras legadas/truncadas, presets, perfil editado, relay e perda de pacote verificados. Bytes {legado.Length}/{relay.Length}.");
        }

        static void TestarAmostragemMolejo(Packet estado)
        {
            estado.time = 2f;
            var seguinte = estado;
            seguinte.time += .10f; // perde um snapshot a 20 Hz
            seguinte.rider.entradaMolejo.quebrao = .6f;
            seguinte.rider.entradaMolejo.impacto = .8f;
            for (ulong i = 1; i < MaxPlayers; i++)
            {
                estado.owner = seguinte.owner = i;
                var fila = new List<Packet> { estado, seguinte };
                Sample(fila, 2.05f, out var centro);
                ExigirMolejoTeste(centro.owner == i && Mathf.Abs(centro.rider.entradaMolejo.quebrao -
                    Mathf.Lerp(estado.rider.entradaMolejo.quebrao, seguinte.rider.entradaMolejo.quebrao, .5f)) < 1e-5f,
                    "perda de um snapshot interrompeu a troca de lado");
                Sample(fila, 2.6f, out var atrasado);
                ExigirMolejoTeste(atrasado.rider.entradaMolejo.impacto < .015f &&
                    atrasado.rider.entradaMolejo.quebrao == seguinte.rider.entradaMolejo.quebrao,
                    "impacto ficou preso durante a perda de pacotes");
            }

            seguinte.pillionOf = 2;
            var troca = Lerp(estado, seguinte, .5f);
            ExigirMolejoTeste(troca.pillionOf == NoPillion && troca.rider.entradaMolejo.quebrao == estado.rider.entradaMolejo.quebrao,
                "apoio de garupa misturado com a pose do condutor");
        }

        static void ExigirMolejoTeste(bool ok, string caso)
        {
            if (!ok) throw new InvalidOperationException("[MOLEJO REDE] " + caso);
        }

        static byte[] BytesMolejoTeste(in Packet p)
        {
            var escritor = new FastBufferWriter(CapacidadePacoteEstado, Allocator.Temp);
            try { Write(ref escritor, p); return escritor.ToArray(); }
            finally { escritor.Dispose(); }
        }

        static Packet VoltaMolejoTeste(byte[] dados, int tamanho)
        {
            var leitor = new FastBufferReader(dados, Allocator.Temp, tamanho);
            try
            {
                ExigirMolejoTeste(Read(ref leitor, out var p) == 0, "recusou protocolo v5");
                return p;
            }
            finally { leitor.Dispose(); }
        }
    }
}
#endif
