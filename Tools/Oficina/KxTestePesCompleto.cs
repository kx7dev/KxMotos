#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public sealed class KxTestePesCompleto:MonoBehaviour
{
    const string Flag="kx_pes_completo";const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    static object Call(object x,string n,params object[] v)=>x.GetType().GetMethod(n,B).Invoke(x,v);
    static Transform Osso(Rider r,string n)=>(Transform)r.GetType().GetField(n,B).GetValue(r);
    static void Set(object x,string n,object v)=>x.GetType().GetField(n,B).SetValue(x,v);
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Pes";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(Flag,false))new GameObject("Matriz dos pés").AddComponent<KxTestePesCompleto>();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Preparar(){if(SessionState.GetBool(Flag,false))Rider.CalibrandoApoios=Array.IndexOf(Environment.GetCommandLineArgs(),"-calibrarPes")>=0;}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        Directory.CreateDirectory("Logs/realismo/matriz_pes");var csv=new StringBuilder("moto;escape;estado;ocupante;lado;erro_ik_m;flexao_joelho;cpu_pose_ms;resultado\n");int falhas=0,casos=0;
        for(int tipo=0;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            var args=Environment.GetCommandLineArgs();int tipos=Array.IndexOf(args,"-tiposAuditoria");if(tipos>=0&&tipos+1<args.Length&&!(","+args[tipos+1]+",").Contains(","+tipo+","))continue;
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.05f,Quaternion.identity);m.SetParked(false);Set(m,"grounded",true);var mont=m.GetComponent<MotoMontagem>();mont.RestaurarTudo();var r=Rider.Instance;r.ForceRide();r.enabled=false;var garupa=Rider.CreateRemote(m.leanPivot,m);garupa.SetPillion(m);garupa.enabled=false;
            var slot=mont.Encontrar(MotoSlot.Escape);var ids=new List<string>();foreach(var v in slot.variantes)ids.Add(v.id);
            foreach(string id in ids)
            {
                mont.Instalar(slot,id);yield return null;
                foreach(string estado in new[]{"parada","curva_esquerda","curva_direita","grau","rl","suspensao_compressao","suspensao_extensao","virada90","virada_menos90"})
                {
                    m.transform.rotation=Quaternion.Euler(0,estado=="virada90"?90:estado=="virada_menos90"?-90:0,0);float wh=estado=="grau"?75f:estado=="rl"?-35f:0,lean=estado=="curva_esquerda"?-35f:estado=="curva_direita"?35f:0;Set(m,"wheelie",wh);Set(m,"lean",lean);m.leanPivot.localRotation=Quaternion.Euler(-wh,0,-lean);Set(m,"grounded",true);
                    float delta=estado=="suspensao_compressao"?.08f:estado=="suspensao_extensao"?-.08f:0f;Set(m,"<DeltaSuspensaoTras>k__BackingField",Vector3.up*delta);Set(m,"<DeltaSuspensaoFrente>k__BackingField",Vector3.up*delta);foreach(var a in m.GetComponentsInChildren<PecaArticulada>())Call(a,"LateUpdate");
                    double cpu=0;for(int k=0;k<12;k++){var sw=System.Diagnostics.Stopwatch.StartNew();Call(r,"LateUpdate");Call(garupa,"LateUpdate");sw.Stop();cpu=Math.Max(cpu,sw.Elapsed.TotalMilliseconds);yield return null;}
                    if(Rider.CalibrandoApoios&&estado=="parada")
                    {
                        if(tipo==0&&id=="original")File.WriteAllText("Assets/KxMotos/Resources/Piloto/contatos_mozo.json",r.ExportarMedidasCalcado());
                        var perfil=mont.Perfil;var cfg=id=="original"?perfil.pesOriginais:id=="nenhuma"?perfil.pesSemEscape:perfil.EncaixePara(MotoSlot.Escape,id).pes;
                        for(int i=0;i<4;i++){var v=(i<2?r:garupa).ApoioCalculado(i);cfg.angulos[i]=v.x;cfg.deslizes[i]=v.y;cfg.inclinacoes[i]=v.z;}cfg.configurado=true;EditorUtility.SetDirty(perfil);
                    }
                    var d=new KxAuditarContato.Dados();var rs=slot.objeto!=null?slot.objeto.GetComponentsInChildren<Renderer>():slot.originais.ToArray();
                    if(id!="nenhuma")foreach(var rend in rs){if(!rend.enabled)continue;var lod=rend.GetComponentInParent<LODGroup>();if(slot.objeto!=null&&lod!=null&&Array.IndexOf(lod.GetLODs()[0].renderers,rend)<0)continue;Mesh mesh=null;var filtro=rend.GetComponent<MeshFilter>();if(filtro!=null)mesh=filtro.sharedMesh;bool bake=rend is SkinnedMeshRenderer;if(bake){mesh=new Mesh();((SkinnedMeshRenderer)rend).BakeMesh(mesh);}if(mesh==null||!mesh.isReadable)continue;var v=mesh.vertices;for(int i=0;i<v.Length;i++)v[i]=m.leanPivot.InverseTransformPoint(rend.transform.TransformPoint(v[i]));d.objetos.Add(new KxAuditarContato.Objeto{nome=rend.name,vertices=v,indices=mesh.triangles});if(bake)Destroy(mesh);}
                    foreach(var pessoa in new[]{r,garupa})foreach(string lado in new[]{"L","R"})
                    {
                        bool passageiro=pessoa==garupa;var ft=Osso(pessoa,"foot"+lado);var bl=Osso(pessoa,"ball"+lado);var th=Osso(pessoa,"thigh"+lado);var ca=Osso(pessoa,"calf"+lado);var argumentos=new object[]{m,passageiro,lado=="L"?-1f:1f,null,null};pessoa.GetType().GetMethod("AlvoPe",B).Invoke(pessoa,argumentos);float erro=Vector3.Distance(ft.position,(Vector3)argumentos[3]),flex=180-Vector3.Angle(th.position-ca.position,ft.position-ca.position);bool ok=Quaternion.Angle(garupa.transform.rotation,m.leanPivot.rotation)<.1f&&erro<.012f&&float.IsFinite(flex)&&flex>=0&&flex<165;casos++;if(!ok)falhas++;csv.AppendLine(FormattableString.Invariant($"{tipo};{id};{estado};{(passageiro?"garupa":"piloto")};{lado};{erro:F6};{flex:F3};{cpu:F3};{(ok?"PASSOU":"FALHOU")}"));
                        var pts=new List<Vector3>();foreach(var skin in pessoa.GetComponentsInChildren<SkinnedMeshRenderer>()){var mesh=new Mesh();skin.BakeMesh(mesh);var vs=mesh.vertices;var w=skin.sharedMesh.boneWeights;var bs=skin.bones;for(int i=0;i<vs.Length;i++){var bw=w[i];if(bw.weight0>.65f&&bw.boneIndex0<bs.Length&&bs[bw.boneIndex0]!=null&&(bs[bw.boneIndex0]==ft||bs[bw.boneIndex0].IsChildOf(ft)))pts.Add(m.leanPivot.InverseTransformPoint(skin.transform.TransformPoint(vs[i])));}Destroy(mesh);}d.pes.Add(new KxAuditarContato.Pe{nome=(passageiro?"garupa":"piloto")+lado,tornozelo=m.leanPivot.InverseTransformPoint(ft.position),bola=m.leanPivot.InverseTransformPoint(bl.position),vertices=pts.ToArray()});
                    }
                    File.WriteAllText("Logs/realismo/matriz_pes/"+tipo+"_"+id+"_"+estado+".json",JsonUtility.ToJson(d));
                }
            }
            Destroy(garupa.gameObject);
        }
        if(Rider.CalibrandoApoios)AssetDatabase.SaveAssets();File.WriteAllText("Logs/realismo/matriz_pes/ik.csv",csv.ToString());File.WriteAllText("Logs/realismo/matriz_pes/resumo.txt",casos+" apoios em configurações/estados; "+falhas+" falhas de IK/joelho. Interseções de malha são auditadas separadamente no Blender.\n");SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
}
#endif
