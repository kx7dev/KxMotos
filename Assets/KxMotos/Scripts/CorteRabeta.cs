using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Collections;

namespace KxMotos
{
    /// <summary>Corte real da malha, com UVs/normais interpolados e seção fechada em 48 colunas.
    /// Não modifica assets importados. O mesmo resultado participa de todos os passes URP.</summary>
    public sealed class CorteRabeta
    {
        struct Vertice
        {
            public Vector3 p,pose,n; public Vector2 uv; public Vector4 t; public Color cor;public BoneWeight peso;
            public static Vertice Lerp(Vertice a,Vertice b,float k) => new Vertice {
                p=Vector3.Lerp(a.p,b.p,k),pose=Vector3.Lerp(a.pose,b.pose,k),n=Vector3.Lerp(a.n,b.n,k).normalized,
                uv=Vector2.Lerp(a.uv,b.uv,k),t=Vector4.Lerp(a.t,b.t,k),cor=Color.Lerp(a.cor,b.cor,k),peso=MisturarPesos(a.peso,b.peso,k)};
        }
        struct Segmento {public Vector3 a,b;public BoneWeight peso;}
        Vertice[] original;
        Vector3[] fonteVertices,fonteNormais,fontePose;Vector2[] fonteUv;Vector4[] fonteTangentes;Color[] fonteCores;BoneWeight[] fontePesos;
        readonly int[][] indices;
        readonly bool[] banco;
        readonly bool[] corpo;
        public readonly List<SecaoRabeta> Secoes=new List<SecaoRabeta>();
        readonly Matrix4x4 paraMoto,paraMalha;
        readonly Matrix4x4[] pele,bindposes;
        readonly float limiteZ,minY;
        readonly List<Vector3> pontos=new List<Vector3>(),normais=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<Vector4> tangentes=new List<Vector4>();
        readonly List<Color> cores=new List<Color>();
        readonly List<BoneWeight> pesos=new List<BoneWeight>();
        readonly List<int>[] faces;
        readonly List<Segmento> segmentos=new List<Segmento>();
        readonly List<float> cruzamentos=new List<float>();
        readonly Vertice[] poligono=new Vertice[4];
        public readonly Mesh Malha;
        public int FacesEspuma { get; private set; }
        public int FacesCorte { get; private set; }
        public bool Modificada {get;private set;}

