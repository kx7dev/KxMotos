using System;
using System.IO;
using System.Text;
using System.Reflection;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    public static class KxTesteRua
    {
        static StringBuilder texto;static int passou,falhou;
        public static void Batch()
        {
            texto=new StringBuilder("Suspensão e desgaste de rua\n");passou=falhou=0;
            Teste("sag por frequência sustenta a massa",()=>{
                for(int i=0;i<6;i++){var f=MotoFisica.Para(i);float sag=SuspensaoFisica.Sag(f.FrequenciaFrente);
                    Perto(SuspensaoFisica.Forca(sag,0,100,f.FrequenciaFrente,f.AmortCompressao,f.AmortRetorno,f.CursoFrente),981,0.1f);}
            });
            Teste("compressão, retorno e batente dissipam energia",()=>{
                float F(float c,float v)=>SuspensaoFisica.Forca(c,v,100,2,0.5f,0.68f,0.15f);
                Exigir(F(.06f,.2f)>F(.06f,0)&&F(.06f,-.2f)<F(.06f,0),"amortecimento invertido");
                Exigir(F(0,-2)==0&&F(-.1f,2)==0,"mola tracionando sem contato");
                Exigir(F(.16f,0)-F(.15f,0)>F(.08f,0)-F(.07f,0),"batente sem progressão");
            });
            Teste("mola visual não depende do FPS",()=>{
                float[] valores=new float[3];int[] fps={30,60,144};
                for(int i=0;i<3;i++){float x=-4,v=0;for(int k=0;k<fps[i];k++)SuspensaoFisica.Mola(ref x,ref v,2,2,.6f,1f/fps[i]);valores[i]=x;}
                Perto(valores[0],valores[1],.0001f);Perto(valores[2],valores[1],.0001f);
            });
            Teste("desgaste por distância e desaceleração no banco",()=>{
                Perto(DesgasteRua.Avancar(0,1),.004f,.000001f);Perto(DesgasteRua.Avancar(.5f,1),.502f,.000001f);
                Perto(DesgasteRua.Avancar(.9f,1),.90142857f,.000001f);
                Exigir(DesgasteRua.Avancar(.4f,0)==.4f&&DesgasteRua.Avancar(.4f,-3)==.4f,"desgaste parado");
                Exigir(DesgasteRua.Avancar(.4f,float.NaN)==.4f&&DesgasteRua.Avancar(.4f,float.PositiveInfinity)==.4f,"distância inválida");
                float d=0;for(int i=0;i<5000;i++)d=DesgasteRua.Avancar(d,.1f);Exigir(d>.999f,"500 m não alcançaram o banco final");
            });
            Teste("contato acima de 90° e plano tangente ao chão",()=>{
                var eixo=new Vector3(0,.31f,-.71f);var p=new Vector3(0,.99f,-.84f);
                float a=DesgasteRua.AnguloContato(p,eixo,.31f);Exigir(a>90&&a<130,"rabeta curta travada no ar");
                Perto(DesgasteRua.Distancia(DesgasteRua.Plano(a,eixo,.31f),p),0,.00001f);
            });
            Teste("corte conserva UVs, fecha espuma e permite restaurar",()=>{
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);var fonte=go.GetComponent<MeshFilter>().sharedMesh;
                var corte=new CorteRabeta(fonte,Matrix4x4.identity,new[]{true},1f,-2f);
                try {
                    corte.Atualizar(new Vector4(0,0,1,0),true);Exigir(corte.FacesEspuma>0&&corte.Malha.subMeshCount==3,"banco aberto sem espuma");
                    var v=corte.Malha.vertices;foreach(int i in corte.Malha.GetTriangles(0))Exigir(v[i].z>=-.00001f,"triângulo atravessa o corte");
                    Exigir(corte.Malha.uv.Length==v.Length&&corte.Malha.normals.Length==v.Length,"atributos perdidos");
                    corte.Atualizar(Vector4.zero,false);Exigir(corte.Malha.GetTriangles(0).Length==fonte.triangles.Length&&corte.FacesCorte==0,"restauração incompleta");
                }finally{UnityEngine.Object.DestroyImmediate(corte.Malha);UnityEngine.Object.DestroyImmediate(go);}
            });
            Teste("rede v5 transmite desgaste/suspensão com e sem piloto e extensões opcionais",Rede);
            Teste("malha cortada conserva ossos e continua articulando",Pele);
            Teste("miolo fecha o vão entre carenagens separadas",Miolo);
            for(int i=0;i<6;i++){int kind=i;Teste(MotoFisica.Para(i).Nome+": freio recupera apoio do banco a 148°",()=>FrearBanco(kind));}
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs"));Directory.CreateDirectory(dir);
            texto.AppendLine($"RESULTADO: {passou} passaram; {falhou} falharam.");File.WriteAllText(Path.Combine(dir,"teste_rua.txt"),texto.ToString());Debug.Log(texto.ToString());
            EditorApplication.Exit(falhou==0?0:1);
        }
        static void Teste(string nome,Action f){try{f();passou++;texto.AppendLine("OK "+nome);}catch(Exception e){falhou++;texto.AppendLine("FALHOU "+nome+": "+e.GetBaseException().Message);}}
        static void Exigir(bool ok,string s){if(!ok)throw new Exception(s);}
        static void Perto(float a,float b,float t)=>Exigir(float.IsFinite(a)&&Mathf.Abs(a-b)<=t,$"{a} != {b}");
        static void Rede()
        {
            Type packet=typeof(KxOnline).GetNestedType("Packet",BindingFlags.NonPublic);
            MethodInfo escrever=typeof(KxOnline).GetMethod("Write",BindingFlags.Static|BindingFlags.NonPublic);
            MethodInfo ler=typeof(KxOnline).GetMethod("Read",BindingFlags.Static|BindingFlags.NonPublic);
            foreach(bool piloto in new[]{false,true})
            {
                object p=Activator.CreateInstance(packet);packet.GetField("name").SetValue(p,"Teste");packet.GetField("hasRider").SetValue(p,piloto);
                packet.GetField("moto").SetValue(p,new MotoNet{rot=Quaternion.identity,gastoRabeta=.62f,suspensao=-.038f,arfagem=-2.4f});
                packet.GetField("popAthlon").SetValue(p,true);
                var w=new FastBufferWriter(512,Allocator.Temp);
                try
                {
                    object[] args={w,p};escrever.Invoke(null,args);w=(FastBufferWriter)args[0];
                    foreach(int corte in new[]{0,4,8,9,21})
                    {
                        bool antigo=corte==21;var rd=new FastBufferReader(w,Allocator.Temp,w.Length-corte);
                        try
                        {
                            object[] entrada={rd,null};Exigir((int)ler.Invoke(null,entrada)==0,"versão recusada");
                            var s=(MotoNet)packet.GetField("moto").GetValue(entrada[1]);
                            Perto(s.gastoRabeta,antigo?0f:.62f,.00001f);Perto(s.suspensao,antigo?0f:-.038f,.00001f);Perto(s.arfagem,antigo?0f:-2.4f,.00001f);
                            Exigir((bool)packet.GetField("popAthlon").GetValue(entrada[1])==(corte<=8),"tipo de estalo não preservado");
                        }finally{rd.Dispose();}
                    }
                }finally{w.Dispose();}
            }
        }
        static void FrearBanco(int kind)
        {
            var go=new GameObject("Teste freio banco"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var m=go.AddComponent<MotoController>();m.enabled=false;
                void Set(string n,object v)=>typeof(MotoController).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,v);
                typeof(MotoController).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null);
                m.Configurar(MotoFisica.Para(kind));Set("grounded",true);Set("forwardSpeed",10f);Set("wheelie",148f);Set("tailAngle",150f);Set("rearBrake",1f);
                var passo=typeof(MotoController).GetMethod("UpdateWheelie",BindingFlags.Instance|BindingFlags.NonPublic);
                for(int i=0;i<250;i++)passo.Invoke(m,new object[]{.01f,0f});
                Exigir(!m.Crashed&&m.Wheelie<1f,"freio não trouxe a frente: "+m.Wheelie);
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        static void Pele()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);var src=UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            var a=new GameObject("quadro").transform;var b=new GameObject("direção").transform;a.SetParent(go.transform,false);b.SetParent(go.transform,false);
            var peso=new BoneWeight[src.vertexCount];var v=src.vertices;
            for(int i=0;i<peso.Length;i++)peso[i]=new BoneWeight{boneIndex0=v[i].z>0?1:0,weight0=1};
            src.bindposes=new[]{Matrix4x4.identity,Matrix4x4.identity};src.boneWeights=peso;
            var corte=new CorteRabeta(src,Matrix4x4.identity,new[]{true},1,-2,v,new[]{Matrix4x4.identity,Matrix4x4.identity});
            var antes=new Mesh();var depois=new Mesh();
            try
            {
                corte.Atualizar(new Vector4(0,0,1,0),true);
                var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=corte.Malha;skin.bones=new[]{a,b};skin.rootBone=go.transform;
                skin.BakeMesh(antes);b.localPosition=Vector3.up*.1f;skin.BakeMesh(depois);
                var p0=antes.vertices;var p1=depois.vertices;bool articulou=false;
                for(int i=0;i<p0.Length;i++)if(p0[i].z>.1f&&p1[i].y-p0[i].y>.09f){articulou=true;break;}
                Exigir(articulou,"a direção foi congelada pelo corte");
                foreach(var bw in corte.Malha.boneWeights)Perto(bw.weight0+bw.weight1+bw.weight2+bw.weight3,1,.0001f);
                Exigir(src.vertexCount==v.Length&&src.triangles.Length==36,"asset original alterado");
            }finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(src);UnityEngine.Object.DestroyImmediate(antes);UnityEngine.Object.DestroyImmediate(depois);UnityEngine.Object.DestroyImmediate(corte.Malha);}
        }
        static void Miolo()
        {
            var tampa=new TampaRabeta();var go=new GameObject("Teste miolo");
            try
            {
                Vector3[] borda={new Vector3(-.2f,.5f,0),new Vector3(.2f,.5f,0),new Vector3(.2f,.8f,0),new Vector3(-.2f,.8f,0)};
                for(int i=0;i<4;i++)tampa.Secoes.Add(new SecaoRabeta{a=borda[i],b=borda[(i+1)%4],espuma=false});
                tampa.Atualizar(new Vector4(0,0,1,0),.4f);var col=go.AddComponent<MeshCollider>();col.sharedMesh=tampa.Malha;Physics.SyncTransforms();
                for(int x=0;x<15;x++)for(int y=0;y<10;y++)
                    Exigir(col.Raycast(new Ray(new Vector3(-.19f+x*.38f/14,.51f+y*.28f/9,-1),Vector3.forward),out _,2f),"abertura entre painéis");
                Exigir(tampa.Faces>0,"miolo vazio");
                tampa.Secoes.Clear();tampa.Secoes.Add(new SecaoRabeta{a=new Vector3(-.2f,.8f,0),b=new Vector3(.2f,.8f,0),espuma=true});
                tampa.Atualizar(new Vector4(0,0,1,0),.6f);
                Exigir(tampa.FacesEspuma>0&&tampa.Malha.bounds.size.y>.05f,"casca do banco ficou oca");
            }finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(tampa.Malha);}
        }
    }
}
