using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        float olharArf,olharRoll,olharYaw;
        void AtualizarOlhar(float whK,float leanK,float lean,Vector3 right,Vector3 up,Vector3 fwd)
        {
            // A projeção de pivot.forward zera a 90° e inverte depois da vertical.
            // A direção do chassi conserva o rumo da rua durante o grau inteiro.
            Vector3 rumo=moto!=null?moto.transform.forward:Vector3.forward;
            Vector3 olhar=(fwd*.97f-up*.24f).normalized;
            Vector3 horizonte=(rumo*.97f-Vector3.up*.24f).normalized;
            olhar=Vector3.Slerp(olhar,horizonte,.7f*whK);
            Vector3 face=Vector3.ProjectOnPlane(head.TransformDirection(headFaceLocal),right);
            Vector3 alvo=Vector3.ProjectOnPlane(olhar,right);
            float arf=face.sqrMagnitude>.0001f&&alvo.sqrMagnitude>.0001f?Vector3.SignedAngle(face,alvo,right):0f;
            arf=Mathf.Clamp(arf+molejo.Aceno,-50f,55f);
            float roll=Mathf.Clamp(lean*.35f-troncoRoll*.35f+3f*whK,-18f,18f);
            float yaw=Mathf.Clamp(10f*leanK-6f*whK,-15f,15f);
            float dt=Time.deltaTime;
            olharArf=Mathf.MoveTowards(olharArf,arf,120f*dt);
            olharRoll=Mathf.MoveTowards(olharRoll,roll,90f*dt);
            olharYaw=Mathf.MoveTowards(olharYaw,yaw,90f*dt);
            // Uma única correção limitada, repartida entre duas articulações.
            // O solver antigo repetia até 70° duas vezes e podia hiperestender o pescoço.
            if(neck!=null)
            {Rot(neck,olharArf*.60f,right);Rot(neck,olharRoll*.3f,fwd);Rot(neck,olharYaw*.6f,up);}
            Rot(head,olharArf*(neck!=null?.4f:1f),right);
            Rot(head,olharRoll*(neck!=null?.7f:1f),fwd);Rot(head,olharYaw*(neck!=null?.4f:1f),up);
            RodarCorpo(neck, pivot, MolejoCorporal.Regiao.Pescoco);
            RodarCorpo(head, pivot, MolejoCorporal.Regiao.Cabeca);
        }
    }
}
