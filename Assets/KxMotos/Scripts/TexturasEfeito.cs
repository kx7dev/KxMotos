using UnityEngine;

namespace KxMotos
{
    public static class TexturasEfeito
    {
        static Texture2D chama,faisca;static Mesh jato;
        public static Texture2D Chama
        {
            get
            {
                if(chama!=null)return chama;
                chama=new Texture2D(256,256,TextureFormat.RGBA32,true){name="Chama volumétrica em oito instantes",wrapMode=TextureWrapMode.Clamp};
                for(int frame=0;frame<8;frame++)for(int y=0;y<128;y++)for(int x=0;x<64;x++)
                {
                    float v=y/127f,u=x/63f*2f-1f,centro=Mathf.Sin(v*11f+frame*.77f)*.14f*v;
                    float largura=(.35f+.47f*Mathf.Pow(Mathf.Sin(v*Mathf.PI),.65f))*Mathf.Pow(1f-v,.22f);
                    largura*=.88f+.12f*Mathf.Sin(v*31f+frame*1.73f);
                    float d=Mathf.Abs(u-centro),a=Mathf.Pow(Mathf.Clamp01(1f-d/Mathf.Max(.001f,largura)),1.4f);
                    a*=Mathf.Pow(1f-v,.3f)*Mathf.SmoothStep(0f,1f,v/.025f);
                    a*=.70f+.30f*Mathf.Sin(x*.57f+y*.91f+frame)*Mathf.Sin(y*.28f-frame*.5f);
                    Color c=v<.24f?Color.Lerp(new Color(.22f,.43f,1f),new Color(.95f,.9f,.72f),v/.24f):Color.Lerp(new Color(1,.80f,.4f),new Color(1,.22f,.035f),(v-.24f)/.76f);
                    c=Color.Lerp(c,new Color(1,.35f,.06f),Mathf.Clamp01(d/Mathf.Max(.01f,largura))*.3f);c.a=a;
                    chama.SetPixel(frame%4*64+x,frame/4*128+y,c);
                }
                chama.Apply(true,true);return chama;
            }
        }
        public static Texture2D Faisca
        {
            get
            {
                if(faisca!=null)return faisca;
                faisca=new Texture2D(32,32,TextureFormat.RGBA32,true){name="Grão incandescente suave",wrapMode=TextureWrapMode.Clamp};
                for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                {float d=new Vector2(x/31f*2f-1f,y/31f*2f-1f).magnitude;faisca.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1f-d),1.5f)));}
                faisca.Apply(true,true);return faisca;
            }
        }
        public static Mesh Jato
        {
            get
            {
                if(jato!=null)return jato;
                const int planos=4,segmentos=10;var v=new Vector3[planos*(segmentos+1)*2];var uv=new Vector2[v.Length];var f=new int[planos*segmentos*6];
                for(int i=0;i<planos;i++)
                {
                    float a=i*Mathf.PI/planos;
                    for(int s=0;s<=segmentos;s++)
                    {
                        float z=s/(float)segmentos,ang=a+z*.45f;Vector3 r=new Vector3(Mathf.Cos(ang),Mathf.Sin(ang),0)*.5f;
                        Vector3 centro=new Vector3(Mathf.Sin(z*11f+a)*.08f*z,Mathf.Cos(z*13f-a)*.04f*z,z);int k=(i*(segmentos+1)+s)*2;
                        v[k]=centro-r;v[k+1]=centro+r;uv[k]=new Vector2(0,z);uv[k+1]=new Vector2(1,z);
                        if(s<segmentos){int j=(i*segmentos+s)*6;f[j]=k;f[j+1]=k+1;f[j+2]=k+3;f[j+3]=k;f[j+4]=k+3;f[j+5]=k+2;}
                    }
                }
                jato=new Mesh{name="Línguas curvas de chama em quatro planos"};jato.vertices=v;jato.uv=uv;jato.triangles=f;jato.RecalculateNormals();jato.RecalculateBounds();return jato;
            }
        }
    }
}
