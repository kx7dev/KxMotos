using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// "Luz assada" do mapa Projeto Grau 2 que funciona com o ciclo de dia e noite (KxCicloDia):
    /// Adaptive Probe Volumes (APV) com OCLUSÃO DO CÉU. O bake guarda, em sondas espalhadas pelo mapa (a cada 4,5 m perto da
    /// geometria), o quanto cada ponto enxerga do céu — ruas estreitas, becos, embaixo de marquises e de árvores recebem
    /// menos luz do céu, paredes viradas para prédios ficam mais escuras. No jogo a cor e a força do céu mudam com a hora
    /// (a luz ambiente que o KxCicloDia recalcula) e a oclusão assada multiplica isso: de dia, ao pôr do sol e à noite.
    /// Também vale para a moto e o piloto (passando à sombra de um prédio, escurecem junto).
    ///
    /// O que a ferramenta faz na cena do mapa:
    ///  - tira o lightmap antigo (bake incompleto: 496 de 3.218 objetos, assado com céu de dia, que ficava claro à noite);
    ///    os objetos passam a receber luz das sondas (Receive GI = Light Probes);
    ///  - cria "KxLuzAssada" (Probe Volume local cobrindo a cidade) e o conjunto de bake KxLuzAssada_APV;
    ///  - assa SÓ sondas (nada de lightmap) com as luzes da cena desligadas (o sol e a lua são em tempo real);
    ///  - liga o APV no PC_RPAsset (o celular continua sem: Mobile_RPAsset usa só a luz ambiente).
    /// Lote (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxLuzAssada.Batch -logFile &lt;log&gt;
    /// Resultado em Logs/Visual/luz_assada.txt.
    /// </summary>
    public static class KxLuzAssada
    {
        const string PastaIluminacao = "Assets/KxMotos/Maps/ProjetoGrau2/Iluminacao";
        const string CaminhoSet = PastaIluminacao + "/KxLuzAssada_APV.asset";
        const string CaminhoLighting = PastaIluminacao + "/KxLuzAssada.lighting";
        const string CaminhoPC = "Assets/Settings/PC_RPAsset.asset";
        const float DistanciaSondas = 4.5f;    // metros entre sondas perto da geometria (3 m deu 6,2 milhões de sondas e 350 MB)
        static readonly StringBuilder rel = new StringBuilder();
        static readonly List<(Light l, bool on)> luzes = new List<(Light, bool)>();
        static DateTime inicio;
        static double proximoLog;

        public static void Batch()
        {
            try
            {
                if (!Preparar()) { Fim(1); return; }
                inicio = DateTime.Now;
                if (!AdaptiveProbeVolumes.BakeAsync()) { rel.AppendLine("ERRO: o bake do APV não começou (ver o log do Unity)"); Fim(1); return; }
                rel.AppendLine("bake iniciado " + inicio.ToString("HH:mm:ss"));
                EditorApplication.update += Esperar;
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO: " + e); Fim(1); }
        }

        static bool Preparar()
        {
            // 1. APV ligado no URP do PC (o pipeline é recriado na próxima renderização)
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(CaminhoPC);
            var so = new SerializedObject(pc);
            so.FindProperty("m_LightProbeSystem").intValue = (int)LightProbeSystem.ProbeVolumes;
            so.FindProperty("m_ProbeVolumeSHBands").intValue = 1;   // L1
            so.FindProperty("m_SupportProbeVolumeGPUStreaming").boolValue = true;   // só as células perto da câmera ficam na GPU
            so.FindProperty("m_SupportProbeVolumeDiskStreaming").boolValue = true;  // e só elas são lidas do disco
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pc);
            int nivelPC = Array.IndexOf(QualitySettings.names, "PC");
            if (nivelPC >= 0) QualitySettings.SetQualityLevel(nivelPC, true);
            rel.AppendLine($"qualidade={QualitySettings.names[QualitySettings.GetQualityLevel()]} pipeline={(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "-")}");

            // 2. cena do mapa
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            SceneManager_SetActive(cena);
            foreach (var r0 in cena.GetRootGameObjects()) if (r0.name == "KxLuzAssada") Object.DestroyImmediate(r0);

            // lightmap antigo fora (os arquivos são movidos para fora do projeto pelo processo de integração)
            rel.AppendLine($"lightmap antigo: {LightmapSettings.lightmaps.Length} texturas, LightingData={(Lightmapping.lightingDataAsset != null ? AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset) : "-")}");
            Lightmapping.lightingDataAsset = null;

            // configurações de bake só para as sondas (amostras moderadas: só há céu, sem luzes assadas)
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(CaminhoLighting);
            if (ls == null) { ls = new LightingSettings { name = "KxLuzAssada" }; AssetDatabase.CreateAsset(ls, CaminhoLighting); }
            ls.bakedGI = true; ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.directSampleCount = 32; ls.indirectSampleCount = 256; ls.environmentSampleCount = 256;
            ls.lightProbeSampleCountMultiplier = 1; ls.maxBounces = 2;
            ls.ao = false;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;

            // 3. objetos: recebem luz das sondas; as luzes da cena ficam fora do bake
            var renderers = cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            int contribuem = 0;
            var limites = new Bounds(); bool tem = false;
            foreach (var r in renderers)
            {
                var fl = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((fl & StaticEditorFlags.ContributeGI) == 0) continue;
                contribuem++;
                r.receiveGI = ReceiveGI.LightProbes;
                var b = r.bounds;
                if (b.size.x > 1500f || b.size.z > 1500f || !r.enabled || !r.gameObject.activeInHierarchy) continue;   // mar/planos enormes não definem a área
                if (!tem) { limites = b; tem = true; } else limites.Encapsulate(b);
            }
            foreach (var l in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)))
            {
                luzes.Add((l, l.enabled));
                l.enabled = false;
            }
            rel.AppendLine($"renderers={renderers.Length} contribuemGI={contribuem} luzesDesligadasNoBake={luzes.Count}");

            // 4. volume local cobrindo a cidade: na altura, do fundo do mar raso (-25 m) até 110 m (os prédios mais altos;
            //    acima disso não passa ninguém e não precisa de sonda fina)
            limites.Expand(new Vector3(20f, 0f, 20f));
            Vector3 min = limites.min, max = limites.max;
            min.y = Mathf.Max(min.y, -25f); max.y = Mathf.Min(max.y + 10f, 110f);
            limites.SetMinMax(min, max);
            var go = new GameObject("KxLuzAssada");
            SceneManager_Move(go, cena);
            go.transform.position = limites.center;
            var pv = go.AddComponent<ProbeVolume>();
            pv.mode = ProbeVolume.Mode.Local;
            pv.size = limites.size;
            pv.fillEmptySpaces = false;
            pv.overrideRendererFilters = true;
            pv.minRendererVolumeSize = 2f;      // placas, fios e lixo pequeno não forçam sondas finas
            rel.AppendLine($"volume centro={limites.center} tamanho={limites.size}");

            // 5. conjunto de bake com oclusão do céu
            var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(CaminhoSet);
            string guidCena = AssetDatabase.AssetPathToGUID(KxInventarioVisual.CenaMapa);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>();
                set.name = "KxLuzAssada_APV";
                AssetDatabase.CreateAsset(set, CaminhoSet);
            }
            set.simplificationLevels = 3;                     // células de 27 tijolos
            set.minDistanceBetweenProbes = DistanciaSondas;   // tijolo mínimo de 13,5 m (sondas a cada 4,5 m)
            set.minRendererVolumeSize = 2f;
            set.skyOcclusion = true;
            set.skyOcclusionBakingSamples = 1024;
            set.skyOcclusionBakingBounces = 2;
            set.skyOcclusionAverageAlbedo = .45f;             // cidade: asfalto e reboco escuros
            set.skyOcclusionBackFaceCulling = false;
            set.skyOcclusionShadingDirection = false;
            if (!set.sceneGUIDs.Contains(guidCena)) set.TryAddScene(guidCena);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            rel.AppendLine($"set={CaminhoSet} cenas={set.sceneGUIDs.Count}");

            // o pipeline precisa existir (com o APV ligado) antes do bake: uma renderização força a criação
            var camGo = new GameObject("tmpCam"); var cam = camGo.AddComponent<Camera>();
            var rt = new RenderTexture(64, 64, 24); cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            Object.DestroyImmediate(camGo); rt.Release();
            rel.AppendLine($"APV inicializado={ProbeReferenceVolume.instance.isInitialized}");
            return ProbeReferenceVolume.instance.isInitialized;
        }

        static void SceneManager_SetActive(UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.SetActiveScene(s);
        static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);

        static void Esperar()
        {
            if (AdaptiveProbeVolumes.isRunning)
            {
                if (EditorApplication.timeSinceStartup >= proximoLog) { proximoLog = EditorApplication.timeSinceStartup + 30; Debug.Log($"[KxLuzAssada] assando... {(DateTime.Now - inicio).TotalMinutes:0.0} min"); }
                return;
            }
            EditorApplication.update -= Esperar;
            try
            {
                var cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                foreach (var (l, on) in luzes) if (l != null) l.enabled = on;
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                AssetDatabase.SaveAssets();
                var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(CaminhoSet);
                rel.AppendLine($"bake terminou em {(DateTime.Now - inicio).TotalMinutes:0.0} min; céu ocluído={set.skyOcclusion}");
                // tamanho dos dados assados
                long bytes = 0; var arqs = new List<string>();
                foreach (var g in AssetDatabase.FindAssets("", new[] { PastaIluminacao }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (!p.Contains("KxLuzAssada")) continue;
                    var fi = new FileInfo(p); if (!fi.Exists) continue;
                    bytes += fi.Length; arqs.Add($"{p} {fi.Length / 1024} KB");
                }
                foreach (var d in Directory.GetDirectories(PastaIluminacao))
                    foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta")))
                    { var fi = new FileInfo(f); bytes += fi.Length; arqs.Add($"{f} {fi.Length / 1024} KB"); }
                foreach (var a in arqs) rel.AppendLine("  " + a);
                rel.AppendLine($"dados: {bytes / (1024f * 1024f):0.0} MB");
                Fim(0);
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO: " + e); Fim(1); }
        }

        static void Fim(int codigo)
        {
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/luz_assada.txt", rel.ToString());
            Debug.Log("[KxLuzAssada]\n" + rel);
            EditorApplication.Exit(codigo);
        }
    }
}
