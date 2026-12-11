using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>Pista de prova da raspagem: pose e velocidade impostas, contato e faíscas reais. -kxModo raspagem | fotosraspagem</summary>
    public static partial class KxTesteReforma
    {
        static GameObject pista; static float andou; static Vector3 base_; static readonly System.Reflection.MethodInfo atualizar = typeof(MotoController).GetMethod("Update", BF);
        static void Priv(object m, string n, object v) { var t = m.GetType(); while (t != null) { var f = t.GetField(n, BF); if (f != null) { f.SetValue(m, v); return; } t = t.BaseType; } throw new MissingFieldException(n); }
        static void Pista(string nome, MotoController m)
        {
            if (pista == null) { pista = GameObject.CreatePrimitive(PrimitiveType.Cube); pista.transform.localScale = new Vector3(400f, 1f, 400f); pista.transform.position = new Vector3(0f, 299.5f, 0f); var r = pista.GetComponent<Renderer>(); var asfalto = Object.FindObjectsByType<Renderer>().FirstOrDefault(x => x.sharedMaterial != null && x.sharedMaterial.name.ToLowerInvariant().Contains("asfalt")); if (asfalto != null) { r.sharedMaterial = new Material(asfalto.sharedMaterial) { name = "pista" }; r.sharedMaterial.mainTextureScale = Vector2.one * 80f; } }
            pista.name = "teste_" + nome; base_ = new Vector3(0f, 300f, 0f); andou = 0f; Physics.SyncTransforms();
        }
        static float alturaRodando;
        /// <summary>Deixa a física assentar a moto na pista e guarda a altura em que ela roda.</summary>
        static IEnumerator Assentar(MotoController m)
        {
            var rb = m.GetComponent<Rigidbody>(); m.enabled = true; rb.isKinematic = false; rb.useGravity = true; Priv(m, "parked", false); Priv(m, "fallen", false); m.ResetTo(base_ + Vector3.up * .05f, Quaternion.identity);
            for (int i = 0; i < 150; i++) yield return null; alturaRodando = m.transform.position.y - base_.y; rel.AppendLine($"  altura rodando {alturaRodando * 1000:F0} mm");
        }
        static void Preso(MotoController m) { m.enabled = false; var rb = m.GetComponent<Rigidbody>(); rb.isKinematic = false; rb.useGravity = false; rb.constraints = RigidbodyConstraints.FreezeRotation; Priv(m, "parked", false); Priv(m, "fallen", false); Priv(m, "grounded", true); m.transform.rotation = Quaternion.identity; }
        /// <summary>Um quadro com a pose pedida. grau menor que zero = encostar a rabeta.</summary>
        static void Passo(MotoController m, float lean, float grau, float v, float alto = 0f)
        {
            andou += v * Time.deltaTime; if (andou > 150f) andou -= 300f; var p = base_ + new Vector3(0f, alto + alturaRodando, andou); var rb = m.GetComponent<Rigidbody>(); m.transform.position = p; rb.position = p; rb.linearVelocity = new Vector3(0f, 0f, v); bool rab = grau < 0f; float w = rab ? m.TailAngle : grau;
            Priv(m, "lean", lean); Priv(m, "wheelie", w); Priv(m, "tailContact", rab); Priv(m, "forwardSpeed", v); Priv(m, "grounded", alto < .02f); Physics.SyncTransforms(); atualizar.Invoke(m, null);
        }
        static IEnumerator Rodar(MotoController m, int n, float lean, float grau, float v, float alto = 0f) { for (int i = 0; i < n; i++) { Passo(m, lean, grau, v, alto); yield return null; } }
        static string Linha(MotoRaspagem.Leitura l) => $"toca {l.tocando} sep {l.separacao * 1000:F1}mm v {l.velocidade:F1} carga {l.carga:F2} metal {l.metal:F2} piso {SomSuperficie.Nomes[l.superficie]} emite {l.emissao:F0}/s";

        static IEnumerator Raspagem(MotoController m, int k)
        {
            var R = MotoRaspagem.Peca.Rabeta; var E = MotoRaspagem.Peca.PedaleiraEsquerda; var D = MotoRaspagem.Peca.PedaleiraDireita; var rp = m.Raspagem; var fx = m.scrapeFx; var rb = m.Rabeta; var mo = m.GetComponent<MotoMontagem>(); Pista("asfalto", m); yield return Assentar(m); Preso(m); yield return Rodar(m, 20, 0f, 0f, 0f);
            float maxE = (float)typeof(MotoController).GetField("pegLean", BF).GetValue(m); int f0;
            // S1000RR: a pedaleira só encostaria perto de 60 graus e a moto deita até 55; o certo é nenhum contato na curva
            bool alcanca = k != 5;
            // 1 e 2: cada pedaleira por sua conta
            foreach (int s in new[] { -1, 1 })
            {
                fx.Limpar(); yield return Rodar(m, 10, 0f, 0f, 15f); f0 = fx.TotalFaiscas; yield return Rodar(m, 30, maxE * s, 0f, 15f); var a = rp.Ler(s < 0 ? E : D); var o = rp.Ler(s < 0 ? D : E); rel.AppendLine($"  pedaleira {(s < 0 ? "esq" : "dir")} a {maxE:F1} graus: {Linha(a)} dobra {rp.DobraDaPedaleira(s > 0):F0} faíscas {fx.TotalFaiscas - f0}");
                if (!alcanca) { Conferir($"{k} pedaleira alta não toca nem solta faísca", !a.tocando && fx.TotalFaiscas == f0); continue; } Conferir($"{k} pedaleira {(s < 0 ? "esq" : "dir")} toca e solta faísca", a.tocando && a.emissao > 0f && fx.TotalFaiscas > f0); Conferir($"{k} lado oposto quieto", !o.tocando && o.emissao == 0f); float dif = Vector3.Distance(a.contato, a.ponta); Conferir($"{k} emissão a menos de 20 mm da ponta ({dif * 1000:F1})", dif <= .02f); Conferir($"{k} lado certo", m.leanPivot.InverseTransformPoint(a.contato).x * s > .1f); Conferir($"{k} ponta não atravessa ({a.separacao * 1000:F1} mm)", a.separacao > -.004f);
            }
            // troca rápida de lado: o que largou o chão para na hora
            Passo(m, -maxE, 0f, 15f); yield return null; Passo(m, maxE, 0f, 15f); yield return null; Conferir($"{k} troca de lado encerra o antigo", !rp.Ler(E).tocando && rp.Ler(E).emissao == 0f);
            // 3: inclinada sem contato; 4: no ar; 5: parada
            foreach (var (nome, lean, grau, v, alto) in new[] { ("inclinada sem tocar", maxE - 12f, 0f, 20f, 0f), ("no ar inclinada", maxE, 0f, 20f, .5f), ("parada raspando", maxE, 0f, 0f, 0f), ("grau alto sem encostar", 0f, Mathf.Max(10f, m.TailAngle - 9f), 15f, 0f), ("grau no ar", 0f, Mathf.Max(10f, m.TailAngle - 2f), 15f, .6f) })
            { fx.Limpar(); yield return Rodar(m, 8, lean, grau, v, alto); f0 = fx.TotalFaiscas + fx.TotalPoeira; float g0 = rb.Gasto; yield return Rodar(m, 40, lean, grau, v, alto); Conferir($"{k} {nome}: emissão zero", fx.TotalFaiscas + fx.TotalPoeira == f0); Conferir($"{k} {nome}: sem desgaste", Mathf.Approximately(rb.Gasto, g0)); }
            // 6 a 8: breve, sustentada, intermitente
            IEnumerator Conta(int quadros, Action<int> fim) { fx.Limpar(); yield return Rodar(m, 12, 0f, 0f, 16f); int a = fx.TotalFaiscas; yield return Rodar(m, quadros, maxE, 0f, 16f); fim(fx.TotalFaiscas - a); }
            int breve = 0, longa = 0; yield return Conta(4, x => breve = x); yield return Conta(60, x => longa = x); int antes = fx.TotalFaiscas; for (int i = 0; i < 12; i++) { yield return Rodar(m, 4, maxE, 0f, 16f); yield return Rodar(m, 4, maxE - 15f, 0f, 16f); } int inter = fx.TotalFaiscas - antes;
            rel.AppendLine($"  faíscas: breve (4 quadros) {breve}, sustentada (60) {longa}, intermitente (48 no chão) {inter}"); if (alcanca) Conferir($"{k} breve solta pouco", breve * 15 < longa * 1.05f && breve <= 10); if (alcanca) Conferir($"{k} intermitente menor que sustentada", inter < longa); yield return Rodar(m, 30, 0f, 0f, 16f); Conferir($"{k} nada fica no ar depois", fx.Vivas == 0);
            // quina e lombada: degrau de 6 cm
            var deg = GameObject.CreatePrimitive(PrimitiveType.Cube); deg.name = "teste_concreto_lombada"; deg.transform.localScale = new Vector3(6f, .06f, 1.2f); deg.transform.position = base_ + new Vector3(0f, .03f, andou + 6f); Physics.SyncTransforms(); f0 = fx.TotalFaiscas; for (int i = 0; i < 60; i++) { Passo(m, maxE - 6f, 0f, 12f); var l = rp.Ler(D); if (l.tocando) Conferir($"{k} lombada: ponto no chão", Mathf.Abs(l.separacao) < .03f); yield return null; } Object.DestroyImmediate(deg);
            // 13: pisos
            foreach (var (piso, quer) in new[] { ("asfalto", 1), ("concreto", 1), ("terra", 0), ("grama", 0), ("areia", 0), ("chapa_metal", 1) }) { Pista(piso, m); fx.Limpar(); yield return Rodar(m, 8, 0f, 0f, 16f); f0 = fx.TotalFaiscas; yield return Rodar(m, 30, maxE, 0f, 16f); int n = fx.TotalFaiscas - f0; rel.AppendLine($"  piso {piso}: {n} faíscas, {Linha(rp.Ler(D))}"); Conferir($"{k} piso {piso}", quer == 1 && alcanca ? n > 0 : n == 0); }
            Pista("asfalto", m);
            // 10 a 12, 14, 15: cada conjunto traseiro
            foreach (var conf in Traseiras(mo))
            {
                foreach (var (s, v) in conf) mo.Instalar(mo.Encontrar(s), v); yield return Rodar(m, 10, 0f, 0f, 10f); rb.Restaurar(); yield return Rodar(m, 4, 0f, 0f, 10f); string nome = conf.Length == 0 ? "fábrica" : string.Join("+", conf.Select(x => x.Item1 + ":" + x.Item2)); fx.Limpar(); int fa = fx.TotalFaiscas, po = fx.TotalPoeira; var serie = new List<float>(); float piorSep = 0f, maisMetal = 0f;
                for (int i = 0; i < 180; i++) { Passo(m, 0f, -1f, 14f); if (i % 30 == 0) serie.Add(rb.Gasto); if (i > 5) { piorSep = Mathf.Max(piorSep, Mathf.Abs(rp.Ler(R).separacao)); maisMetal = Mathf.Max(maisMetal, rp.Ler(R).metal); } yield return null; }
                var l = rp.Ler(R); serie.Add(rb.Gasto); rel.AppendLine($"  rabeta {nome}: ângulo {m.TailAngle:F1}, {Linha(l)}, pior separação {piorSep * 1000:F0} mm, faíscas {fx.TotalFaiscas - fa}, poeira {fx.TotalPoeira - po}, gasto {string.Join(" ", serie.Select(x => x.ToString("F4")))}, marcados {rb.RenderersMarcados} {rb.DiagnosticoMarcas()}, ponto {rb.PontoApoio:F2}");
                Conferir($"{k} {nome}: rabeta toca", l.tocando); Conferir($"{k} {nome}: ponto no asfalto", piorSep < .03f); Conferir($"{k} {nome}: desgaste cresce", serie.Zip(serie.Skip(1), (a, b) => b > a).All(x => x) && rb.Gasto < .5f); Conferir($"{k} {nome}: marca visível", rb.RenderersMarcados > 0); Conferir($"{k} {nome}: plástico não solta faísca", maisMetal >= .08f || fx.TotalFaiscas == fa);
                yield return Rodar(m, 3, 0f, 0f, 14f); float g = rb.Gasto; yield return Rodar(m, 30, 0f, 0f, 14f); Conferir($"{k} {nome}: desgaste para sem contato", Mathf.Approximately(g, rb.Gasto)); foreach (var (s, v) in conf.Reverse()) mo.Instalar(mo.Encontrar(s), "original"); yield return Rodar(m, 4, 0f, 0f, 10f);
                if (conf.Length > 0) { Conferir($"{k} {nome}: peça de fábrica não herdou ({rb.Gasto:F4})", Mathf.Abs(rb.Gasto - gastoFabrica) < .0005f); foreach (var (s, v) in conf) mo.Instalar(mo.Encontrar(s), v); yield return Rodar(m, 4, 0f, 0f, 10f); Conferir($"{k} {nome}: volta gasta", Mathf.Abs(rb.Gasto - g) < .0005f); foreach (var (s, v) in conf.Reverse()) mo.Instalar(mo.Encontrar(s), "original"); yield return Rodar(m, 4, 0f, 0f, 10f); } else gastoFabrica = rb.Gasto;
            }
            // 16: teletransporte no meio da raspagem
            yield return Rodar(m, 20, maxE, 0f, 16f); if (alcanca) Conferir($"{k} raspando antes do respawn", fx.Vivas > 0); m.ResetTo(base_ + Vector3.right * 40f, Quaternion.identity); base_ += Vector3.right * 40f; Preso(m); Passo(m, 0f, 0f, 0f); Conferir($"{k} respawn apaga tudo", fx.Vivas == 0 && !rp.Raspando); yield return null;
            // limite do desgaste
            for (int i = 0; i < 60; i++) rb.Raspou(60f, 1f, 1f); Conferir($"{k} desgaste tem teto", rb.Gasto <= 1f && m.TailAngle < 156f); yield return Rodar(m, 30, 0f, 0f, 5f); rb.Restaurar(); Conferir($"{k} reparo zera só este conjunto", rb.Gasto == 0f); yield return Rodar(m, 5, 0f, 0f, 5f);
        }
        static float gastoFabrica;
        static IEnumerable<(MotoSlot, string)[]> Traseiras(MotoMontagem mo)
        {
            yield return Array.Empty<(MotoSlot, string)>(); bool Tem(MotoSlot s, string v) { var x = mo.Encontrar(s); return x != null && x.variantes.Exists(y => y.id == v); }
            foreach (var v in new[] { "eliminador", "nenhuma" }) if (Tem(MotoSlot.Placa, v)) yield return new[] { (MotoSlot.Placa, v) }; if (Tem(MotoSlot.Rabeta, "nenhuma")) yield return new[] { (MotoSlot.Rabeta, "nenhuma") }; if (Tem(MotoSlot.Placa, "nenhuma") && Tem(MotoSlot.Rabeta, "nenhuma")) yield return new[] { (MotoSlot.Placa, "nenhuma"), (MotoSlot.Rabeta, "nenhuma") }; if (Tem(MotoSlot.Bagagem, "nenhuma")) yield return new[] { (MotoSlot.Bagagem, "nenhuma") };
        }

        static IEnumerator FotosRaspagem(MotoController m, int k)
        {
            Pista("asfalto", m); yield return Assentar(m); Preso(m); Piloto(true); luz.intensity = KxCicloDia.HoraFixa > 18.5f ? .15f : .6f; float maxE = (float)typeof(MotoController).GetField("pegLean", BF).GetValue(m); yield return Rodar(m, 30, 0f, 0f, 16f);
            void Cam(Vector3 o, Vector3 a, float f) { cam.transform.SetPositionAndRotation(m.transform.position + o, Quaternion.LookRotation(a - o)); cam.fieldOfView = f; luz.transform.position = m.transform.position + o + Vector3.up; }
            foreach (int s in new[] { 1, -1 }) { for (int i = 0; i < 40; i++) { Passo(m, maxE * s, 0f, 18f); var l = m.Raspagem.Ler(s > 0 ? MotoRaspagem.Peca.PedaleiraDireita : MotoRaspagem.Peca.PedaleiraEsquerda); var c = l.contato - m.transform.position; if (i < 34) Cam(new Vector3(2.4f * s, .8f, -2.6f), new Vector3(0, .5f, -.3f), 42f); else Cam(c + new Vector3(.62f * s, .16f, -.75f), c + new Vector3(0, .05f, -.15f), 40f); yield return null; if (i == 33 || i == 39) Pegar(); } }
            m.Rabeta.Restaurar(); for (int i = 0; i < 60; i++) { Passo(m, 0f, -1f, 16f); var c = m.Raspagem.Ler(MotoRaspagem.Peca.Rabeta).contato - m.transform.position; if (i < 50) Cam(new Vector3(2.6f, .9f, -2.4f), new Vector3(0, .7f, -.6f), 46f); else Cam(c + new Vector3(.8f, .22f, -.9f), c + new Vector3(0, .08f, 0), 42f); yield return null; if (i == 49 || i == 59) Pegar(); } Folha("raspagem_" + k + Arg("-kxNome", ""), 3);
            // evolução do desgaste vista parada, por baixo e por trás
            Piloto(false); luz.intensity = 3f; foreach (float g in new[] { 0f, .003f, .012f, .035f, .12f, .4f })
            { m.Rabeta.Restaurar(); typeof(RabetaDesgastavel).GetField("gasto", BF).SetValue(m.Rabeta, g); for (int i = 0; i < 40; i++) { Passo(m, 0f, 55f, 0f); var t = m.leanPivot.TransformPoint(m.Rabeta.PontoApoio) - m.transform.position; Cam(t + new Vector3(.42f, .10f, -.75f), t + new Vector3(0f, .04f, .03f), 40f); yield return null; } Pegar(); }
            Folha("desgaste_" + k + Arg("-kxNome", ""), 3); m.Rabeta.Restaurar(); luz.intensity = 2.5f;
        }
    }
}
