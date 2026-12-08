using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Ajustes do renderizador URP para o visual realista (reprodutível; pode rodar de novo):
    ///  - PC_Renderer: decalques (Decal Renderer Feature, técnica DBuffer: cor + normal + máscara, até 150 m,
    ///    com Decal Layers para os decalques do mapa não caírem na moto e no piloto) e SSAO mais forte
    ///    (sombra de contato nas quinas, sob carros, meio-fio).
    ///  - Mobile_Renderer: nada de decalque e nada de SSAO (o iPhone continua leve).
    /// Lote: -executeMethod KxMotos.EditorTools.KxConfigurarRender.Batch -quit
    /// </summary>
    public static class KxConfigurarRender
    {
        const string PC = "Assets/Settings/PC_Renderer.asset";
        const string PCAsset = "Assets/Settings/PC_RPAsset.asset";

        [MenuItem("KxMotos/Visual/Configurar renderizador (decalques e SSAO)", priority = 11)]
        public static void Rodar()
        {
            var dados = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PC);
            if (dados == null) throw new Exception("PC_Renderer não encontrado");

            // ---- decalques
            var decal = dados.rendererFeatures.OfType<DecalRendererFeature>().FirstOrDefault();
            if (decal == null)
            {
                decal = ScriptableObject.CreateInstance<DecalRendererFeature>();
                decal.name = "Decalques (KxMotos)";
                AssetDatabase.AddObjectToAsset(decal, dados);
                dados.rendererFeatures.Add(decal);
                var so = new SerializedObject(dados);
                var mapa = so.FindProperty("m_RendererFeatureMap");
                mapa.arraySize++;
                // o mapa guarda o localId de cada feature (o URP confere na validação)
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(decal, out string _, out long id);
                mapa.GetArrayElementAtIndex(mapa.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var sd = new SerializedObject(decal);
            sd.FindProperty("m_Settings.technique").intValue = 1;                       // DBuffer
            sd.FindProperty("m_Settings.maxDrawDistance").floatValue = 150f;
            sd.FindProperty("m_Settings.decalLayers").boolValue = true;
            sd.FindProperty("m_Settings.dBufferSettings.surfaceData").intValue = 2;      // cor + normal + máscara (MAOS)
            sd.ApplyModifiedPropertiesWithoutUndo();
            decal.SetActive(true);

            // ---- SSAO (já existia no PC_Renderer): mais presença, raio de escala de rua
            var ssao = dados.rendererFeatures.FirstOrDefault(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            if (ssao != null)
            {
                var ss = new SerializedObject(ssao);
                ss.FindProperty("m_Settings.Intensity").floatValue = 0.85f;
                ss.FindProperty("m_Settings.Radius").floatValue = 0.4f;
                ss.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.2f;
                ss.FindProperty("m_Settings.Samples").intValue = 1;          // médio
                ss.FindProperty("m_Settings.BlurQuality").intValue = 0;      // alto
                ss.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(dados);

            // ---- URP do PC: Rendering Layers ligados (Decal Layers precisam)
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PCAsset);
            if (urp != null)
            {
                var su = new SerializedObject(urp);
                var p = su.FindProperty("m_SupportsLightLayers");
                if (p != null) p.boolValue = true;
                su.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[KxVisual] PC_Renderer: decalques DBuffer (150 m, Decal Layers) e SSAO 0,85 / 0,4 m.");
        }

        public static void Batch()
        {
            int code = 0;
            try { Rodar(); } catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
