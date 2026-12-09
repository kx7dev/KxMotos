#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class KxConferenciaModular:MonoBehaviour
{
    const string Flag="kx_conferencia_modular";
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Modular";
        KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Conferência modular").AddComponent<KxConferenciaModular>();}
    MotoController m;Hud hud;Camera cam;int falhas,passaram;string pasta;readonly StringBuilder log=new StringBuilder();
    void Check(bool ok,string nome){log.AppendLine((ok?"OK ":"FALHOU ")+nome);if(ok)passaram++;else falhas++;}
    IEnumerator Start()
    {
        pasta=Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/oficina_modular"));Directory.CreateDirectory(pasta);
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;yield return new WaitForSeconds(1);
        var roteiro=Rodar();while(true){object espera=null;bool continua;try{continua=roteiro.MoveNext();if(continua)espera=roteiro.Current;}catch(Exception e){log.AppendLine(e.ToString());falhas++;break;}if(!continua)break;yield return espera;}
        log.AppendLine("RESULTADO: "+passaram+" passaram; "+falhas+" falharam.");File.WriteAllText(Path.Combine(pasta,"relatorio.txt"),log.ToString());SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
    void Preparar()
    {
        m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.1f,Quaternion.identity);m.DesligarMotor();
        hud=FindAnyObjectByType<Hud>();cam=Camera.main;var chase=cam.GetComponent<ChaseCamera>();if(chase!=null)chase.enabled=false;
    }
    IEnumerator Rodar()
    {
        bool diagnosticar=Array.IndexOf(Environment.GetCommandLineArgs(),"-diagnosticoCG")>=0;
        bool somenteUI=Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteUIOficina")>=0;
        for(int kind=diagnosticar?1:0;kind<(somenteUI?1:6);kind++)
        {
            Call(KxGame.Instance,"MontarMoto",kind);yield return null;Preparar();yield return null;
            var montagem=m.GetComponent<MotoMontagem>();var cor=m.GetComponent<MotoPersonalizacao>();cor.RestaurarTudo();
            if(kind==1)
            {
                var diagnostico=new StringBuilder();
                foreach(var sk in m.leanPivot.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(!sk.name.StartsWith("Object_2"))continue;var src=sk.sharedMesh;diagnostico.Append(sk.name+" legível="+src.isReadable+" escala="+sk.transform.lossyScale+" bounds="+sk.bounds);
                    if(src.isReadable){var bake=new Mesh();sk.BakeMesh(bake);var v=bake.vertices;var b=new Bounds(m.leanPivot.InverseTransformPoint(sk.transform.TransformPoint(v[0])),Vector3.zero);foreach(var p in v)b.Encapsulate(m.leanPivot.InverseTransformPoint(sk.transform.TransformPoint(p)));diagnostico.Append(" bake="+b);Destroy(bake);}
                    if(src.isReadable)
                    {
                        var vv=src.vertices;var ww=src.boneWeights;var bp=src.bindposes;var bones=sk.bones;var bound=new Bounds();
                        Vector3 P(int index,int bone)=>m.leanPivot.worldToLocalMatrix.MultiplyPoint3x4((bones[bone].localToWorldMatrix*bp[bone]).MultiplyPoint3x4(vv[index]));
                        for(int n=0;n<vv.Length;n++){var w=ww[n];var p=P(n,w.boneIndex0)*w.weight0+P(n,w.boneIndex1)*w.weight1+P(n,w.boneIndex2)*w.weight2+P(n,w.boneIndex3)*w.weight3;if(n==0)bound=new Bounds(p,Vector3.zero);else bound.Encapsulate(p);}
                        diagnostico.Append(" pesos="+bound);
                    }
                    diagnostico.AppendLine();
                }
                File.WriteAllText(Path.Combine(pasta,"diagnostico_cg.txt"),diagnostico.ToString());
            }
            if(diagnosticar)yield break;
            var desc=new StringBuilder();foreach(var s in montagem.Slots){desc.AppendLine(s.tipo+" | "+s.volume+" | "+s.originais.Count+" renderers | "+s.variantes.Count+" opções");foreach(var r in s.originais)desc.AppendLine("  "+r.name);}
            File.WriteAllText(Path.Combine(pasta,"encaixes_"+kind+".txt"),desc.ToString());
            var escape=montagem.Encontrar(MotoSlot.Escape);int quantidade=0;foreach(var p in OficinaCatalogo.Escapes)if(p.Aceita(kind))quantidade++;
            Check(escape!=null&&escape.variantes.Count==quantidade+2,"Catálogo brasileiro compatível na moto "+kind);
            foreach(var s in montagem.Slots)
            {
                montagem.Instalar(s,"nenhuma");yield return null;bool oculto=true;foreach(var r in s.originais)oculto&=!r.enabled;
                Check(oculto,"Retira "+s.tipo+" sem desligar hierarquia na moto "+kind);
                montagem.Instalar(s,"original");yield return null;bool visivel=true;foreach(var r in s.originais)visivel&=r.enabled;
                Check(visivel,"Restaura "+s.tipo+" na moto "+kind);
                if(s.tipo!=MotoSlot.Escape&&s.variantes.Count>2)
                {
                    foreach(var variante in s.variantes)
                    {
                        if(variante.id=="original"||variante.id=="nenhuma"||!montagem.Compativel(s,variante.id))continue;
                        montagem.Instalar(s,variante.id);yield return null;Check(s.objeto!=null,"Substitui "+s.tipo+"/"+variante.id+" na moto "+kind);
                        var alvo=m.leanPivot.InverseTransformPoint(s.objeto.transform.TransformPoint(s.objeto.GetComponent<MotoPecaModelo>().volume.center));cam.transform.SetPositionAndRotation(m.leanPivot.TransformPoint(alvo)+new Vector3(1.0f,.3f,s.tipo==MotoSlot.Frente?.9f:-.9f),Quaternion.LookRotation(new Vector3(-1.0f,-.3f,s.tipo==MotoSlot.Frente?-.9f:.9f)));cam.fieldOfView=38;
                        var foto=Foto(900,650,false);File.WriteAllBytes(Path.Combine(pasta,"peca_"+kind+"_"+s.tipo+"_"+variante.id+".png"),foto.EncodeToPNG());Destroy(foto);
                        if(s.tipo==MotoSlot.Retrovisores){cam.transform.SetPositionAndRotation(m.leanPivot.TransformPoint(alvo)+new Vector3(.1f,.14f,1.5f),Quaternion.LookRotation(new Vector3(-.1f,-.14f,-1.5f)));var frente=Foto(900,650,false);File.WriteAllBytes(Path.Combine(pasta,"encaixe_frontal_"+kind+"_"+variante.id+".png"),frente.EncodeToPNG());Destroy(frente);}
                    }
                    montagem.Instalar(s,"original");
                }
            }
            int linhas=Mathf.CeilToInt(escape.variantes.Count/4f);var galeria=new Texture2D(1600,linhas*300,TextureFormat.RGB24,false);int item=0;
            foreach(var v in escape.variantes)
            {
                montagem.Instalar(escape,v.id);for(int f=0;f<2;f++)yield return null;
                if(v.id!="original"&&v.id!="nenhuma")
                {
                    var info=escape.objeto.GetComponent<MotoPecaModelo>();Vector3 esperado=info.transform.TransformPoint(info.saida+Vector3.forward*.004f);
                    Check(Vector3.Distance(m.exhaust.transform.position,esperado)<.002f,"Boca na geometria: "+kind+"/"+v.id);
                    Check(m.exhaust.gameObject.activeInHierarchy,"Efeito ativo: "+kind+"/"+v.id);
                    var centro=m.leanPivot.InverseTransformPoint(esperado);Check(centro.y>.10f&&centro.y<1.2f,"Altura da ponteira: "+kind+"/"+v.id);
                }
                Vector3 alvo=escape.objeto!=null?escape.objeto.transform.TransformPoint(escape.objeto.GetComponent<MotoPecaModelo>().volume.center):m.leanPivot.TransformPoint(escape.volume.center);
                cam.transform.SetPositionAndRotation(alvo+new Vector3(1.05f,.30f,-.85f),Quaternion.LookRotation(new Vector3(-1.05f,-.30f,.85f)));cam.fieldOfView=43;
                var tex=Foto(400,300,false);galeria.SetPixels(item%4*400,(linhas-1-item/4)*300,400,300,tex.GetPixels());Destroy(tex);item++;
            }
            galeria.Apply();File.WriteAllBytes(Path.Combine(pasta,"escapes_"+kind+".png"),galeria.EncodeToPNG());Destroy(galeria);
            montagem.Instalar(escape,"br_coyote");
            var peca=cor.Pecas.Find(p=>!p.escape&&!p.placa);cor.Pintar(peca,new Color32(15,210,65,255),1);
            var a=m.ajusteRemap.Copia();a.mapaTorque[11]=13;a.mapaAvanco[18]=-3;a.afrDelta=-.4f;m.ajusteRemap=a;m.AplicarMods(new MotoMods{turbo=1,athlon=true,remap=2});
            var bytes=ConfiguracaoMoto.Capturar(m,kind).Serializar();Check(ConfiguracaoMoto.TentarLer(bytes,out var cfg),"Codec da configuração real "+kind);
            var remoto=KxGame.Instance.BuildRemoteBike(kind,out var rider,out var tinta,out var farol);remoto.transform.position=Vector3.right*6;
            cfg.Aplicar(remoto);yield return null;
            Check(remoto.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape).instalada=="br_coyote","Montagem remota "+kind);
            Check(remoto.engineAudio.TipoMotor==kind&&remoto.engineAudio.PerfilEscape=="br_coyote","Identidade sonora remota "+kind);
            Check(remoto.ajusteRemap.Igual(m.ajusteRemap)&&remoto.mods.Pack()==m.mods.Pack(),"Remap completo remoto "+kind);
            var cores=remoto.GetComponent<MotoPersonalizacao>().CapturarCores();Check(cores.Exists(c=>c.cor.g==210&&c.cor.r==15),"Pintura remota "+kind);
            var truncado=new byte[bytes.Length-1];Array.Copy(bytes,truncado,truncado.Length);Check(!ConfiguracaoMoto.TentarLer(truncado,out _),"Rejeita pacote truncado "+kind);
            if(tinta!=null)Destroy(tinta);if(farol!=null)Destroy(farol);Destroy(remoto.gameObject);if(rider!=null)Destroy(rider.gameObject);
            cor.GravarAgora();montagem.GravarAgora();Call(KxGame.Instance,"MontarMoto",kind);yield return null;Preparar();montagem=m.GetComponent<MotoMontagem>();
            Check(montagem.Encontrar(MotoSlot.Escape).instalada=="br_coyote","Peça persiste na remontagem "+kind);
            var rabeta=montagem.Encontrar(MotoSlot.Rabeta);
            if(rabeta!=null){m.Rabeta.AcumularContato(55f);float desgaste=m.Rabeta.Gasto;montagem.Instalar(rabeta,"compacta");yield return null;Check(Mathf.Abs(m.Rabeta.Gasto-desgaste)<.0001f,"Troca de rabeta preserva desgaste "+kind);m.Rabeta.Restaurar();}
            m.GetComponent<MotoPersonalizacao>().RestaurarTudo();m.Tanque.Abastecer(30);
            var local=new Locais.Local{tipo=Locais.Tipo.Oficina,nome="Oficina KX",centro=m.transform.position,porta=m.transform.position,dentro=m.transform.position};
            Call(hud,"OpenLocalPanel",local);Set(hud,"oficinaAba",1);Call(hud,"RefreshLocalPanel");for(int i=0;i<8;i++)yield return null;
            SalvarFoto("oficina_montagem_"+kind,1920,1080);
            if(kind==0)
            {
                var lista=(ScrollRect)hud.GetType().GetField("listaVariantes",B).GetValue(hud);
                var evento=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){scrollDelta=new Vector2(0,-5)};
                UnityEngine.EventSystems.ExecuteEvents.Execute(lista.gameObject,evento,UnityEngine.EventSystems.ExecuteEvents.scrollHandler);for(int i=0;i<3;i++)yield return null;
                float posicao=lista.verticalNormalizedPosition;SalvarFoto("rolagem_antes",1920,1080);
                var botoes=lista.content.GetComponentsInChildren<Button>();Button alvo=null;foreach(var b in botoes)foreach(var texto in b.GetComponentsInChildren<Text>())if(texto.text=="Esportivo curto")alvo=b;
                Check(alvo!=null,"Botão da alternativa localizado na UI");
                UnityEngine.EventSystems.ExecuteEvents.Execute(alvo.gameObject,new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left},UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);for(int i=0;i<4;i++)yield return null;
                lista=(ScrollRect)hud.GetType().GetField("listaVariantes",B).GetValue(hud);Check(Mathf.Abs(lista.verticalNormalizedPosition-posicao)<.01f,"Rolagem preservada após clique de seleção");SalvarFoto("rolagem_depois",1920,1080);
            }
            if(kind==0){SalvarFoto("oficina_montagem_telefone",2340,1080);var s=montagem.Encontrar(MotoSlot.Escape);montagem.Prever(s,"br_curto");Call(hud,"RefreshLocalPanel");for(int i=0;i<6;i++)yield return null;SalvarFoto("oficina_previa",1920,1080);Set(hud,"focoPeca",true);Call(hud,"RefreshLocalPanel");for(int i=0;i<6;i++)yield return null;SalvarFoto("oficina_foco_peca",1920,1080);Set(hud,"focoPeca",false);Call(hud,"CloseLocalPanel");Check(s.exibida==s.instalada,"Fechar cancela prévia");}
            Call(hud,"CloseLocalPanel");
        }
    }
    Texture2D Foto(int w,int h,bool ui)
    {
        var rt=new RenderTexture(w,h,24);rt.Create();
        foreach(var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))if(c.renderMode!=RenderMode.WorldSpace){c.enabled=ui;c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=cam;c.planeDistance=.3f;}
        cam.targetTexture=rt;cam.aspect=(float)w/h;Canvas.ForceUpdateCanvases();RenderPipeline.SubmitRenderRequest(cam,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
        RenderTexture.active=rt;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();RenderTexture.active=null;cam.targetTexture=null;rt.Release();Destroy(rt);
        foreach(var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))c.enabled=true;
        return tex;
    }
    void SalvarFoto(string nome,int w,int h){var tex=Foto(w,h,true);File.WriteAllBytes(Path.Combine(pasta,nome+".png"),tex.EncodeToPNG());Destroy(tex);}
}
#endif
