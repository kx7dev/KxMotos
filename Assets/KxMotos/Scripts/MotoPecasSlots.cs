using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Gravado em saves, perfis e rede pelo número: só acrescentar no fim.</summary>
    public enum MotoSlot { Escape, Bolha, Frente, Rabeta, Placa, Retrovisores, Paralama, Painel, SetasFrente, SetasTras, Bagagem, Carenagem, LuzFarol, LuzSetas, LuzLanterna, LuzPartida }

    /// <summary>Particionamento de superfícies: mantém ossos, chassis, motor e comandos intactos.</summary>
    public static class MotoPecasSlots
    {
        public static string Texto(Renderer r, Transform raiz)
        {
            string s="";for(var t=r.transform;t!=null&&t!=raiz;t=t.parent)s+="/"+t.name;
            return s.ToLowerInvariant();
        }
        static bool Tem(string s, params string[] tt){foreach(var t in tt)if(s.Contains(t))return true;return false;}
        public static int Classificar(int tipo,string path,string material,Vector3 p,MotoController m)
        {
            // As três importações novas recebem partições integrais do Blender.
            // Não aplicar os recortes por centróide das motos antigas nesses rigs.
            if(tipo>=6)return -1;
            material=material.ToLowerInvariant();
            if(tipo==2&&Tem(path,"cylinder.018_39","plane.080_74","plane.081_75","plane.082_76","plane.083_77","plane.084_78")&&p.x>.13f&&p.z<-.34f&&p.y>.23f&&p.y<.51f)return (int)MotoSlot.Escape;
            bool escape=tipo==0?path.Contains("/escape"):tipo==1?path.Contains("escape remov"):tipo==2?Tem(path,"cube.048_28","circle.022_15"):tipo==3?path.Contains("silenciador"):tipo==4?Tem(path,"cb_modelo_gta394_16","plane069_262","plane069_1_263","cylinder002_207"):material.Contains("bmw_m1krr_exhaust");
            if(escape)
            {
                if(tipo==1||tipo==2||tipo==3||tipo==4)return (int)MotoSlot.Escape;
                if(tipo==0)return p.z<.11f&&p.y<.53f?(int)MotoSlot.Escape:-1;
                var boca=m.leanPivot.InverseTransformPoint(m.exhaust.transform.position);
                var eixo=m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward).normalized;
                float comprimento=ComprimentoEscape(tipo);var d=p-boca;float z=Vector3.Dot(d,eixo);
                if(z>-(comprimento+.06f)&&z<.09f&&(d-eixo*z).sqrMagnitude<.18f*.18f)return (int)MotoSlot.Escape;
                return -1;
            }
            if(Tem(path,"escapamento","silenciador")||Tem(material,"exhaust","motor","engine","pneu","tire","quadro","chain","corrente","banco","seat","couro","leather"))return -1;
            bool placa=Tem(path,"placa","license","plateholder")||material.Contains("placa");
            if(tipo==2&&Mathf.Abs(p.x)<.13f&&p.y>.31f&&p.y<.68f&&p.z<-.74f)placa=true;
            if(tipo==4&&Mathf.Abs(p.x)<.13f&&p.y>.35f&&p.y<.74f&&p.z<-.84f)placa=true;
            if(placa)return (int)MotoSlot.Placa;
            bool espelho=Tem(path,"retrovisor","mirror")||material.Contains("espelho");
            if(espelho&&Mathf.Abs(p.x)>.12f&&p.y>m.riderGrip.y-.08f)return (int)MotoSlot.Retrovisores;
            if(tipo==0&&path.Contains("suporte retrovisor")&&p.y>1.29f)return (int)MotoSlot.Retrovisores;
            bool bolha=Tem(path,"bolha","windshield","windscreen","parabrisa","para-brisa")||material.Contains("bolha");
            if(tipo==0&&path.Contains("carenagem")&&p.y>.98f&&p.z>.35f&&Mathf.Abs(p.x)<.27f)bolha=true;
            if(tipo==5&&material.Contains("glass_500px")&&Mathf.Abs(p.x)<.235f&&p.y>.91f)bolha=true;
            if(bolha)return (int)MotoSlot.Bolha;
            if(Tem(material,"plastic","plastico","pintura","paint","carbon","azul","vehicle_generic")&&p.z>m.frontContactZ-.24f&&p.z<m.frontContactZ+.29f&&p.y>m.wheelRadius*1.6f&&p.y<m.wheelRadius*2.34f&&Mathf.Abs(p.x)<.13f)return (int)MotoSlot.Paralama;
            if(Tem(path,"manopla","handle","bengala","canela","fork","freio","brake","pedal","painel","cabos","cockpit","dials")||Tem(material,"cockpit","painel","speedometer","tachometer","needle"))return -1;
            bool plastico=Tem(material,"plastic","plastico","pintura","paint","body","carbon","azul","vermelho","vehicle_generic");
            if(p.z<m.riderHip.z-.08f&&p.y>m.riderHip.y-.28f&&p.y<m.riderHip.y+.17f&&(Tem(material,"lanterna","rgbab60000ff","taillight")||Tem(path,"rearlight","taillight")))return (int)MotoSlot.Rabeta;
            bool farol=Tem(material,"farol","headlight")||path.Contains("headlight");
            if(farol&&p.z>.10f&&p.y>m.wheelRadius*1.25f)return (int)MotoSlot.Frente;
            bool carenagem=Tem(path,"carenagem","fairing");
            if(tipo==1&&path.Contains("bikefront")&&p.z>.35f&&p.y>.77f&&p.y<1.015f&&Mathf.Abs(p.x)<.165f&&Tem(material,"plastic","metalbase","farol","headlight"))return (int)MotoSlot.Frente;
            if(tipo!=1&&p.z>.31f&&p.y>.52f&&(carenagem||farol||plastico)&&!path.Contains("protetor_mao"))
            {
                if(tipo==0&&!carenagem&&!farol)return -1;
                if(tipo==5&&Tem(material,"plastic_d8","plastic.001","plastic.002"))return -1;
                if(Mathf.Abs(p.x)<.43f&&p.y<m.riderGrip.y+.1f)return (int)MotoSlot.Frente;
            }
            if(plastico&&p.z<m.riderHip.z-.08f&&p.y>m.riderHip.y-(tipo==1?.36f:.24f)&&p.y<m.riderHip.y+.17f)
                return (int)MotoSlot.Rabeta;
            if(plastico&&p.z<m.rearContactZ-.12f&&p.y<m.riderHip.y-.20f&&p.y>.35f&&Mathf.Abs(p.x)<.14f)
                return (int)MotoSlot.Placa;
            if(plastico&&p.z>m.frontContactZ-.24f&&p.z<m.frontContactZ+.29f&&p.y>m.wheelRadius*1.6f&&p.y<m.wheelRadius*2.34f&&Mathf.Abs(p.x)<.13f)
                return (int)MotoSlot.Paralama;
            return -1;
        }
        static readonly float[] comprimentos={.29f,.48f,.42f,.45f,.36f,.60f,.35f,.45f,.32f};
        public static float ComprimentoEscape(int t)=>comprimentos[Mathf.Clamp(t,0,comprimentos.Length-1)];
        public static Vector3[] PoseSkin(SkinnedMeshRenderer skin)
        {
            var src=skin.sharedMesh;var v=src.vertices;var w=src.boneWeights;var bind=src.bindposes;var bones=skin.bones;
            if(w.Length!=v.Length||bind.Length==0)return v;
            var matrizes=new Matrix4x4[bind.Length];
            for(int i=0;i<matrizes.Length;i++)matrizes[i]=i<bones.Length&&bones[i]!=null?skin.transform.worldToLocalMatrix*bones[i].localToWorldMatrix*bind[i]:Matrix4x4.identity;
            Vector3 P(Vector3 p,int bone)=>bone<matrizes.Length?matrizes[bone].MultiplyPoint3x4(p):p;
            var pose=new Vector3[v.Length];for(int i=0;i<v.Length;i++){var b=w[i];pose[i]=P(v[i],b.boneIndex0)*b.weight0+P(v[i],b.boneIndex1)*b.weight1+P(v[i],b.boneIndex2)*b.weight2+P(v[i],b.boneIndex3)*b.weight3;}
            return pose;
        }

        public static void Separar(MotoController m,int tipo,Dictionary<MotoSlot,List<Renderer>> grupos,List<Mesh> geradas,List<MotoOficinaPerfil.Original> extracao=null)
        {
            foreach(MotoSlot s in Enum.GetValues(typeof(MotoSlot)))grupos[s]=new List<Renderer>();
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>(true))
            {
                if(!r.enabled||!r.gameObject.activeInHierarchy||!(r is MeshRenderer||r is SkinnedMeshRenderer)||r.GetComponentInParent<Rider>()!=null||r.GetComponentInParent<ExhaustFx>()!=null||Tem(r.name,"TampaRabeta","InteriorRabeta","MioloDaRabeta"))continue;
                if(MotoRodas.Indice(r,m)>=0)continue;
                var mf=r.GetComponent<MeshFilter>();var sk=r as SkinnedMeshRenderer;Mesh src=mf!=null?mf.sharedMesh:sk!=null?sk.sharedMesh:null;
                if(src==null||!src.isReadable)continue;
                string path=Texto(r,m.leanPivot);var mats=r.sharedMaterials;
                var buckets=new Dictionary<int,List<int>[]>();var v=src.vertices;Vector3[] pose=v;Mesh baked=null;
                if(sk!=null)pose=PoseSkin(sk);
                var matrix=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;
                for(int s=0;s<src.subMeshCount;s++)
                {
                    if(src.GetTopology(s)!=MeshTopology.Triangles)continue;
                    var tri=src.GetTriangles(s);string material=s<mats.Length&&mats[s]!=null?mats[s].name:"";
                    for(int j=0;j<tri.Length;j+=3)
                    {
                        var p=matrix.MultiplyPoint3x4((pose[tri[j]]+pose[tri[j+1]]+pose[tri[j+2]])/3f);
                        int slot=Classificar(tipo,path,material,p,m);
                        if(!buckets.TryGetValue(slot,out var listas)){listas=new List<int>[src.subMeshCount];for(int n=0;n<listas.Length;n++)listas[n]=new List<int>();buckets.Add(slot,listas);}
                        listas[s].Add(tri[j]);listas[s].Add(tri[j+1]);listas[s].Add(tri[j+2]);
                    }
                }
                if(baked!=null)UnityEngine.Object.Destroy(baked);
                if(buckets.Count==0||buckets.Count==1&&buckets.ContainsKey(-1))continue;
                if(buckets.Count==1)
                {
                    foreach(int key in buckets.Keys)if(key>=0){grupos[(MotoSlot)key].Add(r);extracao?.Add(new MotoOficinaPerfil.Original{caminho=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot),inteiro=key});}
                    continue;
                }
                var registro=new MotoOficinaPerfil.Original{caminho=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot)};var fragmentos=new List<MotoOficinaPerfil.Fragmento>();
                foreach(var kv in buckets)
                {
                    Mesh mesh=Recortar(src,kv.Value,src.name+"_slot_"+kv.Key);geradas.Add(mesh);
                    if(kv.Key==-1){registro.fixa=mesh;if(mf!=null)mf.sharedMesh=mesh;else sk.sharedMesh=mesh;continue;}
                    fragmentos.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)kv.Key,malha=mesh});
                    var g=new GameObject("Original_"+((MotoSlot)kv.Key));g.layer=r.gameObject.layer;g.transform.SetParent(r.transform,false);
                    Renderer clone;
                    if(sk!=null){var k=g.AddComponent<SkinnedMeshRenderer>();k.sharedMesh=mesh;k.bones=sk.bones;k.rootBone=sk.rootBone;k.localBounds=sk.localBounds;k.updateWhenOffscreen=sk.updateWhenOffscreen;clone=k;}
                    else {g.AddComponent<MeshFilter>().sharedMesh=mesh;clone=g.AddComponent<MeshRenderer>();}
                    clone.sharedMaterials=mats;clone.shadowCastingMode=r.shadowCastingMode;clone.receiveShadows=r.receiveShadows;
                    grupos[(MotoSlot)kv.Key].Add(clone);
                }
                if(!buckets.ContainsKey(-1))r.enabled=false;
                registro.fragmentos=fragmentos.ToArray();extracao?.Add(registro);
            }
        }
        public static Mesh Recortar(Mesh src,List<int>[] indices,string nome)
        {
            var v=src.vertices;var n=src.normals;var uv=src.uv;var tg=src.tangents;var cr=src.colors;var bones=src.boneWeights;
            var mapa=new Dictionary<int,int>();var vs=new List<Vector3>();var ns=new List<Vector3>();var uvs=new List<Vector2>();var tgs=new List<Vector4>();var cs=new List<Color>();var bs=new List<BoneWeight>();
            var tris=new List<int>[indices.Length];
            for(int s=0;s<indices.Length;s++)
            {
                tris[s]=new List<int>();foreach(int i in indices[s])
                {
                    if(!mapa.TryGetValue(i,out int id)){id=vs.Count;mapa.Add(i,id);vs.Add(v[i]);if(n.Length==v.Length)ns.Add(n[i]);if(uv.Length==v.Length)uvs.Add(uv[i]);if(tg.Length==v.Length)tgs.Add(tg[i]);if(cr.Length==v.Length)cs.Add(cr[i]);if(bones.Length==v.Length)bs.Add(bones[i]);}
                    tris[s].Add(id);
                }
            }
            var mesh=new Mesh{name=nome,indexFormat=vs.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};mesh.SetVertices(vs);mesh.subMeshCount=tris.Length;
            for(int i=0;i<tris.Length;i++)mesh.SetTriangles(tris[i],i,false);
            if(ns.Count>0)mesh.SetNormals(ns);else mesh.RecalculateNormals();if(uvs.Count>0)mesh.SetUVs(0,uvs);if(tgs.Count>0)mesh.SetTangents(tgs);if(cs.Count>0)mesh.SetColors(cs);if(bs.Count>0){mesh.boneWeights=bs.ToArray();mesh.bindposes=src.bindposes;}
            for(int canal=1;canal<8;canal++)
            {
                var fonteUv=new List<Vector4>();src.GetUVs(canal,fonteUv);if(fonteUv.Count!=v.Length)continue;
                var destinoUv=new Vector4[vs.Count];foreach(var par in mapa)destinoUv[par.Value]=fonteUv[par.Key];mesh.SetUVs(canal,destinoUv);
            }
            mesh.RecalculateBounds();return mesh;
        }
    }
}
