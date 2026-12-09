#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Recupera superfícies completas ANTES dos cortes e da animação do curso.
// As peças com a mesma origem conservam materiais, UVs e identificação de pintura.
public sealed class KxAutoriaGarfos:MonoBehaviour
{
    const string Flag="kx_autoria_garfos";
    [Serializable]public class Arquivo{public int moto;public Vector3 eixo,centro;public List<KxAutoriaFrenteXJ.Peca> pecas=new List<KxAutoriaFrenteXJ.Peca>();}
    public static void Exportar()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Autoria-Garfos";SessionState.SetBool(Flag,true);KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(Flag,false))new GameObject("Fonte completa dos garfos").AddComponent<KxAutoriaGarfos>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;int erros=0;
        foreach(int tipo in new[]{0,2,3,4,5})
        {
            var perfil=MotoOficinaPerfil.Para(tipo);var originais=perfil.originais;
            try{perfil.originais=Array.Empty<MotoOficinaPerfil.Original>();MotoCursoVisual.ModoAutoria=true;typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{tipo});}
            catch(Exception e){erros++;Debug.LogException(e);}
            finally{perfil.originais=originais;MotoCursoVisual.ModoAutoria=false;}
            yield return null;
            try{ExportarMoto(tipo,originais);}catch(Exception e){erros++;Debug.LogException(e);}
        }
        SessionState.EraseBool(Flag);EditorApplication.Exit(erros==0?0:1);
    }
    static string V(Vector3 p,Vector2 uv)=>Mathf.RoundToInt(p.x*100000)+","+Mathf.RoundToInt(p.y*100000)+","+Mathf.RoundToInt(p.z*100000)+","+Mathf.RoundToInt(uv.x*100000)+","+Mathf.RoundToInt(uv.y*100000);
    static string Tri(string[] vs,int a,int b,int c)
    {
        string x=vs[a],y=vs[b],z=vs[c];if(string.CompareOrdinal(x,y)>0){var t=x;x=y;y=t;}if(string.CompareOrdinal(y,z)>0){var t=y;y=z;z=t;}if(string.CompareOrdinal(x,y)>0){var t=x;x=y;y=t;}return x+"/"+y+"/"+z;
    }
    static string[] Chaves(Mesh m)
    {
        var v=m.vertices;var uv=m.uv;var keys=new string[v.Length];for(int i=0;i<v.Length;i++)keys[i]=V(v[i],uv.Length==v.Length?uv[i]:Vector2.zero);return keys;
    }
    static void Mapear(Mesh mesh,int slot,Dictionary<string,int> mapa)
    {
        if(mesh==null)return;var keys=Chaves(mesh);for(int s=0;s<mesh.subMeshCount;s++){var t=mesh.GetTriangles(s);for(int j=0;j<t.Length;j+=3)mapa[Tri(keys,t[j],t[j+1],t[j+2])]=slot;}
    }
    static bool Roda(Renderer r,MotoController m)
    {
        foreach(var w in m.wheelVisuals)if(r.transform.IsChildOf(w))return true;
        if(r is SkinnedMeshRenderer sk)
        {
            var bones=sk.bones;var weights=sk.sharedMesh.boneWeights;float sum=0;var wheel=new bool[bones.Length];for(int i=0;i<bones.Length;i++)if(bones[i]!=null)foreach(var w in m.wheelVisuals)if(bones[i].IsChildOf(w))wheel[i]=true;
            float W(int i,float v)=>i>=0&&i<wheel.Length&&wheel[i]?v:0;
            foreach(var w in weights)sum+=W(w.boneIndex0,w.weight0)+W(w.boneIndex1,w.weight1)+W(w.boneIndex2,w.weight2)+W(w.boneIndex3,w.weight3);return sum>weights.Length*.5f;
        }
        return false;
    }
    static void ExportarMoto(int tipo,MotoOficinaPerfil.Original[] originais)
    {
        var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);
        var arquivo=new Arquivo{moto=tipo,eixo=m.steerAxis,centro=m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position)};string pasta="Assets/KxMotos/Editor/FontesGarfos/"+tipo;Directory.CreateDirectory(pasta);Directory.CreateDirectory("Builds/AutoriaGarfos/"+tipo);AssetDatabase.Refresh();int n=0;
        foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
        {
            if(!(r is MeshRenderer||r is SkinnedMeshRenderer)||!r.enabled||r.GetComponentInParent<Rider>()!=null||Roda(r,m))continue;string caminho=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot);var original=Array.Find(originais,p=>p.caminho==caminho);bool temParalama=original!=null&&(original.inteiro==6||Array.Exists(original.fragmentos,f=>f.slot==MotoSlot.Paralama));
            bool vira=MotoParalamaDivisao.OrigemVira(r.transform,m);if(!vira&&!temParalama)continue;
            var mf=r.GetComponent<MeshFilter>();var sk=r as SkinnedMeshRenderer;var src=mf!=null?mf.sharedMesh:sk.sharedMesh;
            // Preservar uma remodelagem integral já autorada (ex.: presilha PCX).
            if(original!=null&&original.inteiro<0&&original.fragmentos.Length==0&&original.fixa!=null&&original.revisadoBlender)src=original.fixa;
            var fonte=Instantiate(src);fonte.name=r.name+"_fonte_completa";var posada=sk!=null?KxAutoriaGarfoCG.Posar(sk,fonte,true):Instantiate(fonte);KxMeshAutoria.Validar(fonte);KxMeshAutoria.Validar(posada);
            var mapa=new Dictionary<string,int>();if(original!=null&&original.inteiro<0){Mapear(original.fixa,-1,mapa);foreach(var f in original.fragmentos)if(f.articulacao==0)Mapear(f.malha,(int)f.slot,mapa);}
            var keys=Chaves(fonte);var subs=new KxAutoriaFrenteXJ.Sub[fonte.subMeshCount];int desconhecidos=0;
            for(int s=0;s<subs.Length;s++)
            {
                var t=fonte.GetTriangles(s);var slots=new int[t.Length/3];for(int j=0;j<t.Length;j+=3){int cat=original!=null&&original.inteiro>=0?original.inteiro:temParalama?6:-1;if(mapa.TryGetValue(Tri(keys,t[j],t[j+1],t[j+2]),out int conhecida))cat=conhecida;else if(temParalama)desconhecidos++;slots[j/3]=cat;}subs[s]=new KxAutoriaFrenteXJ.Sub{indices=t,slots=slots};
            }
            var M=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;var pv=posada.vertices;var pontos=new Vector3[pv.Length];for(int i=0;i<pv.Length;i++)pontos[i]=M.MultiplyPoint3x4(pv[i]);
            string path=pasta+"/"+n+"_fonte.asset",pose=pasta+"/"+n+"_pose.asset";var vertices=fonte.vertices;var uv=fonte.uv;var normals=fonte.normals;KxMeshAutoria.Guardar(fonte,path);KxMeshAutoria.Guardar(posada,pose);
            arquivo.pecas.Add(new KxAutoriaFrenteXJ.Peca{nome=r.name,caminho=caminho,fonte=path,fontePose=pose,materiais=string.Join("|",Array.ConvertAll(r.sharedMaterials,x=>x!=null?x.name:"")),vertices=vertices,pontos=pontos,normais=normals,uv=uv,submalhas=subs,direcao=new[]{vira?1f:0f},matriz=new[]{M.m00,M.m01,M.m02,M.m03,M.m10,M.m11,M.m12,M.m13,M.m20,M.m21,M.m22,M.m23,M.m30,M.m31,M.m32,M.m33}});n++;
            Debug.Log("[FONTE-GARFO] "+tipo+" "+r.name+"; triângulos do antigo recorte de paralama="+desconhecidos);
        }
        File.WriteAllText("Builds/AutoriaGarfos/"+tipo+"/entrada.json",JsonUtility.ToJson(arquivo));AssetDatabase.SaveAssets();
    }
    public static void Importar()
    {
        try
        {
            foreach(int tipo in new[]{0,2,3,4,5})
            {
                var args=Environment.GetCommandLineArgs();int tipos=Array.IndexOf(args,"-tiposAutoria");if(tipos>=0&&tipos+1<args.Length&&!(","+args[tipos+1]+",").Contains(","+tipo+","))continue;
                var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText("Builds/AutoriaGarfos/"+tipo+"/saida.json"));var perfil=MotoOficinaPerfil.Para(tipo);var originais=new List<MotoOficinaPerfil.Original>(perfil.originais);string pasta="Assets/KxMotos/Resources/Pecas/GarfosRevisados/moto_"+tipo;Directory.CreateDirectory(pasta);AssetDatabase.Refresh();int n=0;
                foreach(var p in a.pecas)
                {
                    var o=originais.Find(x=>x.caminho==p.caminho);if(o==null){o=new MotoOficinaPerfil.Original{caminho=p.caminho};originais.Add(o);}o.inteiro=-1;o.poseDirecao=false;o.fixa=o.cursoFrente=o.flexivelFrente=null;var frags=new List<MotoOficinaPerfil.Fragmento>();
                    foreach(var g in p.grupos)
                    {
                        bool posada=g.slot==6||g.slot==100||g.slot==101;var src=Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(posada?p.fontePose:p.fonte));
                        if(g.vertices?.Length==src.vertexCount)src.vertices=g.vertices;
                        if(g.normais?.Length==src.vertexCount)src.normals=g.normais;
                        if(g.slot==101){var w=new BoneWeight[src.vertexCount];for(int i=0;i<w.Length;i++)w[i]=new BoneWeight{boneIndex0=0,weight0=1-g.pesos[i],boneIndex1=1,weight1=g.pesos[i]};src.boneWeights=w;src.bindposes=new[]{Matrix4x4.identity,Matrix4x4.identity};}
                        var subs=new List<int>[g.submalhas.Length];for(int s=0;s<subs.Length;s++)subs[s]=new List<int>(g.submalhas[s].indices);var mesh=(Mesh)typeof(MotoPecasSlots).GetMethod("Recortar",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{src,subs,p.nome+"_garfo_"+g.slot});DestroyImmediate(src);mesh.RecalculateBounds();mesh.RecalculateTangents();mesh=KxMeshAutoria.Guardar(mesh,pasta+"/"+n+"_"+g.slot+".asset");
                        if(g.slot<0)o.fixa=mesh;else if(g.slot==100)o.cursoFrente=mesh;else if(g.slot==101)o.flexivelFrente=mesh;else frags.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)g.slot,malha=mesh,nome="Original_"+(MotoSlot)g.slot,articulacao=g.slot==6?1:0,poseDirecao=g.slot==6});
                    }
                    o.fragmentos=frags.ToArray();o.revisadoBlender=true;o.cursoAutorado=true;n++;
                }
                perfil.originais=originais.ToArray();EditorUtility.SetDirty(perfil);Debug.Log("[IMPORTAR-GARFO] moto "+tipo+": "+n+" superfícies completas");
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
#endif
