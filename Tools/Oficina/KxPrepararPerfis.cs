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

/// <summary>Bake executado somente na cópia isolada; resultados são assets inspecionáveis por moto.</summary>
public sealed class KxPrepararPerfis:MonoBehaviour
{
    const string Flag="kx_bake_perfis_oficina",Base="Assets/KxMotos/Resources/Pecas/";
    readonly Dictionary<UnityEngine.Object,UnityEngine.Object> recursos=new Dictionary<UnityEngine.Object,UnityEngine.Object>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Antes(){MotoOficinaPerfil.Preparando=SessionState.GetBool(Flag,false);if(MotoOficinaPerfil.Preparando){KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;}}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Depois(){if(SessionState.GetBool(Flag,false))new GameObject("Bake de perfis individuais").AddComponent<KxPrepararPerfis>();}
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Perfis";
        Directory.CreateDirectory(Base+"Perfis");Directory.CreateDirectory(Base+"Encaixes");Directory.CreateDirectory(Base+"Preparadas");AssetDatabase.Refresh();
        SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        var passos=Gerar();bool falhou=false;
        while(true){bool proximo;object espera=null;try{proximo=passos.MoveNext();if(proximo)espera=passos.Current;}catch(Exception e){Debug.LogException(e);falhou=true;break;}if(!proximo)break;yield return espera;}
        AssetDatabase.SaveAssets();SessionState.EraseBool(Flag);EditorApplication.Exit(falhou?1:0);
    }
    T Guardar<T>(T src,string prefixo)where T:UnityEngine.Object
    {
        if(src==null)return null;if(AssetDatabase.Contains(src))return src;if(recursos.TryGetValue(src,out var salvo))return(T)salvo;
        string path=Base+"Preparadas/"+prefixo+"_"+recursos.Count+(src is Mesh?".asset":".mat");var novo=UnityEngine.Object.Instantiate(src);Salvar(novo,path);var asset=AssetDatabase.LoadAssetAtPath<T>(path);recursos.Add(src,asset);return asset;
    }
    static void Salvar(UnityEngine.Object objeto,string path)
    {
        var anterior=AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
        if(anterior!=null)
        {
            if(objeto is Mesh src&&anterior is Mesh dest)
            {
                dest.Clear();dest.indexFormat=src.indexFormat;dest.vertices=src.vertices;dest.normals=src.normals;dest.tangents=src.tangents;dest.colors=src.colors;
                for(int canal=0;canal<8;canal++){var uv=new List<Vector4>();src.GetUVs(canal,uv);if(uv.Count>0)dest.SetUVs(canal,uv);}
                dest.boneWeights=src.boneWeights;dest.bindposes=src.bindposes;dest.subMeshCount=src.subMeshCount;
                for(int s=0;s<src.subMeshCount;s++)dest.SetIndices(src.GetIndices(s),src.GetTopology(s),s,false);dest.bounds=src.bounds;dest.name=src.name;EditorUtility.SetDirty(dest);
            }
            else EditorUtility.CopySerialized(objeto,anterior);
            UnityEngine.Object.DestroyImmediate(objeto);
        }
        else AssetDatabase.CreateAsset(objeto,path);
    }
    MotoOficinaPerfil.Fragmento PrepararFragmento(Mesh src,MotoSlot slot,string nome,Renderer renderer,MotoController m,int kind)
    {
        int movimento=slot==MotoSlot.Paralama?1:kind==2&&slot==MotoSlot.Escape?2:0;
        if(movimento==0)return new MotoOficinaPerfil.Fragmento{slot=slot,nome=nome,malha=Guardar(src,"moto_"+kind)};
        var mesh=UnityEngine.Object.Instantiate(src);
        if(renderer is SkinnedMeshRenderer sk){mesh.vertices=MotoPecasSlots.PoseSkin(sk);mesh.boneWeights=Array.Empty<BoneWeight>();mesh.bindposes=Array.Empty<Matrix4x4>();}
        if(movimento==1)
        {
            var v=mesh.vertices;var matrix=m.leanPivot.worldToLocalMatrix*renderer.transform.localToWorldMatrix;var inversa=matrix.inverse;
            Vector3 eixo=m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position);float raio=m.wheelRadius;
            foreach(var r in m.wheelVisuals[0].GetComponentsInChildren<Renderer>())foreach(var mat in r.sharedMaterials)if(mat!=null&&(mat.name.ToLowerInvariant().Contains("pneu")||mat.name.ToLowerInvariant().Contains("tire")||mat.name.ToLowerInvariant().Contains("borracha")))raio=Mathf.Max(raio,r.bounds.size.y*.5f);
            for(int i=0;i<v.Length;i++){var p=matrix.MultiplyPoint3x4(v[i]);var q=p-eixo;float d=new Vector2(q.y,q.z).magnitude;if(Mathf.Abs(q.x)<.14f&&q.y>raio*.35f&&d<raio+.025f&&d>raio*.65f){float k=(raio+.025f)/d;q.y*=k;q.z*=k;v[i]=inversa.MultiplyPoint3x4(eixo+q);}}
            mesh.vertices=v;
        }
        mesh.RecalculateBounds();mesh.RecalculateNormals();mesh.RecalculateTangents();
        return new MotoOficinaPerfil.Fragmento{slot=slot,nome=nome,malha=Guardar(mesh,"moto_"+kind),articulacao=movimento};
    }
    IEnumerator Gerar()
    {
        var relatorio=new System.Text.StringBuilder();
        for(int kind=0;kind<KxGame.MotoNomes.Length;kind++)
        {
            var args=Environment.GetCommandLineArgs();int tipos=Array.IndexOf(args,"-tiposAutoria");if(tipos>=0&&tipos+1<args.Length&&!(","+args[tipos+1]+",").Contains(","+kind+","))continue;
            typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{kind});yield return null;
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.1f,Quaternion.identity);m.DesligarMotor();
            m.GetComponent<MotoPersonalizacao>().RestaurarTudo();m.Rabeta.Restaurar();var montagem=m.GetComponent<MotoMontagem>();
            if(kind==4){var diagnostico=new System.Text.StringBuilder();foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>()){var b=MotoMontagem.VolumeLocal(r,m.leanPivot);if(b.center.x>.08f&&b.center.y<.65f&&b.center.z<-.35f)diagnostico.AppendLine(MotoPecasSlots.Texto(r,m.leanPivot)+" | "+b+" | "+string.Join(",",Array.ConvertAll(r.sharedMaterials,x=>x!=null?x.name:"null")));}File.WriteAllText("Logs/oficina_modular/diagnostico_escape_twister.txt",diagnostico.ToString());}
            var perfil=ScriptableObject.CreateInstance<MotoOficinaPerfil>();perfil.moto=kind;perfil.origemModelo=KxGame.MotoNomes[kind];
            var anterior=AssetDatabase.LoadAssetAtPath<MotoOficinaPerfil>(Base+"Perfis/moto_"+kind+".asset");if(anterior!=null){perfil.contatosIndividuais=anterior.contatosIndividuais;perfil.suportesPes=anterior.suportesPes;perfil.contatoPiloto=anterior.contatoPiloto;perfil.contatoGarupa=anterior.contatoGarupa;perfil.interiorEscape=anterior.interiorEscape;perfil.materialInteriorEscape=anterior.materialInteriorEscape;perfil.pesOriginais=anterior.pesOriginais;perfil.pesSemEscape=anterior.pesSemEscape;}
            var originais=new List<MotoOficinaPerfil.Original>();
            var separadosCG=new HashSet<string>();
            if(kind==1)foreach(var preparacao in m.leanPivot.GetComponentsInChildren<MotoPecasSeparadas>())
            {
                var f=preparacao.GetComponent<MeshFilter>();if(f==null)continue;var p=new MotoOficinaPerfil.Original{caminho=MotoOficinaPerfil.Caminho(f.transform,m.leanPivot),fixa=Guardar(f.sharedMesh,"moto_"+kind)};
                var filhos=new List<MotoOficinaPerfil.Fragmento>();
                foreach(Transform t in f.transform)if(t.name=="Escape removível"){filhos.Add(new MotoOficinaPerfil.Fragmento{slot=MotoSlot.Escape,nome=t.name,malha=Guardar(t.GetComponent<MeshFilter>().sharedMesh,"moto_"+kind)});separadosCG.Add(MotoOficinaPerfil.Caminho(t,m.leanPivot));}
                p.fragmentos=filhos.ToArray();originais.Add(p);
            }
            foreach(var o in montagem.Extracao)
            {
                if(separadosCG.Contains(o.caminho))continue;
                var item=new MotoOficinaPerfil.Original{caminho=o.caminho,inteiro=o.inteiro,fixa=Guardar(o.fixa,"moto_"+kind)};
                var frag=new List<MotoOficinaPerfil.Fragmento>();
                if(o.inteiro==(int)MotoSlot.Paralama||kind==2&&o.inteiro==(int)MotoSlot.Escape)
                {
                    var renderer=MotoOficinaPerfil.Resolver(m.leanPivot,o.caminho).GetComponent<Renderer>();var src=renderer is SkinnedMeshRenderer sk?sk.sharedMesh:renderer.GetComponent<MeshFilter>().sharedMesh;
                    frag.Add(PrepararFragmento(src,(MotoSlot)o.inteiro,"Original_"+(MotoSlot)o.inteiro,renderer,m,kind));item.inteiro=-1;item.fixa=null;
                }
                foreach(var f in o.fragmentos)
                {
                    var renderer=montagem.Encontrar(f.slot).originais.Find(r=>(r is SkinnedMeshRenderer sk?sk.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh)==f.malha);
                    if(renderer==null)throw new InvalidDataException("Fragmento sem renderer "+kind+"/"+o.caminho+"/"+f.slot);
                    frag.Add(PrepararFragmento(f.malha,f.slot,f.nome,renderer,m,kind));
                }
                item.fragmentos=frag.ToArray();originais.Add(item);
            }
            // Uma regeneração automática não substitui partições revisadas na autoria Blender.
            if(anterior!=null)
            {
                perfil.bolhaDependeFrente=anterior.bolhaDependeFrente;
                perfil.retrovisoresOriginaisDependemFrente=anterior.retrovisoresOriginaisDependemFrente;
                perfil.pivoBalancaAutorado=anterior.pivoBalancaAutorado;
                foreach(var revisado in anterior.originais)if(revisado.revisadoBlender)
                {
                    int indice=originais.FindIndex(x=>x.caminho==revisado.caminho);
                    if(indice>=0)originais[indice]=revisado;else originais.Add(revisado);
                }
            }
            perfil.originais=originais.ToArray();var encaixes=new List<MotoOficinaPerfil.Encaixe>();
            foreach(var slot in montagem.Slots)
            {
                foreach(var variante in slot.variantes)
                {
                    if(variante.id=="original"||variante.id=="nenhuma")continue;
                    if(!montagem.Compativel(slot,variante.id))continue;montagem.Prever(slot,variante.id);yield return null;
                    if(slot.objeto==null)throw new InvalidDataException("Peça não montada: "+kind+"/"+slot.tipo+"/"+variante.id);
                    var original=slot.objeto.transform;string nome="moto_"+kind+"_"+slot.tipo+"_"+variante.id;
                    if(slot.tipo==MotoSlot.Retrovisores)
                    foreach(var f in original.GetComponentsInChildren<MeshFilter>())
                    {
                        var mesh=UnityEngine.Object.Instantiate(f.sharedMesh);var vs=mesh.vertices;
                        var mins=new[]{float.MaxValue,float.MaxValue};var bases=new[]{Vector3.zero,Vector3.zero};var cont=new int[2];
                        for(int i=0;i<vs.Length;i++){vs[i]=m.leanPivot.InverseTransformPoint(f.transform.TransformPoint(vs[i]));int lado=vs[i].x<0?0:1;mins[lado]=Mathf.Min(mins[lado],vs[i].y);}
                        foreach(var p in vs){int lado=p.x<0?0:1;if(p.y<mins[lado]+.008f){bases[lado]+=p;cont[lado]++;}}
                        for(int l=0;l<2;l++){if(cont[l]==0)throw new InvalidDataException("Base do retrovisor ausente");bases[l]/=cont[l];}
                        for(int i=0;i<vs.Length;i++){int lado=vs[i].x<0?0:1;float sinal=lado==0?-1:1;var apoio=new Vector3(sinal*(m.riderGrip.x-.065f),m.riderGrip.y+.012f,m.riderGrip.z+.025f);vs[i]=f.transform.InverseTransformPoint(m.leanPivot.TransformPoint(vs[i]+apoio-bases[lado]));}
                        mesh.vertices=vs;mesh.RecalculateBounds();mesh.RecalculateNormals();f.sharedMesh=mesh;
                    }
                    // Correção permanente da malha na autoria, com a moto em pose neutra.
                    if(slot.tipo==MotoSlot.Paralama||slot.tipo==MotoSlot.Rabeta)
                    foreach(var f in original.GetComponentsInChildren<MeshFilter>())
                    {
                        var mesh=UnityEngine.Object.Instantiate(f.sharedMesh);var vs=mesh.vertices;var wheel=m.wheelVisuals[slot.tipo==MotoSlot.Paralama?0:1];var eixo=m.leanPivot.InverseTransformPoint(wheel.position);
                        for(int i=0;i<vs.Length;i++){var p=m.leanPivot.InverseTransformPoint(f.transform.TransformPoint(vs[i]));var d=p-eixo;float r=new Vector2(d.y,d.z).magnitude;float folga=m.wheelRadius+.035f;if(Mathf.Abs(d.x)<.12f&&d.y>m.wheelRadius*.3f&&r<folga&&r>m.wheelRadius*.5f){d.y*=folga/r;d.z*=folga/r;vs[i]=f.transform.InverseTransformPoint(m.leanPivot.TransformPoint(eixo+d));}}
                        mesh.vertices=vs;mesh.RecalculateNormals();mesh.RecalculateBounds();f.sharedMesh=mesh;
                    }
                    var encaixe=new MotoOficinaPerfil.Encaixe{slot=slot.tipo,variante=variante.id,recurso="Pecas/Encaixes/"+nome,pai=MotoOficinaPerfil.Caminho(original.parent,m.leanPivot),posicao=original.localPosition,rotacao=original.localRotation,escala=original.localScale,articulacao=slot.tipo==MotoSlot.Paralama?1:kind==2&&slot.tipo==MotoSlot.Escape?2:0,pivo=kind==2?new Vector3(0,.35f,-.18f):Vector3.zero};
                    var apoioAnterior=anterior?.EncaixePara(slot.tipo,variante.id);if(apoioAnterior!=null)encaixe.pes=apoioAnterior.pes;
                    var info=original.GetComponent<MotoPecaModelo>();bool primeiro=true;foreach(var f in original.GetComponentsInChildren<MeshFilter>()){var bounds=f.sharedMesh.bounds;for(int i=0;i<8;i++){var p=original.InverseTransformPoint(f.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));if(primeiro){info.volume=new Bounds(p,Vector3.zero);primeiro=false;}else info.volume.Encapsulate(p);}}
                    var copia=UnityEngine.Object.Instantiate(slot.objeto);copia.name=nome;
                    foreach(var tag in copia.GetComponentsInChildren<PecaInstalada>())UnityEngine.Object.DestroyImmediate(tag);
                    foreach(var art in copia.GetComponentsInChildren<PecaArticulada>())UnityEngine.Object.DestroyImmediate(art);
                    foreach(var f in copia.GetComponentsInChildren<MeshFilter>())f.sharedMesh=Guardar(f.sharedMesh,"moto_"+kind);
                    foreach(var r in copia.GetComponentsInChildren<Renderer>()){var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++)mats[i]=Guardar(mats[i],"moto_"+kind);r.sharedMaterials=mats;}
                    PrefabUtility.SaveAsPrefabAsset(copia,Base+"Encaixes/"+nome+".prefab");UnityEngine.Object.DestroyImmediate(copia);encaixes.Add(encaixe);
                    relatorio.AppendLine(kind+" | "+slot.tipo+" | "+variante.id+" | pai="+encaixe.pai+" pos="+encaixe.posicao.ToString("F5")+" rot="+encaixe.rotacao.eulerAngles.ToString("F3")+" escala="+encaixe.escala.ToString("F5"));
                }
                montagem.CancelarPrevia();
            }
            perfil.encaixes=encaixes.ToArray();Salvar(perfil,Base+"Perfis/moto_"+kind+".asset");
        }
        Directory.CreateDirectory("Logs/oficina_modular");File.WriteAllText("Logs/oficina_modular/perfis_preparados.txt",relatorio.ToString());
    }
}
#endif
