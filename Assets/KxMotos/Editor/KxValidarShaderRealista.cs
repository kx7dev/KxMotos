using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Compila o shader KxMotos/SuperficieRealista para Metal (iPhone) e Direct3D 11 (PC), nas combinações de
    /// palavras-chave que os materiais do mapa realmente usam (cada modo × sombras × luzes extras × decalque × névoa),
    /// e o shader do painel OLED das motos (KxMotos/PainelOLED, uma variante por tela). Falha se houver erro;
    /// avisos são listados.
    /// Lote: -executeMethod KxMotos.EditorTools.KxValidarShaderRealista.Batch → Logs/Visual/validacao_shader.txt
    /// </summary>
    public static class KxValidarShaderRealista
    {
        public static void Batch()
        {
            var sb = new StringBuilder();
            int erros = 0, avisos = 0, compiladas = 0;
            try
            {
                var sh = Shader.Find(KxVisualRealista.NomeShader);
                if (sh == null) throw new Exception("shader não encontrado");
                // palavras-chave dos materiais do mapa (cada combinação distinta)
                var combinacoes = new HashSet<string>();
                foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { KxInventarioVisual.PastaMapa }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (m != null && m.shader == sh) combinacoes.Add(string.Join(" ", m.shaderKeywords.OrderBy(k => k)));
                }
                var painel = Shader.Find("KxMotos/PainelOLED");
                if (painel == null) throw new Exception("shader KxMotos/PainelOLED não encontrado");
                var telasOled = new HashSet<string> { "KXO_XJ6_LCD", "KXO_XJ6_TACO", "KXO_CB500X", "KXO_TWISTER", "KXO_S1000RR", "KXO_BRUTALE", "KXO_AFRICA_TFT", "KXO_AFRICA_LCD", "KXO_DUCATI" };
                var optica = Shader.Find("KxMotos/Optica") ?? throw new Exception("shader KxMotos/Optica não encontrado");
                var lampadas = new HashSet<string>(new[] { "XJ6_FAROL", "CB500X_FAROL", "TWISTER_FAROL", "BMW_FAROL", "MV_FAROL", "AFRICA_FAROL", "DUCATI_FAROL", "XJ6_LANT", "CB500X_LANT", "TWISTER_LANT", "AFRICA_LANT",
                    "REFL", "BMW_TRAS", "MV_TRAS", "DUCATI_TRAS", "SETA_LAMPADA", "SETA_LED", "SETA_DUCATI", "SETA_HONDA", "SETA_FITA", "CURVA", "KIT_PROJ", "LANT_LED", "LANT_INT", "H4" }.Select(k => "KXL_" + k));
                // ciclo de dia e noite e vegetação
                var ceu = Shader.Find("KxMotos/CeuCiclo") ?? throw new Exception("shader KxMotos/CeuCiclo não encontrado");
                var veg = Shader.Find("KxMotos/Vegetacao") ?? throw new Exception("shader KxMotos/Vegetacao não encontrado");
                var grama = Shader.Find("KxMotos/GramaPerto") ?? throw new Exception("shader KxMotos/GramaPerto não encontrado");
                var combVeg = new HashSet<string>();
                foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { KxInventarioVisual.PastaMapa }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (m != null && m.shader == veg) combVeg.Add(string.Join(" ", m.shaderKeywords.OrderBy(k => k)));
                }
                if (combVeg.Count == 0) combVeg.Add("_ALPHATEST_ON");
                foreach (var (shader, combs) in new[] { (sh, combinacoes), (painel, telasOled), (optica, lampadas), (ceu, new HashSet<string> { "" }),
                                                        (veg, combVeg), (grama, new HashSet<string> { "" }) })
                {
                var dados = ShaderUtil.GetShaderData(shader);
                var sub = dados.GetSubshader(0);
                // PC: com o APV ligado (luz assada com oclusão do céu) as variantes PROBE_VOLUMES_L1 são as usadas no mapa
                string[] globaisPC = { "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_SHADOWS_SOFT", "_SCREEN_SPACE_OCCLUSION", "_DBUFFER_MRT3", "_CLUSTER_LIGHT_LOOP", "FOG_LINEAR", "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "_LIGHT_LAYERS", "PROBE_VOLUMES_L1" };
                string[] globaisIOS = { "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_SHADOWS_SOFT_LOW", "FOG_LINEAR", "_REFLECTION_PROBE_BLENDING" };
                var alvos = new (ShaderCompilerPlatform plat, BuildTarget bt, string[] globais, string nome)[]
                {
                    (ShaderCompilerPlatform.Metal, BuildTarget.iOS, globaisIOS, "Metal (iPhone)"),
                    (ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, globaisPC, "Direct3D (PC, com APV)"),
                    (ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, globaisPC.Where(k => k != "PROBE_VOLUMES_L1").ToArray(), "Direct3D (PC, outros mapas)"),
                };
                sb.AppendLine($"{shader.name}: {combs.Count} combinação(ões) de material; passes {sub.PassCount}");
                foreach (var alvo in alvos)
                {
                    int ok = 0;
                    for (int p = 0; p < sub.PassCount; p++)
                    {
                        var pass = sub.GetPass(p);
                        foreach (var comb in combs)
                        {
                            var kws = comb.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                            if (pass.Name == "ForwardLit") kws.AddRange(alvo.globais);
                            foreach (var tipo in new[] { ShaderType.Vertex, ShaderType.Fragment })
                            {
                                var r = pass.CompileVariant(tipo, kws.ToArray(), alvo.plat, alvo.bt, GraphicsTier.Tier1, true);
                                compiladas++;
                                if (!r.Success) erros++; else ok++;
                                foreach (var msg in r.Messages)
                                {
                                    // "variável possivelmente não inicializada" é aviso no FXC mas erro no DX12 (o editor usa DX12): conta como erro
                                    bool grave = msg.severity == ShaderCompilerMessageSeverity.Error || msg.message.Contains("uninitialized");
                                    if (grave) { erros++; sb.AppendLine($"ERRO {alvo.nome} {pass.Name} {tipo} [{comb}]: {msg.message} ({msg.file}:{msg.line})"); }
                                    else { avisos++; if (avisos < 40) sb.AppendLine($"aviso {alvo.nome} {pass.Name} {tipo}: {msg.message}"); }
                                }
                            }
                        }
                    }
                    sb.AppendLine($"{shader.name} — {alvo.nome}: {ok} programas compilados sem erro");
                }
                }
            }
            catch (Exception e) { sb.AppendLine("ERRO " + e); erros++; }
            sb.Insert(0, (erros == 0 ? "PASSOU" : "FALHOU") + $" — {compiladas} programas, {erros} erros, {avisos} avisos\n");
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/validacao_shader.txt", sb.ToString());
            Debug.Log("[KxVisual] " + sb);
            EditorApplication.Exit(erros == 0 ? 0 : 1);
        }
    }
}
