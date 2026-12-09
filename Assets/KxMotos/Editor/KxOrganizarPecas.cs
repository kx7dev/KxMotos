using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Mantém fontes e candidatos recusados fora do Resources. Preserva GUIDs e todos os arquivos.</summary>
    public static class KxOrganizarPecas
    {
        const string Base="Assets/KxMotos/Resources/Pecas/",Arquivo="Assets/KxMotos/Art/OficinaReferencias/";
        public static void Batch()
        {
            try{Executar();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Mover(string de,string para)
        {
            if(!File.Exists(de)&&!Directory.Exists(de))return;if(File.Exists(para)||Directory.Exists(para))para=AssetDatabase.GenerateUniqueAssetPath(para);
            string pai=Path.GetDirectoryName(para);if(!Directory.Exists(pai)){Directory.CreateDirectory(pai);AssetDatabase.Refresh();}string erro=AssetDatabase.MoveAsset(de,para);if(!string.IsNullOrEmpty(erro))throw new IOException(erro);
        }
        static void Executar()
        {
            Mover(Base+"Origem",Arquivo+"Origem");Mover(Base+"origem.json",Arquivo+"origem.json");
            foreach(string file in Directory.GetFiles(Base+"Modelos","*.prefab"))
            {string id=Path.GetFileNameWithoutExtension(file);if(id.StartsWith("escape_",StringComparison.Ordinal)||id=="rabeta_sa300"||id=="bolha_spedy")Mover(file.Replace('\\','/'),Arquivo+"Candidatos/"+Path.GetFileName(file));}
            var entradas=new List<string>();
            for(int tipo=0;tipo<6;tipo++){var p=MotoOficinaPerfil.Para(tipo);if(p==null)throw new InvalidDataException("Perfil ausente");entradas.Add(AssetDatabase.GetAssetPath(p));foreach(var e in p.encaixes)entradas.Add("Assets/KxMotos/Resources/"+e.recurso+".prefab");}
            foreach(string p in Directory.GetFiles(Base+"Modelos","*.prefab"))entradas.Add(p.Replace('\\','/'));
            var usados=new HashSet<string>(AssetDatabase.GetDependencies(entradas.ToArray(),true));long bytes=0;int total=0;
            foreach(string pasta in new[]{"Encaixes","Preparadas","Malhas","MalhasRua","Materiais","MateriaisRua"})
            foreach(string path in Directory.GetFiles(Base+pasta))
            {
                if(path.EndsWith(".meta",StringComparison.Ordinal))continue;string p=path.Replace('\\','/');if(usados.Contains(p))continue;
                bytes+=new FileInfo(path).Length;total++;Mover(p,Arquivo+"NaoUtilizadas/"+pasta+"/"+Path.GetFileName(path));
            }
            AssetDatabase.SaveAssets();Directory.CreateDirectory("Logs/oficina_auditoria");File.WriteAllText("Logs/oficina_auditoria/recursos.txt",total+" assets sem dependência no catálogo retirados de Resources, sem apagar fontes.\n"+bytes+" bytes de arquivos de autoria removidos da inclusão automática. Não é uma medição do tamanho comprimido do build.\n");
        }
    }
}
