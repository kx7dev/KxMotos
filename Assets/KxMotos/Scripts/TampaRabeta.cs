using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    public struct SecaoRabeta {public Vector3 a,b;public bool espuma;}
    /// <summary>Miolo contínuo entre as carenagens separadas. Uma tampa por renderer deixava
    /// o espaço entre os painéis aberto, expondo o verso dos materiais e o interior vazio da PCX.</summary>
    public sealed class TampaRabeta
    {
        public readonly Mesh Malha=new Mesh{name="Miolo fechado da rabeta"};
        public readonly List<SecaoRabeta> Secoes=new List<SecaoRabeta>();
        readonly List<Vector3> vertices=new List<Vector3>(),normais=new List<Vector3>();
        readonly List<Vector2> uvs=new List<Vector2>();
        readonly List<int> plastico=new List<int>(),espuma=new List<int>();
        public int FacesEspuma=>espuma.Count/3;
        public int Faces=>plastico.Count/3+espuma.Count/3;
        Vector3 normal,v;float w;
        struct Faixa {public float min,max,foamMin,foamMax;public bool valida,foam;}
        Faixa Amostrar(float x,float minY)
        {
            var f=new Faixa{min=float.MaxValue,max=float.MinValue,foamMin=float.MaxValue,foamMax=float.MinValue};
            foreach(var s in Secoes)
            {
                if((s.a.x<=x)==(s.b.x<=x))continue;
                Vector3 p=Vector3.Lerp(s.a,s.b,(x-s.a.x)/(s.b.x-s.a.x));
                // O couro envolve também a parte de baixo do banco: o limite que exclui
                // suporte de placa/paralama não pode descartar a metade inferior da espuma.
                if(p.y<minY-(s.espuma?.20f:0f))continue;
                float y=Vector3.Dot(p,v);f.min=Mathf.Min(f.min,y);f.max=Mathf.Max(f.max,y);f.valida=true;
                if(s.espuma){f.foamMin=Mathf.Min(f.foamMin,y);f.foamMax=Mathf.Max(f.foamMax,y);f.foam=true;}
            }
            if(f.foam&&f.foamMax-f.foamMin<.024f)   // banco com fundo próprio já tem a espessura certa
            {
                // Alguns bancos são só uma casca de couro, sem volume interno no asset.
                // Insere 6,5 cm de espuma sob a capa, acompanhando a seção oblíqua do corte.
                float espessura=.065f/Mathf.Max(.45f,Mathf.Abs(v.y));
                f.foamMin=Mathf.Min(f.foamMin,f.foamMax-espessura);f.min=Mathf.Min(f.min,f.foamMin);
            }
            return f;
        }
        public void Atualizar(Vector4 plano,float minY)
        {
            vertices.Clear();normais.Clear();uvs.Clear();plastico.Clear();espuma.Clear();
            normal=new Vector3(plano.x,plano.y,plano.z);v=Vector3.Cross(normal,Vector3.right).normalized;w=plano.w;
            float min=float.MaxValue,max=float.MinValue;
            foreach(var s in Secoes){min=Mathf.Min(min,s.a.x,s.b.x);max=Mathf.Max(max,s.a.x,s.b.x);}
            if(max>min)
            {
                float passo=(max-min)/64f;
                for(int i=0;i<64;i++)
                {
                    float x0=min+i*passo,x1=x0+passo;
                    var centro=Amostrar((x0+x1)*.5f,minY);if(!centro.valida||centro.max-centro.min<.002f)continue;
                    var a=Amostrar(x0+.000001f,minY);var b=Amostrar(x1-.000001f,minY);
                    if(!a.valida)a=centro;if(!b.valida)b=centro;
                    if(centro.foam&&centro.foamMax-centro.foamMin>.002f)
                    {
                        if(!a.foam){a.foamMin=centro.foamMin;a.foamMax=centro.foamMax;}
                        if(!b.foam){b.foamMin=centro.foamMin;b.foamMax=centro.foamMax;}
                        a.foamMin=Mathf.Clamp(a.foamMin,a.min,a.max);a.foamMax=Mathf.Clamp(a.foamMax,a.foamMin,a.max);
                        b.foamMin=Mathf.Clamp(b.foamMin,b.min,b.max);b.foamMax=Mathf.Clamp(b.foamMax,b.foamMin,b.max);
                        Quad(x0,x1,a.min,b.min,a.foamMin,b.foamMin,false);
                        Quad(x0,x1,a.foamMin,b.foamMin,a.foamMax,b.foamMax,true);
                        Quad(x0,x1,a.foamMax,b.foamMax,a.max,b.max,false);
                    }
                    else Quad(x0,x1,a.min,b.min,a.max,b.max,false);
                }
            }
            Malha.Clear();Malha.SetVertices(vertices);Malha.SetNormals(normais);Malha.SetUVs(0,uvs);Malha.subMeshCount=2;
            Malha.SetTriangles(plastico,0);Malha.SetTriangles(espuma,1);Malha.RecalculateBounds();
        }
        void Quad(float x0,float x1,float lo0,float lo1,float hi0,float hi1,bool foam)
        {
            if(hi0-lo0<.00001f&&hi1-lo1<.00001f)return;
            int inicio=vertices.Count;
            void P(float x,float y)
            {
                vertices.Add(Vector3.right*x+v*y-normal*(w+.002f));normais.Add(-normal);uvs.Add(new Vector2(x,y)*8f);
            }
            P(x0,lo0);P(x1,lo1);P(x1,hi1);P(x0,hi0);
            var f=foam?espuma:plastico;
            f.Add(inicio);f.Add(inicio+2);f.Add(inicio+1);f.Add(inicio);f.Add(inicio+3);f.Add(inicio+2);
        }
    }
}
