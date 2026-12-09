#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Player;

/// <summary>Somente compilação C# para o alvo iOS. Não substitui Xcode, Metal ou aparelho físico.</summary>
public static class KxCompilarIOSOficina
{
    public static void Batch()
    {
        try
        {
            const string destino="build/IOS-Scripts";Directory.CreateDirectory(destino);
            var resultado=PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings{target=BuildTarget.iOS,group=BuildTargetGroup.iOS,options=ScriptCompilationOptions.None},destino);
            bool ok=File.Exists(destino+"/Assembly-CSharp.dll")&&resultado.assemblies.Count>0;
            Directory.CreateDirectory("Logs/oficina_auditoria");File.WriteAllText("Logs/oficina_auditoria/ios_compilacao.txt",(ok?"PASSOU":"FALHOU")+": compilação de scripts C# para iOS no Windows.\nXcode, linkagem IL2CPP, Metal, áudio e execução em iPhone não foram validados neste ambiente Windows. Não constitui aprovação da plataforma iOS.\n");
            resultado.typeDB?.Dispose();EditorApplication.Exit(ok?0:1);
        }
        catch(Exception e){Directory.CreateDirectory("Logs/oficina_auditoria");File.WriteAllText("Logs/oficina_auditoria/ios_compilacao.txt","FALHOU: "+e);UnityEngine.Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
#endif
