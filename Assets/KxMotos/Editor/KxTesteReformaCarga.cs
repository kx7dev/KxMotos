using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>Garupa, taxas de quadros e sala cheia. -kxModo garupa | fps | sala</summary>
    public static partial class KxTesteReforma
    {
        static IEnumerator Garupa(MotoController m, int k)
        {
            Pista("asfalto", m); yield return Assentar(m); Preso(m); Piloto(true); luz.intensity = .6f; var fx = m.scrapeFx; var rp = m.Raspagem; float mx = (float)typeof(MotoController).GetField("pegLean", BF).GetValue(m); Rider gar = null; var res = new List<(int f, float g, float ang, Vector3 c)>();
            for (int com = 0; com < 2; com++)
            {
                if (com == 1) { gar = Rider.CreateRemote(m.leanPivot, m); gar.SetPillion(m); yield return Rodar(m, 20, 0f, 0f, 10f); } m.Rabeta.Restaurar(); fx.Limpar(); yield return Rodar(m, 10, 0f, 0f, 14f); int f0 = fx.TotalFaiscas;
                void Cam(Vector3 o, Vector3 a, float f) { cam.transform.SetPositionAndRotation(m.transform.position + o, Quaternion.LookRotation(a - o)); cam.fieldOfView = f; luz.transform.position = m.transform.position + o + Vector3.up; }
                for (int i = 0; i < 100; i++) { Passo(m, 0f, Mathf.Min(m.TailAngle - .5f, i * 2.2f), 14f); Cam(new Vector3(2.9f, 1.0f, -2.2f), new Vector3(0, .8f, -.5f), 46f); yield return null; if (i == 18) Pegar(); } for (int i = 0; i < 120; i++) { Passo(m, 0f, -1f, 14f); Cam(new Vector3(2.9f, 1.0f, -2.2f), new Vector3(0, .8f, -.5f), 46f); yield return null; } Pegar(); var c = rp.Ler(MotoRaspagem.Peca.Rabeta).contato - m.transform.position; float g = m.Rabeta.Gasto; int ft = fx.TotalFaiscas;
                for (int i = 0; i < 40; i++) { Passo(m, mx, 0f, 14f); Cam(new Vector3(2.4f, .8f, -2.6f), new Vector3(0, .5f, -.3f), 42f); yield return null; } Pegar(); res.Add((fx.TotalFaiscas - f0, g, m.TailAngle, c));
            }
            rel.AppendLine($"  sem garupa: {res[0].f} faíscas, gasto {res[0].g:F4}; com garupa: {res[1].f}, {res[1].g:F4}; ponto mudou {(res[0].c - res[1].c).magnitude * 1000:F0} mm"); Conferir($"{k} garupa não inventa faísca nem desgaste", Mathf.Abs(res[0].g - res[1].g) < .0006f && Mathf.Abs(res[0].f - res[1].f) <= 6 && (res[0].c - res[1].c).magnitude < .01f);
            gar.SetPillion(null); Object.Destroy(gar.gameObject); m.Rabeta.Restaurar(); Folha("garupa_" + k, 3);
        }
        static IEnumerator Fps(MotoController m, int k)
        {
            Pista("asfalto", m); yield return Assentar(m); Preso(m); var fx = m.scrapeFx; float mx = (float)typeof(MotoController).GetField("pegLean", BF).GetValue(m); if (k == 5) yield break; var tab = new List<(int f, float g)>(); var rg = new System.Random(3);
            foreach (int hz in new[] { 30, 60, 90, 120, 0 })
            {
                m.Rabeta.Restaurar(); Time.captureDeltaTime = 1f / 60f; yield return Rodar(m, 12, 0f, 0f, 14f); int f0 = fx.TotalFaiscas; for (float t = 0f; t < 2f; t += Time.deltaTime) { Time.captureDeltaTime = hz > 0 ? 1f / hz : 1f / rg.Next(28, 130); Passo(m, mx, 0f, 14f); yield return null; } int f = fx.TotalFaiscas - f0; for (float t = 0f; t < 2f; t += Time.deltaTime) { Time.captureDeltaTime = hz > 0 ? 1f / hz : 1f / rg.Next(28, 130); Passo(m, 0f, -1f, 14f); yield return null; } tab.Add((f, m.Rabeta.Gasto)); rel.AppendLine($"  {(hz > 0 ? hz + " Hz" : "variável")}: {f} faíscas em 2 s, gasto {m.Rabeta.Gasto:F4}");
            }
            Time.captureDeltaTime = 1f / 60f; float fm = (float)tab.Average(x => x.f), gm = tab.Average(x => x.g); Conferir($"{k} faíscas iguais em qualquer taxa", tab.All(x => Mathf.Abs(x.f - fm) < fm * .14f)); Conferir($"{k} desgaste igual em qualquer taxa", tab.All(x => Mathf.Abs(x.g - gm) < gm * .06f)); m.Rabeta.Restaurar();
        }
        /// <summary>15 motos, todas pintadas e gastas, as 14 remotas raspando ao mesmo tempo.</summary>
        static IEnumerator SalaCheia(MotoController m, int k)
        {
            if (k != Motos[0]) yield break; Pista("asfalto", m); yield return Assentar(m); Preso(m); int[] tipos = { 9, 0, 3, 4, 5, 6, 7, 8 }; var am = new List<MotoController>(); for (int i = 0; i < 14; i++) { am.Add(KxGame.Instance.BuildRemoteBike(tipos[i % 8], out _, out _, out _)); yield return null; }
            for (int i = 0; i < 14; i++) { var c = new ConfiguracaoMoto { tipo = tipos[i % 8] }; var mo = am[i].GetComponent<MotoMontagem>(); foreach (var s in mo.Slots) { var v = s.variantes[(i + (int)s.tipo) % s.variantes.Count]; c.montagens.Add(new MotoMontagem.Montagem { slot = (int)s.tipo, variante = v.id }); } foreach (var r in am[i].GetComponent<MotoPersonalizacao>().Regioes) foreach (var p in r.pecas) c.cores.Add(new ConfiguracaoMoto.CorPeca { chave = ConfiguracaoMoto.Hash(p.id), cor = Color.HSVToRGB(i / 14f, .8f, .6f), acabamento = (byte)(i % 8), pintada = true }); c.remap = RemapAjuste.Unpack(0); c.Aplicar(am[i]); yield return null; }
            yield return Espera(60); float z = 0f; var fx = am.Select(x => x.scrapeFx).ToList();
            void Rede(bool raspando) { z += 14f / 60f; if (z > 120f) z -= 240f; for (int i = 0; i < 14; i++) { var t = am[i]; var p = base_ + new Vector3(i % 5 * 2.4f - 4.8f, alturaRodando, z + 4f + i / 5 * 4f); t.transform.position = p; float l = (float)typeof(MotoController).GetField("pegLean", BF).GetValue(t); bool rab = i % 2 == 0; t.ReadNet(new MotoNet { rot = Quaternion.identity, pos = p, vel = new Vector3(0, 0, 14f), speed = 14f, rpm = 6000f, throttle = .4f, gastoRabeta = .03f + .0001f * (Time.frameCount % 60), lean = raspando && !rab ? l : 0f, wheelie = raspando && rab ? t.TailAngle : 0f, flags = (byte)(1 | 4 | (raspando && rab ? 16 : 0)) }); } Passo(m, 0f, 0f, 14f); cam.transform.SetPositionAndRotation(base_ + new Vector3(0f, 3.2f, z - 5f), Quaternion.Euler(14f, 0f, 0f)); cam.fieldOfView = 60f; }
            var sw = new System.Diagnostics.Stopwatch(); float Med(List<float> l) { l.Sort(); return l[l.Count / 2]; } var tempos = new List<float>[3]; long gc = 0; int tocando = 0, vivas = 0, marc = 0;
            for (int f = 0; f < 3; f++)
            {
                // 0 andando sem raspar · 1 todas raspando · 2 raspando com a raspagem e as marcas desligadas
                foreach (var t in am) { t.Raspagem.enabled = f != 2; t.scrapeFx.enabled = f != 2; t.Rabeta.enabled = f != 2; if (f == 2) Priv(t, "<Raspagem>k__BackingField", null); } tempos[f] = new List<float>(); for (int i = 0; i < 30; i++) { Rede(f > 0); yield return null; } long g0 = System.GC.GetTotalMemory(false);
                for (int i = 0; i < 240; i++) { Rede(f > 0); sw.Restart(); yield return null; tempos[f].Add((float)sw.Elapsed.TotalMilliseconds); if (f == 1) { tocando = Mathf.Max(tocando, am.Count(t => t.Raspagem != null && t.Raspagem.Raspando)); vivas = Mathf.Max(vivas, fx.Sum(x => x.Vivas)); marc = am.Sum(t => t.Rabeta.RenderersMarcados); if (i == 120) Pegar(); } } if (f == 1) gc = System.GC.GetTotalMemory(false) - g0;
            }
            rel.AppendLine($"  15 motos no editor: sem raspar {Med(tempos[0]):F2} ms, raspando {Med(tempos[1]):F2} ms, raspando com o sistema desligado {Med(tempos[2]):F2} ms por quadro · {tocando} raspando, {vivas} partículas, {marc} renderers marcados, memória {gc / 1024} kB em 240 quadros"); Conferir("custo da raspagem em sala cheia abaixo de 2 ms", Med(tempos[1]) - Med(tempos[2]) < 2f); Conferir("pelo menos 12 raspando", tocando >= 12); Folha("sala", 1); foreach (var t in am) { KxAcabamentoMoto.Liberar(new[] { t.gameObject }); Object.Destroy(t.gameObject); }
        }
    }
}
