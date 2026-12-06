using UnityEngine;

namespace KxMotos
{
    /// <summary>Eventos finitos de desaceleração e pulsos do corte real. Valores de som/ritmo
    /// são calibrações do jogo, sem alterar torque ou o giro do limitador.</summary>
    public sealed class EstalosEscape
    {
        float carga,janela,espera,intervaloCorte,timerAthlon;bool armado;int restantes;uint rng=1729;
        public bool UltimoAthlon {get;private set;}
        float Sorteio(){rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;return (rng&0xFFFFFF)/16777216f;}
        public void Reset(){carga=janela=espera=intervaloCorte=timerAthlon=0f;armado=false;restantes=0;UltimoAthlon=false;}
        public void Reducao(bool props,float giro)
        {if(props&&giro>.45f){restantes=1;janela=.25f;espera=.06f;}}
        public float Passo(float dt,bool motor,bool caida,bool guardada,float acelerador,float giro,
                           bool props,bool athlon,bool cortando,float original,bool doisPassos)
        {
            if(dt<=0f)return 0f;
            UltimoAthlon=false;
            if(!motor||caida||guardada){Reset();return 0f;}
            // Preserva os dois regimes sonoros anteriores do módulo: corte e desaceleração.
            if(athlon&&(cortando&&acelerador>.1f||!cortando&&acelerador<.1f&&giro>.3f))
            {
                restantes=0;janela=0f;armado=false;carga=0f;timerAthlon-=dt;
                if(timerAthlon>0f)return 0f;
                float nivel=props?Mathf.Max(original+.35f,.75f):original;
                nivel=Mathf.Clamp01(Mathf.Max(nivel+.2f,.6f));UltimoAthlon=true;
                if(cortando){timerAthlon=.06f+.06f*Sorteio();return (.6f+.4f*Sorteio())*nivel;}
                float rk=Mathf.InverseLerp(.3f,.9f,giro);
                timerAthlon=Mathf.Lerp(.2f,.07f,rk)*Mathf.Lerp(.7f,1.3f,Sorteio());
                return Mathf.Lerp(.45f,.95f,rk)*nivel*Mathf.Lerp(.8f,1.05f,Sorteio());
            }
            intervaloCorte=Mathf.Max(0f,intervaloCorte-dt);
            if(cortando&&acelerador>.1f)
            {
                restantes=0;janela=0f;carga+=dt;if(carga>=.08f)armado=true;
                if(intervaloCorte>0f)return 0f;
                intervaloCorte=.32f;
                return original>.1f&&Sorteio()<.22f?.10f+.08f*Sorteio():0f;
            }
            if(acelerador>.35f&&giro>.25f)
            {carga+=dt;if(carga>=.08f)armado=true;}
            if(acelerador>.18f){restantes=0;janela=0f;}
            if(armado&&acelerador<.12f)
            {
                armado=false;carga=0f;
                if(giro>(props?.35f:.60f))
                {
                    restantes=props?3+(Sorteio()>.65f?1:0):(original>.15f&&Sorteio()<.35f?1:0);
                    janela=props?.75f:.25f;espera=.025f;
                }
            }
            if(acelerador<.12f)carga=0f;
            if(restantes<=0||janela<=0f||acelerador>.18f||giro<.28f){restantes=0;return 0f;}
            janela-=dt;espera-=dt;if(espera>0f)return 0f;
            restantes--;espera=.13f+.07f*Sorteio();
            float energia=props?Mathf.Lerp(.15f,.36f,Mathf.Clamp01(giro)):.08f*original;
            return Mathf.Min(.32f,energia*Mathf.Lerp(.50f,1f,Mathf.Clamp01(janela/.75f))*(.85f+.15f*Sorteio()));
        }
    }
}
