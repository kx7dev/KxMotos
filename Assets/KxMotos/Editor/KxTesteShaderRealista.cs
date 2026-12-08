using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Teste visual isolado do KxSuperficieRealista: um chão e um muro com materiais do mapa, sol e céu, e uma foto.
    /// Lote: -executeMethod KxMotos.EditorTools.KxTesteShaderRealista.Batch -kxMats "nome1,nome2" (materiais da pasta do mapa)
    /// Saída: Logs/Visual/teste_shader_*.png. Não salva cena nem altera materiais.
    /// </summary>
    public static class KxTesteShaderRealista
    {
        public static void Batch()
        {
            int code = 0;
            try
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-kxMats");
                var nomes = args[i + 1].Split(',');
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var sol = new GameObject("Sol").AddComponent<Light>();
                sol.type = LightType.Directional; sol.intensity = 1.6f; sol.shadows = LightShadows.Soft;
                sol.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
                var ceu = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Iluminacao/CeuDoMapa.mat");
                if (ceu != null) RenderSettings.skybox = ceu;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                DynamicGI.UpdateEnvironment();
                var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 500f;
                var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                Directory.CreateDirectory("Logs/Visual");
                foreach (var nome in nomes)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Material/" + nome + ".mat");
                    if (mat == null) { Debug.LogError("material não achado: " + nome); continue; }
                    var chao = GameObject.CreatePrimitive(PrimitiveType.Plane); chao.transform.localScale = new Vector3(6, 1, 6);
                    chao.GetComponent<Renderer>().sharedMaterial = mat;
                    var muro = GameObject.CreatePrimitive(PrimitiveType.Cube); muro.transform.position = new Vector3(0, 1.5f, 8); muro.transform.localScale = new Vector3(12, 3, 0.3f);
                    muro.GetComponent<Renderer>().sharedMaterial = mat;
                    cam.transform.SetPositionAndRotation(new Vector3(0, 1.7f, -3f), Quaternion.Euler(18f, 0, 0));
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    for (int k = 0; k < 3; k++) { if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render(); }
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes("Logs/Visual/teste_shader_" + nome.Replace(' ', '_') + ".png", tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(chao); UnityEngine.Object.DestroyImmediate(muro);
                }
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    
        /// <summary>
        /// Identifica materiais numa vista do mapa: abre a cena do mapa, põe a câmera numa pose e tira uma foto por material
        /// do objeto escolhido, trocando só aquele material por magenta. -kxObjeto Nome -kxPose "px,py,pz,ax,ay,az"
        /// </summary>
        public static void Identificar()
        {
            int code = 0;
            try
            {
                var args = Environment.GetCommandLineArgs();
                string obj = args[Array.IndexOf(args, "-kxObjeto") + 1];
                var v = Array.ConvertAll(args[Array.IndexOf(args, "-kxPose") + 1].Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
                EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
                var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                var pos = new Vector3(v[0], v[1], v[2]);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(v[3], v[4], v[5]) - pos));
                var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                var mag = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mag.SetColor("_BaseColor", Color.magenta);
                Renderer alvo = null;
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)) if (r.name == obj) { alvo = r; break; }
                var orig = alvo.sharedMaterials;
                Directory.CreateDirectory("Logs/Visual/identificar");
                int dep = Array.IndexOf(args, "-kxDepurar") >= 0 ? int.Parse(args[Array.IndexOf(args, "-kxDepurar") + 1]) : 0;
                var copias = new Material[orig.Length];
                for (int k = 0; k < orig.Length; k++) if (orig[k] != null) { copias[k] = new Material(orig[k]); if (copias[k].HasProperty("_KxDepurar")) copias[k].SetFloat("_KxDepurar", dep); }
                for (int k = -1; k < orig.Length; k++)
                {
                    var mats = dep > 0 ? (Material[])copias.Clone() : (Material[])orig.Clone();
                    if (k >= 0) { if (dep > 0) continue; mats[k] = mag; }
                    alvo.sharedMaterials = mats;
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    for (int w = 0; w < 4; w++) { if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render(); }
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    string nome = k < 0 ? "original" : k.ToString("00") + "_" + (orig[k] != null ? orig[k].name : "nulo");
                    File.WriteAllBytes("Logs/Visual/identificar/" + nome.Replace(' ', '_') + ".png", tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                }
                alvo.sharedMaterials = orig;
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    
        /// <summary>
        /// Mapa de IDs: troca todos os materiais da cena por cores únicas (unlit), renderiza a pose e diz qual
        /// renderer/submalha/material aparece em cada ponto da tela. -kxPose "..." -kxPontos "x,y;x,y" (0..1, origem embaixo)
        /// </summary>
        public static void MapaIds()
        {
            int code = 0;
            var sb = new System.Text.StringBuilder();
            try
            {
                var args = Environment.GetCommandLineArgs();
                var v = Array.ConvertAll(args[Array.IndexOf(args, "-kxPose") + 1].Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
                var pts = args[Array.IndexOf(args, "-kxPontos") + 1].Split(';');
                EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
                var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                var pos = new Vector3(v[0], v[1], v[2]);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(v[3], v[4], v[5]) - pos));
                var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                var req = new RenderPipeline.StandardRequest { destination = rt };
                void Render() { if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render(); }
                for (int k = 0; k < 3; k++) Render();
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                var tabela = new System.Collections.Generic.List<string>();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                {
                    var ms = r.sharedMaterials;
                    for (int k = 0; k < ms.Length; k++)
                    {
                        int id = tabela.Count + 1;
                        var lod = r.GetComponentInParent<LODGroup>();
                        string lodTxt = "";
                        if (lod != null) { var lods = lod.GetLODs(); for (int l = 0; l < lods.Length; l++) if (Array.IndexOf(lods[l].renderers, r) >= 0) lodTxt = " LOD" + l + " de " + lod.name; }
                        tabela.Add(r.name + " sub" + k + " = " + (ms[k] != null ? ms[k].name + " (" + ms[k].shader.name + ", fila " + ms[k].renderQueue + ")" : "nulo") + lodTxt);
                        var m = new Material(unlit);
                        m.SetColor("_BaseColor", new Color((id & 255) / 255f, ((id >> 8) & 255) / 255f, ((id >> 16) & 255) / 255f, 1));
                        if (ms[k] != null && ms[k].HasProperty("_Cutoff") && ms[k].IsKeywordEnabled("_ALPHATEST_ON")) { m.SetTexture("_BaseMap", ms[k].GetTexture("_BaseMap")); m.SetFloat("_AlphaClip", 1); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", ms[k].GetFloat("_Cutoff")); }
                        ms[k] = m;
                    }
                    r.sharedMaterials = ms;
                }
                QualitySettings.activeColorSpace.ToString();
                Render(); Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                foreach (var p in pts)
                {
                    var xy = Array.ConvertAll(p.Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
                    var c = (Color32)tex.GetPixel((int)(xy[0] * rt.width), (int)(xy[1] * rt.height));
                    int id = c.r | (c.g << 8) | (c.b << 16);
                    sb.AppendLine(p + " -> id " + id + ": " + (id >= 1 && id <= tabela.Count ? tabela[id - 1] : "(céu/fora)"));
                }
            }
            catch (Exception e) { sb.AppendLine("ERRO " + e); code = 1; }
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/mapa_ids.txt", sb.ToString());
            EditorApplication.Exit(code);
        }
    }
}
