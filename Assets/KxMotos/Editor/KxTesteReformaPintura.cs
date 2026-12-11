using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>Pintura, gravação e rede da oficina. -kxModo pintura | galeria | salvar</summary>
    public static partial class KxTesteReforma
    {
        static readonly int idCorT = Shader.PropertyToID("_BaseColor"), idRaspaT = Shader.PropertyToID("_Raspa");
        static Dictionary<(Renderer, int), string> Blocos(MotoController m)
        {
            var d = new Dictionary<(Renderer, int), string>(); var b = new MaterialPropertyBlock(); string[] ps = { "_Metallic", "_Smoothness", "_Verniz", "_Flocos", "_Candy", "_MapaMistura" };
            foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) for (int i = 0; i < r.sharedMaterials.Length; i++) { r.GetPropertyBlock(b, i); d[(r, i)] = b.HasColor(idCorT) ? b.GetColor(idCorT).ToString("F3") + string.Join(",", ps.Select(p => b.GetFloat(p).ToString("F2"))) : ""; }
            return d;
        }
        static readonly string[] Intocaveis = { "pneu", "tyre", "tire", "farol", "lanterna", "lente", "glass", "vidro", "painel", "disco", "corrente", "chain", "espelho", "parafuso", "borracha", "kxo_" };

        static IEnumerator Pintura(MotoController m, int k)
        {
            var c = m.GetComponent<MotoPersonalizacao>(); var mo = m.GetComponent<MotoMontagem>(); rel.AppendLine("  regiões: " + string.Join(" · ", c.Regioes.Select(r => r.nome + (r.lataria ? "*" : "") + " " + r.pecas.Count)));
            Conferir($"{k} tem tanque e lataria", c.TemLataria && c.Regioes.Exists(r => r.nome == "Tanque")); Conferir($"{k} pelo menos 4 regiões", c.Regioes.Count >= 4);
            foreach (var r in c.Regioes) foreach (var p in r.pecas) { string n = p.renderer.sharedMaterials[p.material].name.ToLowerInvariant(); Conferir($"{k} região {r.nome} sem material proibido ({n})", p.lataria || !Intocaveis.Any(n.Contains)); Conferir($"{k} {r.nome}: shader de moto ({n} {p.renderer.sharedMaterials[p.material].shader.name})", p.renderer.sharedMaterials[p.material].shader.name == "KxMotos/MotoRealista" || p.renderer.GetComponentInParent<PecaInstalada>() != null); }
            var antes = Blocos(m); var cores = new[] { new Color(.93f, .93f, .94f), new Color(.02f, .02f, .025f), new Color(.8f, .02f, .03f), new Color(.45f, .46f, .48f) }; int rev = c.Revisao;
            c.IniciarPrevia(); for (int a = 0; a < 8; a++) foreach (var r in c.Regioes) c.PintarRegiao(r, cores[a % 4], a); yield return Espera(3); var durante = Blocos(m); var pintaveis = new HashSet<(Renderer, int)>(c.Regioes.SelectMany(r => r.pecas).SelectMany(p => new[] { (p.renderer, p.material) }.Concat(p.outros == null ? new (Renderer, int)[0] : p.outros.Select(o => (o.renderer, o.material)))));
            Conferir($"{k} todas as regiões mudaram", pintaveis.All(x => durante[x] != "" && durante[x] != antes[x])); int vaz = durante.Count(x => !pintaveis.Contains(x.Key) && antes.TryGetValue(x.Key, out var v) && v != x.Value && x.Key.Item1.GetComponentInParent<CaboFlexivel>() == null); Conferir($"{k} nada fora das regiões mudou ({vaz})", vaz == 0); Conferir($"{k} prévia não grava nem vai para a sala", c.EmPrevia && c.Revisao == rev);
            c.CancelarPrevia(); yield return Espera(3); Conferir($"{k} cancelar devolve tudo", Blocos(m).All(x => !antes.TryGetValue(x.Key, out var v) || v == x.Value));
            // aplica, retira e volta a peça: a pintura continua
            c.IniciarPrevia(); foreach (var r in c.Regioes) c.PintarRegiao(r, new Color(.1f, .5f, .2f), 3); c.Confirmar(); yield return Espera(2); var pint = Blocos(m); foreach (var s in mo.Slots.ToList()) { if (s.variantes.Exists(v => v.id == "nenhuma")) { mo.Instalar(s, "nenhuma"); yield return Espera(2); } } foreach (var s in mo.Slots.ToList()) mo.Instalar(s, "original"); foreach (var s in mo.Slots.ToList()) mo.Instalar(s, "original"); yield return Espera(4);
            var volta = Blocos(m); int dif = pint.Count(x => x.Key.Item1 != null && x.Value != "" && volta.TryGetValue(x.Key, out var v) && v != x.Value); Conferir($"{k} pintura sobrevive a retirar e reinstalar ({dif})", dif == 0);
            // desgaste e pintura não se apagam
            typeof(RabetaDesgastavel).GetField("gasto", BF).SetValue(m.Rabeta, .03f); yield return Espera(8); var b = new MaterialPropertyBlock(); int Marcados() { int n = 0; foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>()) for (int i = 0; i < r.sharedMaterials.Length; i++) { r.GetPropertyBlock(b, i); if (b.HasVector(idRaspaT) && b.GetVector(idRaspaT).x > 0f) n++; } return n; }
            int m0 = Marcados(); foreach (var r in c.Regioes) c.PintarRegiao(r, Color.red, 2); yield return Espera(4); Conferir($"{k} repintar não tira as marcas ({m0} → {Marcados()})", m0 > 0 && Marcados() >= m0); m.Rabeta.Restaurar(); yield return Espera(4); Conferir($"{k} reparar tira as marcas e mantém a tinta", Marcados() == 0 && c.Pecas.Where(p => p.regiao == "Tanque").All(p => { p.renderer.GetPropertyBlock(b, p.material); return b.GetColor(idCorT).r > .9f; }));
            c.RestaurarTudo(); yield return Espera(4); Conferir($"{k} restaurar limpa tudo", Blocos(m).All(x => x.Value == ""));
        }

        static IEnumerator Galeria(MotoController m, int k)
        {
            Pista("asfalto", m); var rp = pista.GetComponent<Renderer>(); rp.sharedMaterial.SetTexture("_BaseMap", null); rp.sharedMaterial.SetColor("_BaseColor", new Color(.10f, .10f, .105f)); yield return Assentar(m); Preso(m); luz.intensity = KxCicloDia.HoraFixa > 18.5f ? 1.2f : 0f; var c = m.GetComponent<MotoPersonalizacao>(); var mo = m.GetComponent<MotoMontagem>(); mo.RestaurarTudo(); if (mo.Encontrar(MotoSlot.Bagagem) != null && k == 7) mo.Instalar(mo.Encontrar(MotoSlot.Bagagem), "nenhuma");
            void R(string n, Color cor, int a) { foreach (var r in c.Regioes) if (r.nome.StartsWith(n)) c.PintarRegiao(r, cor, a); }
            var trajes = new System.Action[] { () => { }, () => { c.PintarCarroceria(new Color(.90f, .90f, .92f), 4); R("Rodas", new Color(.72f, .53f, .20f), 5); R("Retrovisores", new Color(.05f, .05f, .05f), 1); }, () => { c.PintarCarroceria(new Color(.02f, .16f, .62f), 3); R("Frente · plást", new Color(.04f, .04f, .045f), 1); R("Banco", new Color(.20f, .12f, .07f), 0); }, () => { c.PintarCarroceria(new Color(.035f, .035f, .038f), 0); R("Rodas", new Color(.75f, .02f, .02f), 2); R("Garfo", new Color(.80f, .58f, .16f), 5); R("Rabeta", new Color(.75f, .02f, .02f), 2); }, () => { c.PintarCarroceria(new Color(.62f, .02f, .05f), 7); R("Paralama", new Color(.62f, .02f, .05f), 7); R("Frente", new Color(.62f, .02f, .05f), 7); R("Carenagem", new Color(.62f, .02f, .05f), 7); R("Rabeta", new Color(.62f, .02f, .05f), 7); R("Aletas", new Color(.62f, .02f, .05f), 7); }, () => c.PintarCarroceria(new Color(.9f, .9f, .9f), 6) };
            foreach (var t in trajes) { c.RestaurarTudo(); if (k == 7) mo.Instalar(mo.Encontrar(MotoSlot.Bagagem), "nenhuma"); t(); for (int i = 0; i < 25; i++) { Passo(m, 0f, 0f, 0f); Ver(m, new Vector3(1.9f, 1.15f, 1.75f), new Vector3(0, .60f, 0), 38f); yield return null; } Pegar(); }
            Folha("galeria_" + k + Arg("-kxNome", ""), 3); c.RestaurarTudo();
        }

        /// <summary>Troca de moto, respawn, regravação e cópia remota pela mesma mensagem da sala.</summary>
        static IEnumerator Salvar(MotoController m, int k)
        {
            var mo = m.GetComponent<MotoMontagem>(); var c = m.GetComponent<MotoPersonalizacao>(); var quer = new Dictionary<MotoSlot, string>(); string Assin(MotoController x) => string.Join("|", x.GetComponent<MotoMontagem>().Slots.Select(s => s.tipo + ":" + s.exibida + (s.suprimida ? "!" : ""))) + "#" + string.Join("|", Visiveis(x).Select(r => r.name).OrderBy(n => n, System.StringComparer.Ordinal));
            string Cores(MotoController x) => string.Join("|", x.GetComponent<MotoPersonalizacao>().CapturarCores().OrderBy(z => z.chave).Select(z => $"{z.chave}:{z.cor}:{z.acabamento}:{z.pintada}"));
            foreach (var s in mo.Slots.ToList()) { var op = s.variantes.Where(v => v.id != "original" && v.id != "nenhuma" && mo.Compativel(s, v.id)).Select(v => v.id).FirstOrDefault() ?? s.variantes[0].id; mo.Instalar(s, op); yield return Espera(2); }
            int a = 0; c.IniciarPrevia(); foreach (var r in c.Regioes) c.PintarRegiao(r, Color.HSVToRGB(a * .13f % 1f, .8f, .6f), a++ % 8); c.Confirmar(); yield return Espera(30); typeof(RabetaDesgastavel).GetField("gasto", BF).SetValue(m.Rabeta, .0311f); yield return Espera(40); string as0 = Assin(m), co0 = Cores(m); mo.GravarAgora(); c.GravarAgora(); rel.AppendLine("  " + as0.Split('#')[0]);
            // cópia remota: serializa, lê, aplica
            var cfg = ConfiguracaoMoto.Capturar(m, k); var bytes = cfg.Serializar(); Conferir($"{k} pacote lido de volta ({bytes.Length} bytes, formato {bytes[0]})", ConfiguracaoMoto.TentarLer(bytes, out var lida) && lida.cores.Count == cfg.cores.Count && cfg.montagens.TrueForAll(x => lida.montagens.Exists(y => y.slot == x.slot && y.variante == x.variante) || KxKitsLuz.EhLuz((MotoSlot)x.slot) && x.variante == "original")); var am = KxGame.Instance.BuildRemoteBike(k, out var ri, out _, out _); am.transform.position = m.transform.position + Vector3.right * 3f; yield return Espera(5); lida.Aplicar(am); am.ReadNet(new MotoNet { rot = Quaternion.identity, pos = am.transform.position, gastoRabeta = .0311f, flags = 4 }); yield return Espera(45);
            Conferir($"{k} montagem remota igual", Assin(am).Split('#')[0] == as0.Split('#')[0]); Conferir($"{k} cores remotas iguais", Cores(am) == co0); Conferir($"{k} desgaste remoto", Mathf.Abs(am.Rabeta.Gasto - .0311f) < .0001f && am.Rabeta.RenderersMarcados > 0);
            bool corrompido = true; var rg = new System.Random(k); for (int i = 0; i < 300; i++) { var z = (byte[])bytes.Clone(); for (int j = 0; j < 3; j++) z[rg.Next(z.Length)] = (byte)rg.Next(256); try { ConfiguracaoMoto.TentarLer(z, out _); } catch (System.Exception e) { corrompido = false; rel.AppendLine("  " + e); break; } } Conferir($"{k} pacote corrompido não derruba", corrompido);
            KxAcabamentoMoto.Liberar(new[] { am.gameObject }); Object.Destroy(am.gameObject); yield return Espera(3); Conferir($"{k} a moto local não perdeu material", Visiveis(m).All(r => r.sharedMaterials.All(x => x != null)));
            // respawn e troca de moto
            m.ResetTo(m.transform.position, m.transform.rotation); yield return Espera(5); Conferir($"{k} respawn mantém", Assin(m) == as0 && Cores(m) == co0); yield return Trocar(k == 0 ? 3 : 0); yield return Trocar(k); m = KxGame.Instance.LocalMoto; yield return Espera(45); string as1 = Assin(m); Conferir($"{k} troca de moto mantém peças", as1.Split('#')[0] == as0.Split('#')[0]); Conferir($"{k} troca de moto mantém cores", Cores(m) == co0); Conferir($"{k} troca de moto mantém desgaste ({m.Rabeta.Gasto:F4})", Mathf.Abs(m.Rabeta.Gasto - .0311f) < .0002f);
            // save antigo com variante que saiu
            mo = m.GetComponent<MotoMontagem>(); mo.RestaurarTudo(); m.GetComponent<MotoPersonalizacao>().RestaurarTudo(); m.Rabeta.Restaurar(); yield return Espera(20); mo.GravarAgora(); string chave = (string)typeof(MotoMontagem).GetField("chaveMontagem", BF).GetValue(mo); PlayerPrefs.SetString(chave, "{\"versao\":1,\"montagens\":[{\"slot\":3,\"variante\":\"compacta\"},{\"slot\":4,\"variante\":\"placa_curta\"},{\"slot\":2,\"variante\":\"nao_existe\"},{\"slot\":99,\"variante\":\"x\"}]}"); yield return Trocar(k == 0 ? 3 : 0); yield return Trocar(k); mo = KxGame.Instance.LocalMoto.GetComponent<MotoMontagem>(); var pl = mo.Encontrar(MotoSlot.Placa); Conferir($"{k} save antigo migra", (mo.Encontrar(MotoSlot.Rabeta)?.instalada ?? "original") == "original" && (pl == null || pl.instalada == (k == 9 ? "original" : "eliminador")) && (mo.Encontrar(MotoSlot.Frente)?.instalada ?? "original") == "original"); mo.RestaurarTudo(); yield return Espera(20); mo.GravarAgora();
            if (k == Motos[0])
            {
                // ir e voltar entre duas motos não pode deixar material nem malha para trás
                int o1 = k == 0 ? 3 : 0; yield return Trocar(o1); yield return Trocar(k); yield return Espera(20); Resources.UnloadUnusedAssets(); yield return Espera(20); Dictionary<string, int> Conta() => Resources.FindObjectsOfTypeAll<Material>().GroupBy(x => x.name + " [" + (x.shader ? x.shader.name : "-") + "]").ToDictionary(g => g.Key, g => g.Count()); var n0 = Conta(); int a0 = Resources.FindObjectsOfTypeAll<Material>().Length, b0 = Resources.FindObjectsOfTypeAll<Mesh>().Length, c0_ = KxAcabamentoMoto.Criados; for (int i = 0; i < 4; i++) { yield return Trocar(o1); yield return Trocar(k); } yield return Espera(20); int a1 = Resources.FindObjectsOfTypeAll<Material>().Length, b1 = Resources.FindObjectsOfTypeAll<Mesh>().Length; rel.AppendLine($"  8 trocas de moto: materiais {a0}→{a1}, malhas {b0}→{b1}, criados {c0_}→{KxAcabamentoMoto.Criados}"); var n1 = Conta(); rel.AppendLine("    sobraram: " + string.Join(", ", n1.Where(x => x.Value > (n0.TryGetValue(x.Key, out var q) ? q : 0)).OrderByDescending(x => x.Value - (n0.TryGetValue(x.Key, out var q) ? q : 0)).Take(40).Select(x => x.Key + " +" + (x.Value - (n0.TryGetValue(x.Key, out var q) ? q : 0))))); Conferir($"{k} trocar de moto não vaza material", a1 <= a0 + 8 && KxAcabamentoMoto.Criados <= c0_ + 2);
            }
            // estabilidade: 30 trocas não acumulam objetos nem materiais
            m = KxGame.Instance.LocalMoto; yield return Espera(40); int Obj() => m.GetComponentsInChildren<Transform>(true).Length; int Mat() => Resources.FindObjectsOfTypeAll<Material>().Length; int Mal() => Resources.FindObjectsOfTypeAll<Mesh>().Length; IEnumerator Ciclo(int n) { for (int i = 0; i < n; i++) { foreach (var s in mo.Slots.ToList()) { mo.Prever(s, s.variantes[(i + 1) % s.variantes.Count].id); } mo.CancelarPrevia(); yield return Espera(1); } } yield return Ciclo(mo.Slots.Max(s => s.variantes.Count) + 1); yield return Espera(40); int o0 = Obj(), t0 = Mat(), h0 = Mal(); yield return Ciclo(24); yield return Espera(40); rel.AppendLine($"  24 ciclos de prévia: objetos {o0}→{Obj()}, materiais {t0}→{Mat()}, malhas {h0}→{Mal()}"); Conferir($"{k} prévias não acumulam", Obj() <= o0 + 2 && Mat() <= t0 + 4 && Mal() <= h0 + 4);
        }
    }
}
