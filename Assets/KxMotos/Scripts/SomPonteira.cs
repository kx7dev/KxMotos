using UnityEngine;

namespace KxMotos
{
    /// <summary>Estalo curto, sem subgrave de explosão. PCM determinístico, sem chamadas Unity na síntese.</summary>
    public static class SomPonteira
    {
        public static float[] Gerar(int sampleRate,uint seed)
        {
            var dados=new float[Mathf.RoundToInt(sampleRate*.16f)];float lp=0f,hp=0f,media=0f;float coef=1f-Mathf.Exp(-2f*Mathf.PI*4200f/sampleRate);
            for(int i=0;i<dados.Length;i++)
            {
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;float n=(seed&0xFFFFFF)/8388608f-1f;
                float t=i/(float)sampleRate;lp+=(n-lp)*coef;
                float alto=lp-hp;hp=lp;
                float crack=alto*(Mathf.Exp(-t/.0045f)+.35f*(t>.008f?Mathf.Exp(-(t-.008f)/.003f):0f));
                float corpo=lp*Mathf.Exp(-t/.018f)*.22f;
                float grave=Mathf.Sin(2f*Mathf.PI*(110f-25f*t/.16f)*t)*Mathf.Exp(-t/.027f)*.12f;
                float ataque=Mathf.Clamp01(t/.0015f),fim=Mathf.Clamp01((.16f-t)/.008f);
                dados[i]=(crack*.8f+corpo+grave)*ataque*fim;media+=dados[i];
            }
            media/=dados.Length;float pico=0;
            for(int i=0;i<dados.Length;i++){dados[i]-=media;float fade=Mathf.Min(1f,Mathf.Min(i/24f,(dados.Length-1-i)/48f));dados[i]*=fade;pico=Mathf.Max(pico,Mathf.Abs(dados[i]));}
            if(pico>.72f)for(int i=0;i<dados.Length;i++)dados[i]*=.72f/pico;
            return dados;
        }
    }
}
