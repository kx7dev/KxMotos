using UnityEngine;

namespace KxMotos
{
    public partial class MotoController
    {
        float freqF=1.95f,freqR=2.05f,cursoF=0.14f,cursoR=0.15f,amortComp=0.5f,amortRet=0.68f,agilidade=1.1f;
        float massaF,massaR,sagBase,heave;
        readonly float[] compressaoSusp = new float[2];
        readonly bool[] contatoSusp = new bool[2];
        readonly Vector3[] eixosPos0 = new Vector3[2];
        Vector3 visualBasePos;
        Quaternion visualBaseRot=Quaternion.identity;
        public Vector3 DeltaSuspensaoFrente { get; private set; }
        public Vector3 DeltaSuspensaoTras { get; private set; }
        public float MovimentoSuspensao => heave;
        public float CompressaoFrente => compressaoSusp[0];
        public float CompressaoTras => compressaoSusp[1];

        void ConfigurarSuspensao(MotoFisica f)
        {
            freqF=f.FrequenciaFrente;freqR=f.FrequenciaTras;cursoF=f.CursoFrente;cursoR=f.CursoTras;
            amortComp=f.AmortCompressao;amortRet=f.AmortRetorno;agilidade=f.Agilidade;
            float frente=Mathf.Clamp(cgFromRear/Mathf.Max(1f,wheelbase),0.25f,0.75f);
            massaF=mass*frente;massaR=mass*(1f-frente);
            float lo=0f,hi=Mathf.Max(cursoF,cursoR)*1.3f;
            for(int i=0;i<20;i++)
            {
                float c=(lo+hi)*0.5f;
                float forca=SuspensaoFisica.Forca(c,0f,massaF,freqF,amortComp,amortRet,cursoF)+
                            SuspensaoFisica.Forca(c,0f,massaR,freqR,amortComp,amortRet,cursoR);
                if(forca>mass*G)hi=c;else lo=c;
            }
            sagBase=(lo+hi)*0.5f;
            for(int i=0;i<2;i++)
                if(wheelVisuals!=null&&i<wheelVisuals.Length&&wheelVisuals[i]!=null)eixosPos0[i]=wheelVisuals[i].localPosition;
            ResetSuspensao();
        }
        void ResetSuspensao()
        {
            heave=0f;compressaoSusp[0]=compressaoSusp[1]=0f;contatoSusp[0]=contatoSusp[1]=false;
            DeltaSuspensaoFrente=DeltaSuspensaoTras=Vector3.zero;
        }
        Vector3 AmostrarSuspensao(float dt,int mask)
        {
            Vector3 normal=Vector3.zero;
            for(int i=0;i<2;i++)
            {
                bool apoiada=i==0?wheelie<2f:wheelie>-2f;
                float z=i==0?frontContactZ:rearContactZ;
                Vector3 o=transform.TransformPoint(new Vector3(0f,restLength,z));
                contatoSusp[i]=false;
                if(apoiada&&Physics.Raycast(o,Vector3.down,out var hit,restLength+0.3f,mask,QueryTriggerInteraction.Ignore)&&hit.normal.y>0.45f)
                {
                    contatoSusp[i]=true;
                    grounded=true;normal+=hit.normal;
                    float comp=restLength-hit.distance;
                    float vel=(comp-prevComp[i])/Mathf.Max(dt,0.001f);
                    prevComp[i]=comp;compressaoSusp[i]=Mathf.Max(0f,comp);
                    float forca=SuspensaoFisica.Forca(comp,vel,i==0?massaF:massaR,i==0?freqF:freqR,amortComp,amortRet,i==0?cursoF:cursoR);
                    rb.AddForceAtPosition(hit.normal*forca,hit.point);
                }
                else {prevComp[i]=0f;compressaoSusp[i]=0f;}
            }
            return normal;
        }

        void AtualizarCursoVisual(float dt)
        {
            if(remote)return;
            int n=(contatoSusp[0]?1:0)+(contatoSusp[1]?1:0);
            float comp=n>0?(compressaoSusp[0]+compressaoSusp[1])/n:0f;
            float alvo=n>0?Mathf.Clamp(sagBase-comp,-Mathf.Max(cursoF,cursoR)*0.7f,0.045f):0f;
            heave=Mathf.Lerp(heave,alvo,1f-Mathf.Exp(-18f*dt));
        }
        public void ReceberSuspensao(float movimento,float arfagem)
        {
            if(!remote)return;
            heave=float.IsFinite(movimento)?Mathf.Clamp(movimento,-0.13f,0.05f):0f;
            suspArf=float.IsFinite(arfagem)?Mathf.Clamp(arfagem,-5f,4f):0f;
        }

        void AtualizarEixosSuspensao()
        {
            if(leanPivot==null||wheelVisuals==null)return;
            for(int i=0;i<Mathf.Min(2,wheelVisuals.Length);i++)
            {
                Transform eixo=wheelVisuals[i];if(eixo==null||eixo.parent==null)continue;
                Matrix4x4 paiNoCorpo=leanPivot.worldToLocalMatrix*eixo.parent.localToWorldMatrix;
                Vector3 noCorpo=paiNoCorpo.MultiplyPoint3x4(eixosPos0[i]);
                Vector3 baseMundo=transform.TransformPoint(visualBasePos+visualBaseRot*noCorpo);
                Vector3 atual=leanPivot.TransformPoint(noCorpo);
                Vector3 delta=baseMundo-atual;
                if(i==0&&Mathf.Abs(wheelie)<2f&&steerPivot!=null)
                {
                    Vector3 eixoGarfo=steerPivot.TransformDirection(steerAxis).normalized;
                    if(eixoGarfo.y>0.45f)delta=eixoGarfo*(delta.y/eixoGarfo.y);
                }
                eixo.position=atual+delta;
                if(i==0)DeltaSuspensaoFrente=leanPivot.InverseTransformVector(delta);
                else DeltaSuspensaoTras=leanPivot.InverseTransformVector(delta);
            }
        }
    }
}
