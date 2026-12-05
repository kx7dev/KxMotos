using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>Liga os modelos da Asset Store ao jogo (cria Resources/KxPrefabs.asset).</summary>
    [InitializeOnLoad]
    public static class KxPrefabsLinker
    {
        const string AssetPath = "Assets/KxMotos/Resources/KxPrefabs.asset";

        static readonly string[] Arvores =
        {
            "Assets/R3DWorks/Free/URP_RiversidePlants/Trees/Prefabs/birch_big_002.prefab",
            "Assets/R3DWorks/Free/URP_RiversidePlants/Trees/Prefabs/birch_medium_001.prefab",
            "Assets/R3DWorks/Free/URP_RiversidePlants/Trees/Prefabs/birch_small_001.prefab",
        };
        static readonly string[] Plantas =
        {
            "Assets/R3DWorks/Free/URP_RiversidePlants/Plants/Prefabs/CommonReed.prefab",
            "Assets/R3DWorks/Free/URP_RiversidePlants/Plants/Prefabs/DandelionOnlyLeaves.prefab",
        };
        static readonly string[] Casas =
        {
            "Assets/ALP_Assets/country house01/Prefabs/House_Prefab.prefab",
            "Assets/ALP_Assets/country house01/Prefabs/House_Green_Prefab.prefab",
        };

        static KxPrefabsLinker() => EditorApplication.delayCall += Link;

        [MenuItem("KxMotos/Atualizar modelos da Asset Store")]
        public static void Link()
        {
            var so = AssetDatabase.LoadAssetAtPath<KxMotos.KxPrefabs>(AssetPath);
            bool created = false;
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<KxMotos.KxPrefabs>();
                created = true;
            }
            so.arvores = Load(Arvores);
            so.plantas = Load(Plantas);
            so.casas = Load(Casas);
            if (created) AssetDatabase.CreateAsset(so, AssetPath);
            EditorUtility.SetDirty(so);
            AssetDatabase.SaveAssets();
        }

        static GameObject[] Load(string[] paths)
        {
            var list = new List<GameObject>();
            foreach (var p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) list.Add(go);
            }
            return list.ToArray();
        }
    }
}
