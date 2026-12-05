using System.IO;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Monta os modelos de moto que chegaram divididos em partes (arquivos grandes demais para copiar
    /// de uma vez): Honda CG 125 (pasta "Importar_CG") e CB500X, Twister 300 e S1000 RR
    /// (pasta "Importar_Motos/&lt;pasta da moto&gt;"), na raiz do projeto, fora de Assets.
    /// Quando o Unity abre ou recompila, as partes de cada moto são juntadas, conferidas (SHA-256)
    /// e postas em Assets/KxMotos/Resources/&lt;pasta da moto&gt;; depois as partes são apagadas.
    /// Se a moto já estiver no lugar, só apaga as partes.
    /// </summary>
    [InitializeOnLoad]
    static class KxImportarMotos
    {
        sealed class Item
        {
            public readonly string nome, partes, destino, sha256, guid, pastaGuid;
            public readonly long tamanho;
            public readonly int animacao;
            public Item(string nome, string partes, string destino, long tamanho, string sha256, string guid, int animacao, string pastaGuid)
            {
                this.nome = nome; this.partes = partes; this.destino = destino; this.tamanho = tamanho;
                this.sha256 = sha256; this.guid = guid; this.animacao = animacao; this.pastaGuid = pastaGuid;
            }
        }

        static readonly Item[] Itens =
        {
            new Item("Honda CG 125", "Importar_CG", "Assets/KxMotos/Resources/MotoCG/Honda CG 125.glb", 70265876, "aea2e039a53561cc79f64b2c34a2305ddecf7115a53927246fe29ea7736d8e1e", "5f62403162e04a96967b77711c69e431", 2, "33f4381376ee477d9d07b715be2fcc36"),
            new Item("Honda CB500X", "Importar_Motos/MotoCB500X", "Assets/KxMotos/Resources/MotoCB500X/Honda CB500X.glb", 31185264, "aa8cac45baa67affc13e6a7bdd9c1eb6241e6525ad29d569dc78a57412f5c7c9", "1380aa6699e942b1a8cbb4a07bb293f4", 0, "82385f898d144ba4b0e360ab4e637cc1"),
            new Item("Honda Twister 300", "Importar_Motos/MotoTwister", "Assets/KxMotos/Resources/MotoTwister/Honda Twister 300.glb", 38010216, "8dcbf1c36b6c861aac3164f9a9ad8e539acc94eed0bb83e34bab4e88b4370522", "9d77665155c147128f8af3ad1c854945", 0, "2efb197b936a44eca8596300d93cd953"),
            new Item("BMW S1000 RR", "Importar_Motos/MotoBMW", "Assets/KxMotos/Resources/MotoBMW/BMW S1000 RR.glb", 27701836, "d3e3061a65b84a0e22977318c257e26bc0c1405ea7007b540d24871837b0b505", "e0c0e12e155c43d8a94828f6709d5088", 0, "f89eecb39a504589884a7859712b748f"),
        };

        static string GlbMeta(string guid, int animacao) =>
            "fileFormatVersion: 2\nguid: " + guid + "\nScriptedImporter:\n  internalIDToNameTable: []\n  externalObjects: {}\n  serializedVersion: 2\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n  script: {fileID: 11500000, guid: 715df9372183c47e389bb6e19fbc3b52, type: 3}\n  editorImportSettings:\n    generateSecondaryUVSet: 0\n  importSettings:\n    nodeNameMethod: 1\n    animationMethod: " + animacao + "\n    generateMipMaps: 1\n    texturesReadable: 0\n    defaultMinFilterMode: 9729\n    defaultMagFilterMode: 9729\n    anisotropicFilterLevel: 1\n  instantiationSettings:\n    mask: -1\n    layer: 0\n    skinUpdateWhenOffscreen: 1\n    lightIntensityFactor: 1\n    sceneObjectCreation: 2\n  assetDependencies: []\n  reportItems: []\n";

        static string PastaMeta(string guid) =>
            "fileFormatVersion: 2\nguid: " + guid + "\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n";

        static KxImportarMotos() { EditorApplication.delayCall += MontarTodas; }

        static void MontarTodas()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            bool mudou = false;
            foreach (var it in Itens) mudou |= Montar(root, it);
            // apaga a pasta Importar_Motos quando ficar vazia
            string geral = Path.Combine(root, "Importar_Motos");
            try
            {
                if (Directory.Exists(geral) && Directory.GetFileSystemEntries(geral).Length == 0) Directory.Delete(geral);
            }
            catch (System.Exception) { }
            if (mudou) AssetDatabase.Refresh();
        }

        static bool Montar(string root, Item it)
        {
            string dir = Path.Combine(root, it.partes);
            if (!Directory.Exists(dir)) return false;
            string dst = Path.Combine(root, it.destino);
            try
            {
                if (!File.Exists(dst))
                {
                    var parts = Directory.GetFiles(dir, "parte*.bin");
                    System.Array.Sort(parts, System.StringComparer.Ordinal);
                    long total = 0;
                    foreach (var p in parts) total += new FileInfo(p).Length;
                    if (parts.Length == 0 || total != it.tamanho)
                    {
                        Debug.LogWarning("[KxMotos] " + it.nome + ": partes incompletas em " + dir + " (" + total + " de " + it.tamanho + " bytes).");
                        return false;
                    }
                    string tmp = Path.Combine(dir, "montando.tmp");
                    using (var o = File.Create(tmp))
                        foreach (var p in parts)
                            using (var i = File.OpenRead(p)) i.CopyTo(o);
                    string hash;
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                    using (var s = File.OpenRead(tmp))
                        hash = System.BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
                    if (hash != it.sha256)
                    {
                        Debug.LogWarning("[KxMotos] " + it.nome + ": arquivo montado não confere (SHA-256). Partes mantidas em " + dir);
                        File.Delete(tmp);
                        return false;
                    }
                    string pasta = Path.GetDirectoryName(dst);
                    if (!File.Exists(pasta + ".meta")) File.WriteAllText(pasta + ".meta", PastaMeta(it.pastaGuid));
                    Directory.CreateDirectory(pasta);
                    if (!File.Exists(dst + ".meta")) File.WriteAllText(dst + ".meta", GlbMeta(it.guid, it.animacao));
                    File.Move(tmp, dst);
                }
                Directory.Delete(dir, true);
                Debug.Log("[KxMotos] " + it.nome + " pronta em " + it.destino + ". Escolha no menu de pausa: MOTO.");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[KxMotos] " + it.nome + ": não deu para montar o arquivo (" + e.Message + ").");
                return false;
            }
        }
    }
}
