using UnityEngine;

namespace KxMotos
{
    public partial class ChaseCamera
    {
        readonly RaycastHit[] soloHits=new RaycastHit[32];
        MotoController motoDoPlano;bool planoAPe;
        uint resetDoPlano;
        Vector3 posicaoDoPlano,normalDoPlano=Vector3.up;
        float yDoPlano;
        Collider soloDoPlano;
        const float RaioCamera=.18f, FolgaSolo=.24f;

        void ReiniciarTerreno(){motoDoPlano=null;soloDoPlano=null;normalDoPlano=Vector3.up;}
        bool AmbienteCamera(Collider col)
        {
            if(col==null||col.isTrigger||col.gameObject.layer==4)return false;
            Transform t=col.transform;
            if(moto!=null&&t.IsChildOf(moto.transform))return false;
            if(Rider.Instance!=null&&t.IsChildOf(Rider.Instance.transform))return false;
            if(walker!=null&&t.IsChildOf(walker))return false;
            return col.attachedRigidbody==null||col.attachedRigidbody.isKinematic;
        }
        bool AmostrarRua(Vector3 ponto,float referencia,out RaycastHit escolhido)
        {
            escolhido=default;
            int n=Physics.RaycastNonAlloc(new Vector3(ponto.x,referencia+1.5f,ponto.z),Vector3.down,soloHits,32f,Physics.DefaultRaycastLayers&~(1<<4),QueryTriggerInteraction.Ignore);
            float melhor=float.MaxValue;
            for(int i=0;i<n;i++){var h=soloHits[i];if(h.normal.y>.45f&&AmbienteCamera(h.collider)&&h.distance<melhor){melhor=h.distance;escolhido=h;}}
            if(melhor<float.MaxValue)return true;
            // Recuperação quando a câmera entra com uma pose antiga ou o corpo já está sob a rua.
            // Só usada na ausência de piso próximo; não troca o piso inferior por um viaduto acima.
            n=Physics.RaycastNonAlloc(new Vector3(ponto.x,referencia+32f,ponto.z),Vector3.down,soloHits,64f,Physics.DefaultRaycastLayers&~(1<<4),QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){var h=soloHits[i];float custo=Mathf.Abs(h.point.y-referencia);if(h.normal.y>.45f&&AmbienteCamera(h.collider)&&custo<melhor){melhor=custo;escolhido=h;}}
            return melhor<float.MaxValue;
        }
        float PreverRua(Vector3 ponto)=>yDoPlano-(normalDoPlano.x*(ponto.x-posicaoDoPlano.x)+normalDoPlano.z*(ponto.z-posicaoDoPlano.z))/Mathf.Max(.45f,normalDoPlano.y);
        float AtualizarPlanoCamera(float dt)
        {
            bool aPe=walker!=null;Vector3 p=aPe?walker.position:moto.transform.position;
            bool iniciar=planoAPe!=aPe||!alturaPronta||motoDoPlano!=moto||resetDoPlano!=moto.ResetSequence||(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(posicaoDoPlano.x,posicaoDoPlano.z))>25f);
            float previsao=iniciar?p.y:PreverRua(p);
            float referencia=iniciar?(!aPe&&moto.Grounded&&moto.TemApoio?moto.PlanoApoioY:p.y):previsao;
            if(!aPe&&moto.Grounded&&moto.TemApoio)referencia=moto.PlanoApoioY;
            if(AmostrarRua(p,referencia,out var hit))
            {
                if(iniciar){alturaSobreRua=aPe?Mathf.Clamp(p.y-hit.point.y,0f,.15f):moto.Grounded?Mathf.Clamp(p.y-hit.point.y,-.05f,.18f):.05f;pivotY=hit.point.y+alturaSobreRua;}
                else
                {
                    // Feed-forward da inclinação do piso: a altura acompanha a ladeira sem atraso de velocidade.
                    // O filtro trata apenas desvios pequenos/irregularidades, dentro de uma faixa segura.
                    float previsto=pivotY+previsao-yDoPlano,alvo=hit.point.y+alturaSobreRua;
                    // Moto acima da rua (salto, crista, queda de um desnível): a câmera sobe junto. Antes a altura
                    // ficava presa a ±18 cm da rua e a moto saía do quadro. A folga de 6 cm deixa a suspensão
                    // trabalhar no chão sem balançar a câmera.
                    if(!aPe)alvo=Mathf.Max(alvo,p.y+alturaSobreRua-.06f);
                    pivotY=Mathf.Clamp(Mathf.Lerp(previsto,alvo,1-Mathf.Exp(-8f*dt)),alvo-.18f,alvo+.18f);
                }
                alturaPronta=true;planoAPe=aPe;motoDoPlano=moto;resetDoPlano=moto.ResetSequence;posicaoDoPlano=p;yDoPlano=hit.point.y;normalDoPlano=hit.normal;soloDoPlano=hit.collider;
            }
            else if(iniciar){pivotY=p.y;alturaPronta=false;}
            return pivotY;
        }
        bool PisoSobCamera(Vector3 ponto,out float y)
        {
            float esperado=alturaPronta?PreverRua(ponto):ponto.y-.8f;
            var ray=new Ray(new Vector3(ponto.x,Mathf.Max(esperado+.8f,ponto.y+.25f),ponto.z),Vector3.down);
            // Usa o piso selecionado sob a moto para não confundir teto/viaduto com chão.
            if(soloDoPlano!=null&&soloDoPlano.Raycast(ray,out var h,32f)&&h.normal.y>.45f){y=h.point.y;return true;}
            if(AmostrarRua(ponto,esperado,out h)){y=h.point.y;return true;}
            y=0;return false;
        }
        Vector3 ProtegerSolo(Vector3 foco,Vector3 pos)
        {
            if(!PisoSobCamera(pos,out float piso)||pos.y>=piso+FolgaSolo)return pos;
            // Aproxima pelo braço, em vez de elevar a câmera até virar uma vista do alto.
            Vector3 extremo=pos;float lo=0,hi=1;
            for(int i=0;i<8;i++){float u=(lo+hi)*.5f;Vector3 p=Vector3.Lerp(foco,extremo,u);if(!PisoSobCamera(p,out float y)||p.y>=y+FolgaSolo)lo=u;else hi=u;}
            pos=Vector3.Lerp(foco,extremo,lo);
            if(PisoSobCamera(pos,out piso))pos.y=Mathf.Max(pos.y,piso+FolgaSolo);
            return pos;
        }
    }
}
