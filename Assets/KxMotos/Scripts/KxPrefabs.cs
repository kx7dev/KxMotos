using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Lista de modelos da Asset Store usados na cidade (árvores, plantas, casas).
    /// Preenchida automaticamente no editor por KxPrefabsLinker.
    /// </summary>
    public class KxPrefabs : ScriptableObject
    {
        public GameObject[] arvores;
        public GameObject[] plantas;
        public GameObject[] casas;

        static KxPrefabs cached;
        public static KxPrefabs Get()
        {
            if (cached == null) cached = Resources.Load<KxPrefabs>("KxPrefabs");
            return cached;
        }

        public static GameObject Pick(GameObject[] list, System.Random rnd)
        {
            if (list == null || list.Length == 0) return null;
            return list[rnd.Next(list.Length)];
        }
    }
}
