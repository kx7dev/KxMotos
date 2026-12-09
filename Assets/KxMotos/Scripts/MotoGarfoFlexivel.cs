using UnityEngine;

namespace KxMotos
{
    /// <summary>Sanfona autorada no Blender: boca superior fixa, inferior no
    /// slider. Dois ossos no GPU, sem copiar vértices durante o gameplay.</summary>
    [DefaultExecutionOrder(120)]
    public sealed class MotoGarfoFlexivel:MonoBehaviour
    {
        MotoController moto;Transform inferior;
        public void Configurar(MotoController m,Mesh mesh)
        {
            moto=m;var antigo=GetComponent<MeshRenderer>();var filtro=GetComponent<MeshFilter>();
            // Unity substitui o MeshRenderer ao adicionar um SkinnedMeshRenderer
            // no mesmo objeto. Ler os materiais antes dessa substituição.
            var materiais=antigo.sharedMaterials;var sombras=antigo.shadowCastingMode;bool recebe=antigo.receiveShadows;antigo.enabled=false;
            var novo=gameObject.AddComponent<SkinnedMeshRenderer>();novo.sharedMaterials=materiais;novo.shadowCastingMode=sombras;novo.receiveShadows=recebe;Destroy(filtro);
            inferior=new GameObject("Boca_inferior").transform;inferior.SetParent(transform,false);
            novo.sharedMesh=mesh;novo.bones=new[]{transform,inferior};novo.rootBone=transform;novo.updateWhenOffscreen=true;
            var b=mesh.bounds;b.Expand(.3f/Mathf.Max(.001f,transform.lossyScale.magnitude/Mathf.Sqrt(3f)));novo.localBounds=b;
        }
        void LateUpdate(){if(moto!=null&&inferior!=null)inferior.localPosition=transform.InverseTransformVector(moto.leanPivot.TransformVector(moto.DeltaSuspensaoFrente));}
    }
}
