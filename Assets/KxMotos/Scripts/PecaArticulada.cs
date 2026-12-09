using UnityEngine;

namespace KxMotos
{
    /// <summary>Encaixe mecânico: curso do garfo ou unidade oscilante de scooter. Pivô definido no perfil individual.</summary>
    [DefaultExecutionOrder(120)]
    public sealed class PecaArticulada:MonoBehaviour
    {
        MotoController moto;int articulacao;Vector3 pivo,pos;Quaternion rot;
        public Matrix4x4 MatrizNeutra=>transform.parent.localToWorldMatrix*Matrix4x4.TRS(pos,rot,transform.localScale);
        public void Configurar(MotoController m,int a,Vector3 ponto){moto=m;articulacao=a;pivo=ponto;pos=transform.localPosition;rot=transform.localRotation;}
        void LateUpdate()
        {
            if(moto==null)return;transform.localPosition=pos;transform.localRotation=rot;
            if(articulacao==1)transform.position+=moto.leanPivot.TransformVector(moto.DeltaSuspensaoFrente);
            if(articulacao==2)
            {
                float comprimento=Mathf.Max(.1f,Mathf.Abs(moto.rearContactZ-pivo.z));float angulo=Mathf.Atan2(moto.DeltaSuspensaoTras.y,comprimento)*Mathf.Rad2Deg;
                transform.RotateAround(moto.leanPivot.TransformPoint(pivo),moto.leanPivot.right,angulo);
            }
        }
    }
}
