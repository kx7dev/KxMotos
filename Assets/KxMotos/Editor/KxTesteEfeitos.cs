using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    public static class KxTesteEfeitos
    {
        public static void Batch()
        {
            int erros=0,ok=0;string log="Regressões dos efeitos\n";
            void Teste(string nome,Action teste){try{teste();ok++;log+="OK "+nome+"\n";}catch(Exception e){erros++;log+="FALHOU "+nome+": "+e.GetBaseException().Message+"\n";}}
            Teste("ponteira ignora skins desativadas e locators falsos",()=>{
                var root=new GameObject("Teste escape");
                try
                {
                    var ponta=GameObject.CreatePrimitive(PrimitiveType.Cube);ponta.name="Exhaust visível";ponta.transform.SetParent(root.transform,false);
                    ponta.transform.localPosition=new Vector3(.25f,.5f,-.8f);ponta.transform.localScale=new Vector3(.08f,.08f,.2f);
                    for(int i=0;i<4;i++){var go=new GameObject("exhaust_original_"+i);go.transform.SetParent(root.transform,false);go.AddComponent<SkinnedMeshRenderer>().enabled=false;}
                    Exigir(MotoVisual.FindExhaustOutlet(root,root.transform,out var p,out _),"ponteira não encontrada");
                    Exigir(p.z<-.85f&&p.y>.4f,"emissor caiu na origem do modelo: "+p);
                }finally{UnityEngine.Object.DestroyImmediate(root);}
            });
            // Estouros por estado (EscapeCombustao): sem contagem fixa; o que se garante é a média, o decaimento e o fim.
            (float media,float pico,float ultimo) Ciclos(int hz,int n,bool props){var e=new EstalosEscape(0,"xj_4x1");int total=0;float max=0,ult=0;
                for(int c=0;c<n;c++){e.Reset();for(int i=0;i<hz*9/2;i++){float t=i/(float)hz,th=t<.5f?.8f:t<.7f?Mathf.Lerp(.8f,0,(t-.5f)/.2f):0,giro=t<.5f?.8f:Mathf.Lerp(.8f,.2f,(t-.5f)/3f);
                    float k=e.Passo(1f/hz,true,false,false,th,giro,props,false,false,.4f,false);if(k>0){total++;max=Mathf.Max(max,k);ult=Mathf.Max(ult,t);}}}
                return (total/(float)n,max,ult);}
            Teste("alívio com mapa de pops estala, perde força e termina",()=>{
                var r=Ciclos(100,60,true);Exigir(r.media>.8f&&r.media<9f&&r.ultimo<3.1f,"rajada fora do esperado: "+r);
                var o=Ciclos(100,60,false);Exigir(o.media<r.media,"original estoura tanto quanto o mapa: "+o);
            });
            Teste("reabrir cancela rajada; sem carga não há pipoco infinito",()=>{
                var e=new EstalosEscape();for(int i=0;i<50;i++)e.Passo(.01f,true,false,false,.8f,.8f,true,false,false,.4f,false);
                for(int i=0;i<10;i++)e.Passo(.01f,true,false,false,0,.8f,true,false,false,.4f,false);
                e.Passo(.01f,true,false,false,.8f,.8f,true,false,false,.4f,false);
                for(int i=0;i<300;i++)Exigir(e.Passo(.01f,true,false,false,.2f,.8f,true,false,false,.4f,false)==0,"pipocou ao reacelerar");
                e.Reset();for(int i=0;i<500;i++)Exigir(e.Passo(.01f,true,false,false,0,.8f,true,false,false,.4f,false)==0,"props estoura sem carga");
            });
            Teste("Athlon mantém desaceleração anterior e encerra ao baixar o giro",()=>{
                var e=new EstalosEscape();int n=0;
                for(int i=0;i<200;i++){float k=e.Passo(.01f,true,false,false,0,.65f,false,true,false,.3f,false);if(k>0){n++;Exigir(e.UltimoAthlon,"desaceleração perdeu som anterior");}}
                Exigir(n>5&&n<35,"cadência de desaceleração alterada");
                for(int i=0;i<150;i++)Exigir(e.Passo(.01f,true,false,false,0,.2f,false,true,false,.3f,false)==0,"Athlon não encerrou no giro baixo");
            });
            Teste("Athlon só dispara durante corte e limita cadência",()=>{
                var e=new EstalosEscape();int n=0;float ultimo=-1;
                for(int i=0;i<300;i++){bool cut=i%5<2;float k=e.Passo(.01f,true,false,false,1,.55f,false,true,cut,.3f,true);
                    if(k>0){Exigir(cut&&i*.01f-ultimo>=.055f,"evento fora do corte ou empilhado");ultimo=i*.01f;n++;Exigir(k<=.6f,"som saiu da faixa anterior do Athlon");}}
                Exigir(n>=10&&n<=25,"cadência ausente/infinita na janela intermitente: "+n);
                e.Reset();n=0;for(int i=0;i<300;i++)if(e.Passo(.01f,true,false,false,1,.55f,false,true,true,.3f,true)>0)n++;
                Exigir(n>=20&&n<=50,"cadência anterior não mantida na faixa contínua do corte: "+n);
            });
            Teste("motor apagado, caída, guardada e reset cancelam estados",()=>{
                foreach(int estado in new[]{0,1,2}){
                    var e=new EstalosEscape();for(int i=0;i<30;i++)e.Passo(.01f,true,false,false,.9f,.8f,true,true,false,.3f,false);
                    Exigir(e.Passo(.01f,estado!=0,estado==1,estado==2,0,.8f,true,true,true,.3f,false)==0,"evento em estado inválido");
                    for(int i=0;i<150;i++)Exigir(e.Passo(.01f,true,false,false,0,.2f,true,true,false,.3f,false)==0,"evento vazou após reset");}
            });
            Teste("quantidade de estouros independe do passo de 50/100/200 Hz",()=>{
                float a=Ciclos(50,400,true).media,b=Ciclos(100,400,true).media,c=Ciclos(200,400,true).media;
                Exigir(Mathf.Max(a,Mathf.Max(b,c))<Mathf.Min(a,Mathf.Min(b,c))*1.2f,"média variou com passo: "+a+" "+b+" "+c);
            });
            Teste("PCM é curto, finito, sem clipping e com pontas em zero",()=>{
                foreach(int hz in new[]{22050,44100,48000}){var pcm=SomPonteira.Gerar(hz,1729);float peak=0,energia=0;
                    foreach(float v in pcm){Exigir(float.IsFinite(v),"amostra inválida");peak=Mathf.Max(peak,Mathf.Abs(v));energia+=v*v;}
                    Exigir(peak<=.721f&&energia>0&&pcm[0]==0&&Mathf.Abs(pcm[pcm.Length-1])<.00001f,"áudio saturado ou clique nas pontas");}
            });
            Teste("escape sem luz nem partícula parada; raspagem sem luz extra; som 3D",()=>{
                var go=new GameObject("Teste FX");try{var ex=go.AddComponent<ExhaustFx>();Init(ex,"estalo");
                    Exigir(go.GetComponentsInChildren<Light>().Length==0&&go.GetComponentsInChildren<ParticleSystem>().Length==0,"escape parado com luz ou partícula");
                    var source=go.GetComponentInChildren<AudioSource>();Exigir(source!=null&&source.spatialBlend==1,"estalo sem posição 3D");
                    var sc=go.AddComponent<ScrapeFx>();Init(sc,"sparks");Exigir(go.GetComponentsInChildren<Light>().Length==0,"luz extra na raspagem");
                    var spark=(ParticleSystem)Get(sc,"sparks");Exigir(spark.main.startLifetime.constantMax<=.141f&&spark.main.startSize.constantMax<=.0041f,"faísca grande/longa");
                }finally{UnityEngine.Object.DestroyImmediate(go);}
            });
            Teste("Athlon usa a fila de áudio anterior",()=>{
                var go=new GameObject("Teste som");
                try
                {
                    var audio=go.AddComponent<EngineAudio>();audio.enabled=false;var ex=go.AddComponent<ExhaustFx>();Init(ex,"estalo");ex.engineAudio=audio;ex.Pop(.6f,true);
                    Exigir(((System.Collections.ICollection)Get(audio,"pops")).Count==1,"som do Athlon substituído");
                }finally{UnityEngine.Object.DestroyImmediate(go);}
            });
            Teste("evento, calor e efeito de escape atravessam a rede; valores inválidos são contidos",KxOnline.TestarPacotesEscape);
            for(int i=0;i<6;i++){int kind=i;Teste(MotoFisica.Para(i).Nome+": 2-step e corte de ignição",()=>Limitador(kind));}
            log+=$"RESULTADO: {ok} passaram; {erros} falharam.\n";
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs"));Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"teste_efeitos.txt"),log);Debug.Log(log);EditorApplication.Exit(erros==0?0:1);
        }
        static void Exigir(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
        const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
        static object Get(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);
        static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
        static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
        static void Init(object o,string campo){if(Get(o,campo)==null)Call(o,"Awake");}
        static void Limitador(int kind)
        {
            var go=new GameObject("Teste limitador");try{
                var m=go.AddComponent<MotoController>();m.enabled=false;Init(m,"rb");m.Configurar(MotoFisica.Para(kind));m.AplicarMods(new MotoMods{athlon=true});
                Set(m,"grounded",true);Set(m,"throttle",1f);Set(m,"clutch",1f);Set(m,"forwardSpeed",0f);Set(m,"parked",false);
                bool doisPassos=(bool)typeof(MotoController).GetProperty("TwoStep",B).GetValue(m);Exigir(doisPassos!=m.Automatica,"2-step indevido no CVT ou ausente na manual");
                float corte=(float)typeof(MotoController).GetProperty("CorteAtual",B).GetValue(m);
                Set(m,"rpm",corte+30f);Call(m,"UpdateEngine",.01f);Exigir((bool)Get(m,"limiterCut"),"não houve corte real");
                if(!m.Automatica){for(int i=0;i<250;i++)Call(m,"UpdateEngine",.01f);Exigir(m.Rpm<corte+500f&&m.Rpm>corte-700f,"2-step não segura giro: "+m.Rpm);}
                m.remote=true;m.ReadNet(new MotoNet{rot=Quaternion.identity,flags=133});Exigir((bool)Get(m,"limiterCut"),"rede perdeu corte de ignição");
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
