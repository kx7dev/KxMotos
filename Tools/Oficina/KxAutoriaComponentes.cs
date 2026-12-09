#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Reconstrói a superfície antes dos recortes de carenagem, mantendo atributos e
// ossos. O Blender resolve as ilhas; a importação só muda a posse dos triângulos.
public sealed class KxAutoriaComponentes:MonoBehaviour
{
    const string Flag="kx_autoria_componentes";
    [Serializable]public class Arquivo{public int moto;public List<KxAutoriaFrenteXJ.Peca> pecas=new List<KxAutoriaFrenteXJ.Peca>();}
    public static void Exportar(){Iniciar(1);}public static void Importar(){Iniciar(2);}
    public static void ExportarPapeis(){Iniciar(3);}
    public static void ReimportarSeguro()
    {
        try
        {
            for(int tipo=1;tipo<6;tipo++)
            {
                var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText("Builds/AutoriaComponentes/"+tipo+"/saida.json"));var perfil=MotoOficinaPerfil.Para(tipo);int n=0;
                foreach(var p in a.pecas)
                {
                    var o=Array.Find(perfil.originais,x=>x.caminho==p.caminho);if(o.poseDirecao)continue;
                    var src=AssetDatabase.LoadAssetAtPath<Mesh>(p.fonte);KxMeshAutoria.Validar(src);var outros=new List<MotoOficinaPerfil.Fragmento>();foreach(var f in o.fragmentos)if(!Frente(f))outros.Add(f);o.fixa=null;
                    foreach(var g in p.grupos)
                    {
                        var subs=new List<int>[g.submalhas.Length];for(int s=0;s<subs.Length;s++)subs[s]=new List<int>(g.submalhas[s].indices);var mesh=(Mesh)typeof(MotoPecasSlots).GetMethod("Recortar",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{src,subs,p.nome+"_revisado_"+g.slot});string path="Assets/KxMotos/Resources/Pecas/ComponentesRevisados/moto_"+tipo+"/peca_"+n+"_"+g.slot+".asset";mesh=KxMeshAutoria.Guardar(mesh,path);
                        if(g.slot<0)o.fixa=mesh;else outros.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)g.slot,malha=mesh,nome="Original_"+(MotoSlot)g.slot});
                    }
                    o.fragmentos=outros.ToArray();o.revisadoBlender=true;n++;
                }
                EditorUtility.SetDirty(perfil);Debug.Log("Reimportação validada moto "+tipo+": "+n+" componentes.");
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Iniciar(int modo)
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Autoria-Componentes";
        SessionState.SetInt(Flag,modo);KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetInt(Flag,0)>0)new GameObject("Autoria de componentes").AddComponent<KxAutoriaComponentes>();}
    static bool Frente(MotoOficinaPerfil.Fragmento f)=>f.articulacao==0&&(f.slot==MotoSlot.Frente||f.slot==MotoSlot.Bolha);
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;int erros=0;
        for(int tipo=1;tipo<6;tipo++)
        {
            typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{tipo});yield return null;
            try
            {
                var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);
                var perfil=MotoOficinaPerfil.Para(tipo);string dir="Builds/AutoriaComponentes/"+tipo;Directory.CreateDirectory(dir);
                if(SessionState.GetInt(Flag,0)==1)
                {
                    var a=new Arquivo{moto=tipo};string pasta="Assets/KxMotos/Editor/FontesComponentes/"+tipo;Directory.CreateDirectory(pasta);AssetDatabase.Refresh();int n=0;
                    foreach(var o in perfil.originais)
                    {
                        if(o.revisadoBlender||!Array.Exists(o.fragmentos,Frente))continue;
                        var t=MotoOficinaPerfil.Resolver(m.leanPivot,o.caminho);var r=t.GetComponent<Renderer>();var sk=r as SkinnedMeshRenderer;
                        var meshes=new List<Mesh>();var cats=new List<int>();if(o.fixa!=null){meshes.Add(o.fixa);cats.Add(-1);}
                        foreach(var f in o.fragmentos)if(Frente(f)){meshes.Add(f.malha);cats.Add((int)f.slot);}
                        var union=Unir(meshes,cats,out var subs);union.name="fonte_"+t.name;
                        string fonte=pasta+"/fonte_"+n+++".asset";Guardar(union,fonte);union=AssetDatabase.LoadAssetAtPath<Mesh>(fonte);
                        Vector3[] pose;
                        if(sk!=null){var antiga=sk.sharedMesh;try{sk.sharedMesh=union;pose=MotoPecasSlots.PoseSkin(sk);}finally{sk.sharedMesh=antiga;}}
                        else pose=union.vertices;
                        var M=m.leanPivot.worldToLocalMatrix*t.localToWorldMatrix;for(int i=0;i<pose.Length;i++)pose[i]=M.MultiplyPoint3x4(pose[i]);
                        var nomes=new List<string>();foreach(var mat in r.sharedMaterials)nomes.Add(mat!=null?mat.name:"");
                        a.pecas.Add(new KxAutoriaFrenteXJ.Peca{nome=t.name,caminho=o.caminho,fonte=fonte,materiais=string.Join("|",nomes),vertices=union.vertices,pontos=pose,normais=union.normals,uv=union.uv,submalhas=subs});
                    }
                    File.WriteAllText(dir+"/entrada.json",JsonUtility.ToJson(a));AssetDatabase.SaveAssets();
                }
                else if(SessionState.GetInt(Flag,0)==3)
                {
                    var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText(dir+"/entrada.json"));
                    foreach(var p in a.pecas)
                    {
                        var t=MotoOficinaPerfil.Resolver(m.leanPivot,p.caminho);var sk=t.GetComponent<SkinnedMeshRenderer>();var src=AssetDatabase.LoadAssetAtPath<Mesh>(p.fonte);
                        p.direcao=new float[src.vertexCount];
                        if(sk!=null)
                        {
                            var bones=sk.bones;var move=new bool[bones.Length];for(int i=0;i<bones.Length;i++)move[i]=bones[i]!=null&&bones[i].IsChildOf(m.steerPivot);
                            var pesos=src.boneWeights;float W(int b,float w)=>b>=0&&b<move.Length&&move[b]?w:0f;
                            for(int i=0;i<pesos.Length;i++){var w=pesos[i];p.direcao[i]=W(w.boneIndex0,w.weight0)+W(w.boneIndex1,w.weight1)+W(w.boneIndex2,w.weight2)+W(w.boneIndex3,w.weight3);}
                        }
                        else if(t.IsChildOf(m.steerPivot))for(int i=0;i<p.direcao.Length;i++)p.direcao[i]=1f;
                    }
                    File.WriteAllText(dir+"/entrada.json",JsonUtility.ToJson(a));
                }
                else
                {
                    var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText(dir+"/saida.json"));string pasta="Assets/KxMotos/Resources/Pecas/ComponentesRevisados/moto_"+tipo;Directory.CreateDirectory(pasta);AssetDatabase.Refresh();int n=0;
                    foreach(var p in a.pecas)
                    {
                        var o=Array.Find(perfil.originais,x=>x.caminho==p.caminho);if(o==null)throw new InvalidDataException(p.caminho);
                        var src=AssetDatabase.LoadAssetAtPath<Mesh>(p.fonte);if(src==null)throw new InvalidDataException(p.fonte);
                        var outros=new List<MotoOficinaPerfil.Fragmento>();foreach(var f in o.fragmentos)if(!Frente(f))outros.Add(f);o.fixa=null;
                        foreach(var g in p.grupos)
                        {
                            var subs=new List<int>[g.submalhas.Length];for(int s=0;s<subs.Length;s++)subs[s]=new List<int>(g.submalhas[s].indices);
                            var mesh=(Mesh)typeof(MotoPecasSlots).GetMethod("Recortar",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{src,subs,p.nome+"_revisado_"+g.slot});
                            string path=pasta+"/peca_"+n+"_"+g.slot+".asset";Guardar(mesh,path);mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                            if(g.slot<0)o.fixa=mesh;else outros.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)g.slot,malha=mesh,nome="Original_"+(MotoSlot)g.slot});
                        }
                        o.fragmentos=outros.ToArray();o.revisadoBlender=true;n++;
                    }
                    EditorUtility.SetDirty(perfil);AssetDatabase.SaveAssets();File.WriteAllText(dir+"/importacao.txt",a.pecas.Count+" partições de superfícies importadas; atributos e bones preservados.");
                }
            }
            catch(Exception e){erros++;Debug.LogException(e);}
        }
        SessionState.EraseInt(Flag);EditorApplication.Exit(erros==0?0:1);
    }
    static void Guardar(Mesh mesh,string path)
    {
        KxMeshAutoria.Guardar(mesh,path);
    }
    public static Mesh Unir(List<Mesh> fontes,List<int> cats,out KxAutoriaFrenteXJ.Sub[] saida)
    {
        var vs=new List<Vector3>();var ns=new List<Vector3>();var uv=new List<Vector2>();var tg=new List<Vector4>();var bw=new List<BoneWeight>();var cr=new List<Color>();int count=fontes[0].subMeshCount;
        var indices=new List<int>[count];var slots=new List<int>[count];for(int s=0;s<count;s++){indices[s]=new List<int>();slots[s]=new List<int>();}
        bool skin=fontes[0].boneWeights.Length>0,cores=fontes[0].colors.Length>0,tangentes=fontes[0].tangents.Length>0;
        for(int f=0;f<fontes.Count;f++)
        {
            var m=fontes[f];int offset=vs.Count;vs.AddRange(m.vertices);ns.AddRange(m.normals);uv.AddRange(m.uv);if(skin)bw.AddRange(m.boneWeights);if(cores)cr.AddRange(m.colors);if(tangentes)tg.AddRange(m.tangents);
            if(m.subMeshCount!=count)throw new InvalidDataException("Submalhas divergentes na reconstrução");
            for(int s=0;s<count;s++){var tri=m.GetTriangles(s);foreach(int i in tri)indices[s].Add(i+offset);for(int i=0;i<tri.Length/3;i++)slots[s].Add(cats[f]);}
        }
        var mesh=new Mesh{indexFormat=vs.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};mesh.SetVertices(vs);if(ns.Count==vs.Count)mesh.SetNormals(ns);else mesh.RecalculateNormals();if(uv.Count==vs.Count)mesh.SetUVs(0,uv);if(tangentes&&tg.Count==vs.Count)mesh.SetTangents(tg);if(cores&&cr.Count==vs.Count)mesh.SetColors(cr);if(skin&&bw.Count==vs.Count){mesh.boneWeights=bw.ToArray();mesh.bindposes=fontes[0].bindposes;}mesh.subMeshCount=count;
        saida=new KxAutoriaFrenteXJ.Sub[count];for(int s=0;s<count;s++){mesh.SetTriangles(indices[s],s,false);saida[s]=new KxAutoriaFrenteXJ.Sub{indices=indices[s].ToArray(),slots=slots[s].ToArray()};}mesh.RecalculateBounds();return mesh;
    }
}
#endif
