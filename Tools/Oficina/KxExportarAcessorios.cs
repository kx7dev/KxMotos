#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class KxExportarAcessorios:MonoBehaviour
{
    const string Flag="kx_exportar_acessorios";const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Acessorios-Visuais";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-desgasteCompleto")>=0)PlayerPrefs.SetFloat("kx_rabeta_gasta_0",1f);
        SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(Flag,false))new GameObject("Exportar acessórios reais").AddComponent<KxExportarAcessorios>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        var e=Rodar();int erros=0;while(true){bool segue;object atual=null;try{segue=e.MoveNext();if(segue)atual=e.Current;}catch(Exception ex){Debug.LogException(ex);erros++;break;}if(!segue)break;yield return atual;}
        SessionState.EraseBool(Flag);EditorApplication.Exit(erros==0?0:1);
    }
    IEnumerator Rodar()
    {
        bool xj=Array.IndexOf(Environment.GetCommandLineArgs(),"-auditarXJ")>=0;
        for(int tipo=0;tipo<(xj?1:6);tipo++)
        {
            typeof(KxGame).GetMethod("MontarMoto",B).Invoke(KxGame.Instance,new object[]{tipo});yield return null;
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);var montagem=m.GetComponent<MotoMontagem>();var casos=new List<(MotoMontagem.Slot,string)>();
            foreach(var s in montagem.Slots)if(!xj||s.tipo==MotoSlot.Rabeta||s.tipo==MotoSlot.Placa)foreach(var v in s.variantes)casos.Add((s,v.id));
            foreach(var caso in casos)
            {
                montagem.RestaurarTudo();if(xj)foreach(var slot in new[]{MotoSlot.Frente,MotoSlot.Bolha,MotoSlot.Retrovisores,MotoSlot.Escape})montagem.Instalar(montagem.Encontrar(slot),"nenhuma");
                if(!montagem.Compativel(caso.Item1,caso.Item2))continue;montagem.Instalar(caso.Item1,caso.Item2);m.ResetTo(Vector3.zero,Quaternion.identity);typeof(MotoController).GetMethod("Update",B).Invoke(m,null);yield return null;yield return null;
                while(m.Rabeta!=null&&m.Rabeta.Calculando)yield return null;
                KxAuditarMecanica.Exportar(m,tipo,"acessorio_"+caso.Item1.tipo+"_"+caso.Item2);Debug.Log("[ACESSORIO-VISUAL] "+tipo+" "+caso.Item1.tipo+" "+caso.Item2);
            }
        }
    }
}
#endif