        public CorteRabeta(Mesh fonte,Matrix4x4 paraMoto,bool[] banco,float limiteZ,float minY,Vector3[] pose=null,Matrix4x4[] pele=null,bool[] corpo=null)
        {
            this.paraMoto=paraMoto;paraMalha=paraMoto.inverse;this.banco=banco;this.limiteZ=limiteZ;this.minY=minY;
            this.pele=pele;bindposes=fonte.bindposes;
            this.corpo=corpo;
            var v=fonte.vertices;var n=fonte.normals;var u=fonte.uv;var t=fonte.tangents;var c=fonte.colors;
            var bw=pele!=null?fonte.boneWeights:null;
            fonteVertices=v;fonteNormais=n;fontePose=pose;fonteUv=u;fonteTangentes=t;fonteCores=c;fontePesos=bw;
            indices=new int[fonte.subMeshCount][];faces=new List<int>[indices.Length+2];
            for(int i=0;i<indices.Length;i++)indices[i]=fonte.GetTopology(i)==MeshTopology.Triangles?fonte.GetTriangles(i):System.Array.Empty<int>();
            for(int i=0;i<faces.Length;i++)faces[i]=new List<int>();
            Malha=new Mesh {name=fonte.name+"_raspada",indexFormat=IndexFormat.UInt32};Malha.MarkDynamic();
        }
        float Dist(Vertice v,Vector4 plano)
        {
            Vector3 p=paraMoto.MultiplyPoint3x4(v.pose);
            return p.z>limiteZ?Mathf.Max(0.0001f,DesgasteRua.Distancia(plano,p)):DesgasteRua.Distancia(plano,p);
        }
        int Add(Vertice v)
        {
            int i=pontos.Count;pontos.Add(v.p);normais.Add(v.n);uv.Add(v.uv);tangentes.Add(v.t);cores.Add(v.cor);if(pele!=null)pesos.Add(v.peso);return i;
        }
        public void Atualizar(Vector4 plano,bool cortar)
        {
            Calcular(plano,cortar);AplicarMalha();
        }
        // Somente dados copiados da fonte e matemática de structs. Pode executar fora da thread do Unity.
        public void Calcular(Vector4 plano,bool cortar)
        {
            if(original==null)
            {
                var v=fonteVertices;var n=fonteNormais;var pose=fontePose;var u=fonteUv;var t=fonteTangentes;var c=fonteCores;var bw=fontePesos;
                original=new Vertice[v.Length];for(int i=0;i<v.Length;i++)original[i]=new Vertice{p=v[i],pose=pose!=null?pose[i]:v[i],n=n.Length==v.Length?n[i]:Vector3.up,uv=u.Length==v.Length?u[i]:Vector2.zero,t=t.Length==v.Length?t[i]:new Vector4(1,0,0,1),cor=c.Length==v.Length?c[i]:Color.white,peso=bw!=null&&bw.Length==v.Length?bw[i]:default};
                fonteVertices=fonteNormais=fontePose=null;fonteUv=null;fonteTangentes=null;fonteCores=null;fontePesos=null;
            }
            pontos.Clear();normais.Clear();uv.Clear();tangentes.Clear();cores.Clear();pesos.Clear();
            Secoes.Clear();
            foreach(var f in faces)f.Clear();FacesEspuma=FacesCorte=0;Modificada=false;
            // Mantém os vértices originais indexados: só triângulos que cruzam o plano precisam de novos vértices.
            foreach(var v in original)Add(v);
            for(int s=0;s<indices.Length;s++)
            {
                segmentos.Clear();var src=indices[s];var dst=faces[s];
                for(int k=0;k<src.Length;k+=3)
                {
                    Vertice a=original[src[k]],b=original[src[k+1]],c=original[src[k+2]];
                    float da=cortar?Dist(a,plano):1f,db=cortar?Dist(b,plano):1f,dc=cortar?Dist(c,plano):1f;
                    if(da>=0&&db>=0&&dc>=0){dst.Add(src[k]);dst.Add(src[k+1]);dst.Add(src[k+2]);continue;}
                    Modificada=true;
                    if(da<0&&db<0&&dc<0)continue;
                    int count=0;Vector3 p0=Vector3.zero,p1=Vector3.zero;int cortes=0;BoneWeight peso=default;
                    void Aresta(Vertice x,Vertice y,float dx,float dy)
                    {
                        if(dx>=0)poligono[count++]=x;
                        if((dx>=0)==(dy>=0))return;
                        Vertice v=Vertice.Lerp(x,y,dx/(dx-dy));poligono[count++]=v;
                        if(cortes++==0){p0=paraMoto.MultiplyPoint3x4(v.pose);peso=v.peso;}else p1=paraMoto.MultiplyPoint3x4(v.pose);
                    }
                    Aresta(a,b,da,db);Aresta(b,c,db,dc);Aresta(c,a,dc,da);
                    int inicio=pontos.Count;for(int i=0;i<count;i++)Add(poligono[i]);
                    for(int i=1;i<count-1;i++){dst.Add(inicio);dst.Add(inicio+i);dst.Add(inicio+i+1);}
                    if(cortes==2&&(p0-p1).sqrMagnitude>0.00000001f)
                    {
                        segmentos.Add(new Segmento{a=p0,b=p1,peso=peso});
                        if((corpo==null||s<corpo.Length&&corpo[s])&&Mathf.Abs(DesgasteRua.Distancia(plano,p0))<.002f&&Mathf.Abs(DesgasteRua.Distancia(plano,p1))<.002f)
                            Secoes.Add(new SecaoRabeta{a=p0,b=p1,espuma=s<banco.Length&&banco[s]});
                    }
                }
                if(corpo==null||s>=corpo.Length||!corpo[s])Tampar(plano,s<banco.Length&&banco[s]);
            }
        }
        // Chamado exclusivamente na thread principal, depois de Calcular ter terminado.
        public void AplicarMalha()
        {
            Malha.Clear();Malha.SetVertices(pontos);Malha.SetNormals(normais);Malha.SetUVs(0,uv);Malha.SetTangents(tangentes);Malha.SetColors(cores);
            if(pele!=null)AplicarPesos();
            Malha.subMeshCount=faces.Length;for(int s=0;s<faces.Length;s++)Malha.SetTriangles(faces[s],s,false);
            Malha.RecalculateBounds();
        }
        void Tampar(Vector4 plano,bool espuma)
        {
            if(segmentos.Count<2)return;
            Vector3 n=new Vector3(plano.x,plano.y,plano.z),v=Vector3.Cross(n,Vector3.right).normalized;
            float min=float.MaxValue,max=float.MinValue;
            foreach(var seg in segmentos){min=Mathf.Min(min,seg.a.x,seg.b.x);max=Mathf.Max(max,seg.a.x,seg.b.x);}
            if(max-min<0.0001f)return;
            float passo=(max-min)/48f;
            for(int col=0;col<48;col++)
            {
                float x=min+(col+0.5f)*passo;cruzamentos.Clear();
                foreach(var seg in segmentos)
                {
                    if((seg.a.x<=x)==(seg.b.x<=x))continue;
                    float k=(x-seg.a.x)/(seg.b.x-seg.a.x);
                    float y=Vector3.Dot(Vector3.Lerp(seg.a,seg.b,k),v);cruzamentos.Add(y);
                }
                cruzamentos.Sort();
                // Vértices duplicados/costuras do modelo não podem cancelar a seção do banco.
                for(int i=cruzamentos.Count-1;i>0;i--)if(cruzamentos[i]-cruzamentos[i-1]<0.00015f)cruzamentos.RemoveAt(i);
                for(int i=0;i<cruzamentos.Count;i+=2)
                {
                    float y0=cruzamentos[i],y1=i+1<cruzamentos.Count?cruzamentos[i+1]:y0+0.003f;
                    if(y1-y0<0.0005f)y1=y0+0.002f;
                    var destino=faces[indices.Length+(espuma?1:0)];int primeiro=pontos.Count;
                    Vector3 normal=paraMoto.transpose.MultiplyVector(-n).normalized;
                    BoneWeight peso=segmentos[0].peso;
                    Matrix4x4 skin=pele!=null?MatrizPele(peso):Matrix4x4.identity;
                    Matrix4x4 invSkin=skin.inverse;
                    for(int j=0;j<4;j++)
                    {
                        float xx=x+((j==0||j==3)?-0.5f:0.5f)*passo,yy=j<2?y0:y1;
                        Vector3 p=Vector3.right*xx+v*yy-n*(plano.w+0.0003f);
                        // Rugosidade determinística nas marcas, sem Random global de física/online.
                        float ruido=0.88f+0.12f*Mathf.Sin(xx*1861f+yy*3257f);
                        Vector3 local=paraMalha.MultiplyPoint3x4(p);
                        Add(new Vertice{p=invSkin.MultiplyPoint3x4(local),pose=local,n=skin.transpose.MultiplyVector(normal).normalized,uv=new Vector2(xx,yy)*8f,
                            t=new Vector4(1,0,0,1),cor=new Color(ruido,ruido,ruido,1f),peso=peso});
                    }
                    destino.Add(primeiro);destino.Add(primeiro+2);destino.Add(primeiro+1);
                    destino.Add(primeiro);destino.Add(primeiro+3);destino.Add(primeiro+2);
                    FacesCorte+=2;if(espuma)FacesEspuma+=2;
                }
            }
        }
        Matrix4x4 MatrizPele(BoneWeight p)
        {
            Matrix4x4 m=Matrix4x4.zero;
            for(int i=0;i<4;i++)
            {
                float w=Peso(p,i);int index=Indice(p,i);if(w<=0||index>=pele.Length)continue;
                for(int j=0;j<16;j++)m[j]+=pele[index][j]*w;
            }
            return m;
        }
        void AplicarPesos()
        {
            Malha.bindposes=bindposes;
            int total=0;foreach(var p in pesos)for(int i=0;i<4;i++)if(Peso(p,i)>0f)total++;
            var counts=new NativeArray<byte>(pesos.Count,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            var weights=new NativeArray<BoneWeight1>(total,Allocator.TempJob,NativeArrayOptions.UninitializedMemory);
            try
            {
                int k=0;
                for(int v=0;v<pesos.Count;v++)
                {
                    byte n=0;for(int i=0;i<4;i++)
                    {
                        float w=Peso(pesos[v],i);if(w<=0f)continue;
                        weights[k++]=new BoneWeight1{boneIndex=Indice(pesos[v],i),weight=w};n++;
                    }
                    counts[v]=n;
                }
                Malha.SetBoneWeights(counts,weights);
            }
            finally{counts.Dispose();weights.Dispose();}
        }
        static int Indice(BoneWeight p,int i)=>i==0?p.boneIndex0:i==1?p.boneIndex1:i==2?p.boneIndex2:p.boneIndex3;
        static float Peso(BoneWeight p,int i)=>i==0?p.weight0:i==1?p.weight1:i==2?p.weight2:p.weight3;
        static BoneWeight MisturarPesos(BoneWeight a,BoneWeight b,float k)
        {
            System.Span<int> ids=stackalloc int[8];System.Span<float> valores=stackalloc float[8];int count=0;
            for(int i=0;i<8;i++)
            {
                BoneWeight p=i<4?a:b;float w=Peso(p,i%4)*(i<4?1f-k:k);if(w<=0f)continue;
                int id=Indice(p,i%4),j=0;while(j<count&&ids[j]!=id)j++;
                if(j==count){ids[count]=id;valores[count++]=w;}else valores[j]+=w;
            }
            for(int i=0;i<count;i++)for(int j=i+1;j<count;j++)if(valores[j]>valores[i])
            {float v=valores[i];valores[i]=valores[j];valores[j]=v;int id=ids[i];ids[i]=ids[j];ids[j]=id;}
            float soma=0;for(int i=0;i<Mathf.Min(4,count);i++)soma+=valores[i];
            if(soma<=0)return default;
            return new BoneWeight{boneIndex0=ids[0],weight0=valores[0]/soma,boneIndex1=count>1?ids[1]:0,weight1=count>1?valores[1]/soma:0,
                boneIndex2=count>2?ids[2]:0,weight2=count>2?valores[2]/soma:0,boneIndex3=count>3?ids[3]:0,weight3=count>3?valores[3]/soma:0};
        }
    }
}
