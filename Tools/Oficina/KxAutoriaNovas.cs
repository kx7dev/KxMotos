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

/// <summary>Fontes completas em pose real e partições Blender para as três importações.</summary>
public sealed class KxAutoriaNovas:MonoBehaviour
{
    const string Flag="kx_autoria_novas",Base="Assets/KxMotos/Resources/Pecas/Novas/";
    [Serializable]public class Peca:KxAutoriaFrenteXJ.Peca {public string[] ossos;public bool poseDirecao;}
    [Serializable]public class Arquivo {public int tipo;public Vector3 eixo,centroFrente,centroTras;public List<Peca> pecas=new List<Peca>();}
    public static void Exportar()
    {
        SessionState.SetBool(Flag,true);PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Novas-Autoria";
        KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Antes(){if(SessionState.GetBool(Flag,false)){MotoOficinaPerfil.Preparando=true;MotoCursoVisual.ModoAutoria=true;}}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Depois(){if(SessionState.GetBool(Flag,false))new GameObject("Autoria novas motos").AddComponent<KxAutoriaNovas>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        var e=Gerar();int erros=0;while(true){bool next=false;object value=null;try{next=e.MoveNext();if(next)value=e.Current;}catch(Exception ex){Debug.LogException(ex);erros++;}if(!next)break;yield return value;}
        AssetDatabase.SaveAssets();SessionState.EraseBool(Flag);EditorApplication.Exit(erros==0?0:1);
    }
    IEnumerator Gerar()
    {
        for(int tipo=6;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            var perfil=MotoOficinaPerfil.Para(tipo);var antes=perfil!=null?perfil.originais:null;
            try{if(perfil!=null)perfil.originais=Array.Empty<MotoOficinaPerfil.Original>();typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{tipo});}
            finally{if(perfil!=null)perfil.originais=antes;}
            yield return null;var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);
            if(!MotoRodas.PneuVisivel(m,0)||!MotoRodas.PneuVisivel(m,1))throw new InvalidDataException("Pneus não montados: "+tipo);
            var data=new Arquivo{tipo=tipo,eixo=m.steerAxis,centroFrente=m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position),centroTras=m.leanPivot.InverseTransformPoint(m.wheelVisuals[1].position)};
            string pasta="Assets/KxMotos/Editor/FontesNovas/"+tipo;Directory.CreateDirectory(pasta);Directory.CreateDirectory("Builds/AutoriaNovas/"+tipo);AssetDatabase.Refresh();
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!(r is MeshRenderer||r is SkinnedMeshRenderer)||!r.enabled||r.GetComponentInParent<Rider>()!=null||r.GetComponentInParent<ExhaustFx>()!=null||MotoRodas.Indice(r,m)>=0)continue;
                var sk=r as SkinnedMeshRenderer;var mf=r.GetComponent<MeshFilter>();var src=sk!=null?sk.sharedMesh:mf!=null?mf.sharedMesh:null;if(src==null||!src.isReadable)continue;
                string fonte=pasta+"/"+r.name+".asset";KxMeshAutoria.Guardar(Instantiate(src),fonte);var pose=sk!=null?MotoPecasSlots.PoseSkin(sk):src.vertices;
                var M=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;var pontos=new Vector3[pose.Length];for(int i=0;i<pontos.Length;i++)pontos[i]=M.MultiplyPoint3x4(pose[i]);
                var ossos=new string[pose.Length];if(sk!=null){var pesos=src.boneWeights;var bs=sk.bones;for(int i=0;i<Mathf.Min(pesos.Length,ossos.Length);i++){var w=pesos[i];int b=w.boneIndex0;float v=w.weight0;if(w.weight1>v){b=w.boneIndex1;v=w.weight1;}if(w.weight2>v){b=w.boneIndex2;v=w.weight2;}if(w.weight3>v)b=w.boneIndex3;ossos[i]=b<bs.Length&&bs[b]!=null?bs[b].name:"";}}
                var subs=new KxAutoriaFrenteXJ.Sub[src.subMeshCount];for(int s=0;s<subs.Length;s++){var t=src.GetTriangles(s);var slots=new int[t.Length/3];Array.Fill(slots,-1);subs[s]=new KxAutoriaFrenteXJ.Sub{indices=t,slots=slots};}
                data.pecas.Add(new Peca{nome=r.name,caminho=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot),fonte=fonte,materiais=string.Join("|",Array.ConvertAll(r.sharedMaterials,x=>x!=null?x.name:"")),vertices=src.vertices,pontos=pontos,normais=src.normals,uv=src.uv,ossos=ossos,submalhas=subs,matriz=new[]{M.m00,M.m01,M.m02,M.m03,M.m10,M.m11,M.m12,M.m13,M.m20,M.m21,M.m22,M.m23,M.m30,M.m31,M.m32,M.m33}});
            }
            File.WriteAllText("Builds/AutoriaNovas/"+tipo+"/entrada.json",JsonUtility.ToJson(data));KxAuditarMecanica.Exportar(m,tipo,"original_nova");Debug.Log("NOVA_EXPORTADA "+tipo+" "+data.pecas.Count+" fontes; eixos "+data.centroFrente.ToString("F5")+" / "+data.centroTras.ToString("F5"));
        }
    }
    public static void Importar()
    {
        try
        {
            for(int tipo=6;tipo<KxGame.MotoNomes.Length;tipo++)
            {
                var data=JsonUtility.FromJson<Arquivo>(File.ReadAllText("Builds/AutoriaNovas/"+tipo+"/saida.json"));string pasta=Base+tipo;Directory.CreateDirectory(pasta);AssetDatabase.Refresh();
                string pp="Assets/KxMotos/Resources/Pecas/Perfis/moto_"+tipo+".asset";var perfil=AssetDatabase.LoadAssetAtPath<MotoOficinaPerfil>(pp);if(perfil==null){perfil=ScriptableObject.CreateInstance<MotoOficinaPerfil>();AssetDatabase.CreateAsset(perfil,pp);}perfil.moto=tipo;perfil.origemModelo=KxGame.MotoNomes[tipo];
                var originais=new List<MotoOficinaPerfil.Original>();
                foreach(var p in data.pecas)
                {
                    var o=new MotoOficinaPerfil.Original{caminho=p.caminho,revisadoBlender=true,cursoAutorado=true,poseDirecao=p.poseDirecao};var frags=new List<MotoOficinaPerfil.Fragmento>();
                    foreach(var g in p.grupos)
                    {
                        var src=Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(p.fonte));if(g.vertices?.Length==src.vertexCount)src.vertices=g.vertices;if(g.normais?.Length==src.vertexCount)src.normals=g.normais;
                        if(p.poseDirecao){src.boneWeights=Array.Empty<BoneWeight>();src.bindposes=Array.Empty<Matrix4x4>();}
                        var subs=new List<int>[g.submalhas.Length];for(int i=0;i<subs.Length;i++)subs[i]=new List<int>(g.submalhas[i].indices);
                        var mesh=(Mesh)typeof(MotoPecasSlots).GetMethod("Recortar",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{src,subs,p.nome+"_"+g.slot});DestroyImmediate(src);mesh.RecalculateBounds();
                        mesh=KxMeshAutoria.Guardar(mesh,pasta+"/"+p.nome+"_"+g.slot+".asset");if(g.slot==-1)o.fixa=mesh;else if(g.slot==100)o.cursoFrente=mesh;else frags.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)g.slot,malha=mesh,nome="Original_"+(MotoSlot)g.slot,poseDirecao=p.poseDirecao,articulacao=p.poseDirecao&&g.slot==6?1:0});
                    }
                    o.fragmentos=frags.ToArray();originais.Add(o);
                }
                perfil.originais=originais.ToArray();EditorUtility.SetDirty(perfil);Debug.Log("NOVA_IMPORTADA "+tipo+" "+originais.Count+" fontes Blender");
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
#endif
