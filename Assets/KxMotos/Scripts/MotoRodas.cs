using UnityEngine;

namespace KxMotos
{
    /// <summary>Associação da geometria aos eixos, inclusive rigs cujos renderers
    /// ficam na raiz do modelo. Consultado na montagem, não no DSP ou por vértice/frame.</summary>
    public static class MotoRodas
    {
        public static int Indice(Renderer r,MotoController m)
        {
            if(r==null||m==null||m.wheelVisuals==null)return -1;
            for(int i=0;i<m.wheelVisuals.Length;i++)if(m.wheelVisuals[i]!=null&&r.transform.IsChildOf(m.wheelVisuals[i]))return i;
            if(!(r is SkinnedMeshRenderer sk)||sk.sharedMesh==null||!sk.sharedMesh.isReadable)return -1;
            var bones=sk.bones;var grupos=new int[bones.Length];for(int j=0;j<grupos.Length;j++){grupos[j]=-1;if(bones[j]!=null)for(int i=0;i<m.wheelVisuals.Length;i++)if(m.wheelVisuals[i]!=null&&bones[j].IsChildOf(m.wheelVisuals[i])){grupos[j]=i;break;}}
            var w=sk.sharedMesh.boneWeights;float a=0,b=0;
            void Soma(int i,float peso){if(i<0||i>=grupos.Length)return;if(grupos[i]==0)a+=peso;else if(grupos[i]==1)b+=peso;}
            foreach(var p in w){Soma(p.boneIndex0,p.weight0);Soma(p.boneIndex1,p.weight1);Soma(p.boneIndex2,p.weight2);Soma(p.boneIndex3,p.weight3);}
            return w.Length>0&&a>w.Length*.5f?0:w.Length>0&&b>w.Length*.5f?1:-1;
        }
        public static bool PneuVisivel(MotoController m,int eixo)
        {
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy)continue;bool pneu=false;
                foreach(var mat in r.sharedMaterials)if(mat!=null){string n=mat.name.ToLowerInvariant();if(n.Contains("pneu")||n.Contains("tyre")||n.Contains("tire")||n.Contains("borracha")||n.Contains("rubber")){pneu=true;break;}}
                if(!pneu||Indice(r,m)!=eixo)continue;var mf=r.GetComponent<MeshFilter>();var mesh=r is SkinnedMeshRenderer sk?sk.sharedMesh:mf!=null?mf.sharedMesh:null;if(mesh==null||mesh.vertexCount==0)continue;
                // Alguns GLBs reutilizam "tyre_r" também num pequeno disco do cubo.
                // Esse detalhe não pode substituir a presença da roda de borracha.
                var escala=r.transform.lossyScale;float alcance=mesh.bounds.extents.magnitude*Mathf.Max(Mathf.Abs(escala.x),Mathf.Abs(escala.y),Mathf.Abs(escala.z));if(alcance<m.wheelRadius*.75f)continue;
                for(int i=0;i<mesh.subMeshCount;i++)if(mesh.GetIndexCount(i)>0)return true;
            }
            return false;
        }
    }
}
