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

public sealed class KxAutoriaGarfoCG:MonoBehaviour
{
    const string Flag="kx_autoria_garfo_cg";
    [Serializable]public class Arquivo{public Vector3 eixo,centro;public List<KxAutoriaFrenteXJ.Peca> pecas=new List<KxAutoriaFrenteXJ.Peca>();}
    public static void Exportar(){Iniciar(false);}public static void Importar(){Iniciar(true);}
    static void Iniciar(bool importar)
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Autoria-Garfo";
        SessionState.SetBool(Flag,true);SessionState.SetBool(Flag+"_importar",importar);KxGame.ModoCidade=false;KxGame.MotoEscolhida=1;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(Flag,false))new GameObject("Autoria garfo CG").AddComponent<KxAutoriaGarfoCG>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;int erros=0;
        if(SessionState.GetBool(Flag+"_importar",false))
        {
            try{ImportarMeshes();}catch(Exception e){erros++;Debug.LogException(e);}SessionState.EraseBool(Flag);SessionState.EraseBool(Flag+"_importar");EditorApplication.Exit(erros==0?0:1);yield break;
        }
        try
        {
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);m.GetComponent<MotoMontagem>().RestaurarTudo();
            var a=new Arquivo{eixo=m.steerAxis,centro=m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position)};
            const string pasta="Assets/KxMotos/Editor/FontesGarfoCG";Directory.CreateDirectory(pasta);Directory.CreateDirectory("Builds/AutoriaGarfoCG");AssetDatabase.Refresh();
            foreach(var r in m.leanPivot.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(!r.enabled||!(r.name=="Object_16"||r.name=="Object_17"||r.name=="Object_18"||r.name=="Object_20"))continue;
                string caminho=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot);var registro=Array.Find(MotoOficinaPerfil.Para(1).originais,x=>x.caminho==caminho);
                var meshes=new List<Mesh>();var cats=new List<int>();meshes.Add(Posar(r,r.sharedMesh,true));cats.Add(registro!=null&&registro.inteiro>=0?registro.inteiro:-1);if(registro!=null&&registro.inteiro<0)foreach(var f in registro.fragmentos){meshes.Add(Posar(r,f.malha,f.articulacao==0));cats.Add((int)f.slot);}
                var original=KxAutoriaComponentes.Unir(meshes,cats,out var subs);string fonte=pasta+"/"+r.name+".asset";KxMeshAutoria.Guardar(Instantiate(original),fonte);
                var vs=original.vertices;var normais=original.normals;
                var M=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;var pontos=new Vector3[vs.Length];for(int i=0;i<vs.Length;i++)pontos[i]=M.MultiplyPoint3x4(vs[i]);
                if(vs.Length!=original.vertexCount)throw new InvalidDataException("Pose e fonte divergem: "+r.name);
                a.pecas.Add(new KxAutoriaFrenteXJ.Peca{nome=r.name,caminho=caminho,fonte=fonte,materiais=string.Join("|",Array.ConvertAll(r.sharedMaterials,x=>x.name)),vertices=vs,pontos=pontos,normais=normais,uv=original.uv,submalhas=subs,matriz=new[]{M.m00,M.m01,M.m02,M.m03,M.m10,M.m11,M.m12,M.m13,M.m20,M.m21,M.m22,M.m23,M.m30,M.m31,M.m32,M.m33}});
                foreach(var mesh in meshes)Destroy(mesh);Destroy(original);
            }
            File.WriteAllText("Builds/AutoriaGarfoCG/entrada.json",JsonUtility.ToJson(a));AssetDatabase.SaveAssets();
        }
        catch(Exception e){erros++;Debug.LogException(e);}
        SessionState.EraseBool(Flag);EditorApplication.Exit(erros==0?0:1);
    }
    public static Mesh Posar(SkinnedMeshRenderer r,Mesh fonte,bool skin)
    {
        var copia=Instantiate(fonte);
        if(skin&&fonte.boneWeights.Length==fonte.vertexCount&&fonte.bindposes.Length>0)
        {
            var antes=r.sharedMesh;try{r.sharedMesh=fonte;copia.vertices=MotoPecasSlots.PoseSkin(r);}finally{r.sharedMesh=antes;}
            var n=fonte.normals;var pesos=fonte.boneWeights;var bind=fonte.bindposes;var bones=r.bones;var ms=new Matrix4x4[bind.Length];for(int i=0;i<bind.Length;i++)ms[i]=(r.transform.worldToLocalMatrix*bones[i].localToWorldMatrix*bind[i]).inverse.transpose;
            for(int i=0;i<n.Length;i++){var w=pesos[i];Vector3 q=Vector3.zero;void Somar(int b,float a){if(a>0f)q+=ms[b].MultiplyVector(n[i])*a;}Somar(w.boneIndex0,w.weight0);Somar(w.boneIndex1,w.weight1);Somar(w.boneIndex2,w.weight2);Somar(w.boneIndex3,w.weight3);n[i]=q.normalized;}copia.normals=n;
        }
        copia.boneWeights=Array.Empty<BoneWeight>();copia.bindposes=Array.Empty<Matrix4x4>();copia.RecalculateTangents();copia.RecalculateBounds();return copia;
    }
    static void ImportarMeshes()
    {
        var data=JsonUtility.FromJson<Arquivo>(File.ReadAllText("Builds/AutoriaGarfoCG/saida.json"));var perfil=MotoOficinaPerfil.Para(1);var originais=new List<MotoOficinaPerfil.Original>(perfil.originais);const string pasta="Assets/KxMotos/Resources/Pecas/GarfoCG";Directory.CreateDirectory(pasta);AssetDatabase.Refresh();
        foreach(var p in data.pecas)
        {
            var o=originais.Find(x=>x.caminho==p.caminho);if(o==null){o=new MotoOficinaPerfil.Original{caminho=p.caminho};originais.Add(o);}o.inteiro=-1;o.poseDirecao=true;o.revisadoBlender=true;o.fixa=o.cursoFrente=o.flexivelFrente=null;var frags=new List<MotoOficinaPerfil.Fragmento>();
            foreach(var grupo in p.grupos)
            {
                var src=Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(p.fonte));src.vertices=grupo.vertices;if(grupo.normais?.Length==src.vertexCount)src.normals=grupo.normais;
                if(grupo.slot==101)
                {
                    var pesos=new BoneWeight[src.vertexCount];for(int i=0;i<pesos.Length;i++){float w=grupo.pesos[i];pesos[i]=new BoneWeight{boneIndex0=0,weight0=1f-w,boneIndex1=1,weight1=w};}src.boneWeights=pesos;src.bindposes=new[]{Matrix4x4.identity,Matrix4x4.identity};
                }
                var subs=new List<int>[grupo.submalhas.Length];for(int i=0;i<subs.Length;i++)subs[i]=new List<int>(grupo.submalhas[i].indices);var mesh=(Mesh)typeof(MotoPecasSlots).GetMethod("Recortar",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{src,subs,p.nome+"_garfo_"+grupo.slot});Destroy(src);
                if(grupo.slot==101)mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();string path=pasta+"/"+p.nome+"_"+grupo.slot+".asset";mesh=KxMeshAutoria.Guardar(mesh,path);
                if(grupo.slot==-1)o.fixa=mesh;else if(grupo.slot==100)o.cursoFrente=mesh;else if(grupo.slot==101)o.flexivelFrente=mesh;else frags.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)grupo.slot,malha=mesh,nome="Original_"+(MotoSlot)grupo.slot,articulacao=grupo.slot==(int)MotoSlot.Paralama?1:0,poseDirecao=true});
            }
            o.fragmentos=frags.ToArray();
        }
        perfil.originais=originais.ToArray();EditorUtility.SetDirty(perfil);AssetDatabase.SaveAssets();File.WriteAllText("Builds/AutoriaGarfoCG/importacao.txt",data.pecas.Count+" superfícies separadas no Blender: mesa fixa, slider móvel, sanfona GPU e paralama removível.");
    }
}
#endif
