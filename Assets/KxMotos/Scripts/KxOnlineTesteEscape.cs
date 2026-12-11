#if UNITY_EDITOR
using System;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace KxMotos
{
    public partial class KxOnline
    {
        /// <summary>Ida e volta do escapamento pela rede, inclusive com quem está numa versão sem este sistema.</summary>
        public static void TestarPacotesEscape()
        {
            void Exigir(bool ok, string m) { if (!ok) throw new InvalidOperationException(m); }
            var ev = new EventoEscape { tipo = TipoEstouro.EstouroForte, pulsos = 3, chama = .72f, riqueza = .6f, duracao = .12f, semente = 3021, athlon = true, energia = .8f };
            var p = new Packet { bike = 5, moto = new MotoNet { rot = Quaternion.identity, temErgonomia = true }, pops = 9, popK = .8f, popPacote = ev.Empacotar(), calor = 0xA0B0C0D0, temEscape = true };
            var w = new FastBufferWriter(192, Allocator.Temp);
            try
            {
                Write(ref w, p); Exigir(w.Length <= 192, "pacote passou do limite: " + w.Length);
                var r = new FastBufferReader(w, Allocator.Temp); try { Exigir(Read(ref r, out var q) == 0 && q.temEscape && q.popPacote == p.popPacote && q.calor == p.calor, "evento ou calor perdido"); var z = EventoEscape.Ler(q.popPacote, q.popK); Exigir(z.tipo == ev.tipo && z.pulsos == 3 && z.athlon && z.semente == ev.semente && Mathf.Abs(z.chama - ev.chama) < .02f && Mathf.Abs(z.duracao - ev.duracao) < .01f, "evento mudou no caminho"); } finally { r.Dispose(); }
                // versão anterior: o pacote acaba 8 bytes antes
                var curto = new FastBufferReader(w, Allocator.Temp, w.Length - 8); try { Exigir(Read(ref curto, out var q) == 0 && !q.temEscape, "pacote antigo recusado"); } finally { curto.Dispose(); }
            }
            finally { w.Dispose(); }
            for (uint i = 0; i < 4000; i++) { var z = EventoEscape.Ler(i * 2654435761u, i % 3 == 0 ? float.NaN : i % 3 == 1 ? 1e9f : .5f); Exigir(z.energia >= 0f && z.energia <= 1f && z.chama >= 0f && z.chama <= 1f && z.duracao <= .26f && z.pulsos <= 4, "evento inválido aceito"); }
            var e = new EfeitoEscape { perfil = 3, colorida = true, corA = new Color32(1, 2, 3, 255), corB = new Color32(200, 100, 50, 255), intensidade = 1.1f, frequencia = .7f, timbre = -.4f, volume = .9f };
            using (var ms = new MemoryStream()) { var bw = new BinaryWriter(ms); e.Escrever(bw); Exigir(ms.Length == EfeitoEscape.Bytes, "tamanho do efeito"); ms.Position = 0; var l = EfeitoEscape.Ler(new BinaryReader(ms)); Exigir(l.perfil == 3 && l.colorida && l.corB.r == 200 && Mathf.Abs(l.timbre + .4f) < .011f && Mathf.Abs(l.frequencia - .7f) < .011f, "efeito mudou no caminho"); }
            var falso = new byte[] { 11, 0, 0, 0, 0, 0, 0, 255, 255, 127, 255 }; var f = EfeitoEscape.Ler(new BinaryReader(new MemoryStream(falso))); Exigir(f.intensidade <= 1.25f && f.frequencia <= 1.5f && f.timbre <= 1f && f.volume <= 1.1f, "limite da oficina furado");
            var c = new ConfiguracaoMoto { tipo = 5, escape = e, fuligem = 77 }; Exigir(ConfiguracaoMoto.TentarLer(c.Serializar(), out var volta) && volta.escape.perfil == 3 && volta.fuligem == 77, "configuração sem o escape");
        }
    }
}
#endif
