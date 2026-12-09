#if UNITY_EDITOR
using System;using System.Collections;using System.Collections.Generic;using System.IO;using System.Reflection;using System.Text;using KxMotos;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
public sealed class KxExportarBalancas:MonoBehaviour
{
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;const string F="kx_balancas_export";
 [Serializable]public class Sub{public int[] indices;public string material;}
 [Serializable]public class Peca{public string caminho,nome,asset;public bool gira,skin;public Vector3[] vertices,normais;public Vector2[] uv;public Sub[] submalhas;}
 [Serializable]public class Dados{public int moto;public Vector3 eixo;public List<Peca> pecas=new List<Peca>();}
 public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Balancas";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(F,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(F,false))new GameObject("Exportar balanças").AddComponent<KxExportarBalancas>();}
 IEnumerator Start()
 {
  while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;const string dir="Builds/AutoriaBalancas/entrada";Directory.CreateDirectory(dir);
  for(int tipo=0;tipo<6;tipo++)
  {
   typeof(KxGame).GetMethod("MontarMoto",B).Invoke(KxGame.Instance,new object[]{tipo});yield return null;var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.GetComponent<MotoMontagem>().RestaurarTudo();var d=new Dados{moto=tipo,eixo=m.leanPivot.InverseTransformPoint(m.wheelVisuals[1].position)};var txt=new StringBuilder();
   var nos=new StringBuilder();foreach(var t in m.leanPivot.GetComponentsInChildren<Transform>())if(t.GetComponentInParent<Rider>()==null)nos.AppendLine(MotoOficinaPerfil.Caminho(t,m.leanPivot)+" | "+m.leanPivot.InverseTransformPoint(t.position).ToString("F6"));File.WriteAllText(dir+"/nos_"+tipo+".txt",nos.ToString());
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteNos")>=0)continue;
   foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
   {
    if(!r.enabled||r.GetComponentInParent<Rider>()!=null||r is ParticleSystemRenderer)continue;Mesh mesh=null;bool skin=r is SkinnedMeshRenderer;Mesh fonte=null;if(skin){fonte=((SkinnedMeshRenderer)r).sharedMesh;mesh=new Mesh();((SkinnedMeshRenderer)r).BakeMesh(mesh);}else{var f=r.GetComponent<MeshFilter>();if(f!=null)mesh=fonte=f.sharedMesh;}if(mesh==null||!mesh.isReadable)continue;
    bool gira=r.transform.IsChildOf(m.wheelVisuals[1]);if(skin)foreach(var b in ((SkinnedMeshRenderer)r).bones)if(b!=null&&b.IsChildOf(m.wheelVisuals[1]))gira=true;
    var v=mesh.vertices;var nn=mesh.normals;var mat=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;var normalMatrix=mat.inverse.transpose;Bounds bounds=new Bounds(mat.MultiplyPoint3x4(v[0]),Vector3.zero);for(int i=0;i<v.Length;i++){v[i]=mat.MultiplyPoint3x4(v[i]);bounds.Encapsulate(v[i]);if(nn.Length>i)nn[i]=normalMatrix.MultiplyVector(nn[i]).normalized;}
    if(bounds.min.z>.1f||bounds.min.y>.95f){if(skin)Destroy(mesh);continue;}
    var subs=new Sub[mesh.subMeshCount];var mats=r.sharedMaterials;for(int s=0;s<subs.Length;s++)subs[s]=new Sub{indices=mesh.GetTriangles(s),material=s<mats.Length&&mats[s]!=null?AssetDatabase.GetAssetPath(mats[s]):""};string path=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot);d.pecas.Add(new Peca{caminho=path,nome=r.name,asset=AssetDatabase.GetAssetPath(fonte),gira=gira,skin=skin,vertices=v,normais=nn,uv=mesh.uv,submalhas=subs});txt.AppendLine(d.pecas.Count-1+" "+(gira?"GIRA ":"FIXA ")+path+" | centro="+bounds.center.ToString("F3")+" tamanho="+bounds.size.ToString("F3")+" | "+v.Length);if(skin)Destroy(mesh);
   }
   File.WriteAllText(dir+"/moto_"+tipo+".json",JsonUtility.ToJson(d));File.WriteAllText(dir+"/moto_"+tipo+".txt",txt.ToString());
  }
  SessionState.EraseBool(F);EditorApplication.Exit(0);
 }
}
#endif
