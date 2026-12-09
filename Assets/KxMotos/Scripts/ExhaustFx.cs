using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace KxMotos
{
    /// <summary>Combustão curta na boca: chama visível e som espacial, sem luz projetada no chão.</summary>
    [DefaultExecutionOrder(200)]
    public class ExhaustFx:MonoBehaviour
    {
        public EngineAudio engineAudio;
        public ChaseCamera chaseCamera;
        public float raioBoca=.018f;
        [System.NonSerialized] public int popCount;
        [System.NonSerialized] public float lastPop;
        [System.NonSerialized] public bool lastAthlon;
        ParticleSystem flame,smoke;AudioSource estalo;Light brilho;
        float brilhoT,brilhoDur,brilhoPico;
        readonly AudioClip[] clips=new AudioClip[5];
        int tipoSom=-1,taxaSom;string escapeSom;
        Material chamaMat,fumacaMat;
        Transform referencia;Vector3 pontoLocal,eixoLocal,cimaLocal,segundaBoca;bool dupla;
        struct Boca {public Vector3 posicao;public Quaternion rotacao;}
        readonly List<Boca> outrasBocas=new List<Boca>(3);
        MotoController moto;double proximoVisual;

        public void FixarBoca(Transform ancora,Vector3 ponto,Vector3 eixo,float raio,bool duas)
        {
            outrasBocas.Clear();
            referencia=ancora;pontoLocal=ponto;eixoLocal=eixo.normalized;cimaLocal=Vector3.up;
            raioBoca=Mathf.Clamp(raio,.006f,.035f);dupla=duas;
            transform.SetPositionAndRotation(ancora.TransformPoint(ponto),Quaternion.LookRotation(ancora.TransformDirection(eixoLocal),ancora.up));
        }

        public void Encaixar(MotoController m,int tipo)
        {
            moto=m;Vector3 alvo=transform.position,dir=transform.forward;referencia=m.leanPivot;
            ConfigurarSom(tipo,engineAudio!=null?engineAudio.PerfilEscape:"original");
            raioBoca=tipo==2?.0105f:tipo==3?.0115f:tipo==1?.012f:tipo==4?.016f:.015f;
            float melhor=.10f*.10f;SkinnedMeshRenderer escolhida=null;int indice=0;
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||!(r is MeshRenderer||r is SkinnedMeshRenderer)||r.GetComponentInParent<Rider>()!=null||r.bounds.SqrDistance(alvo)>.10f*.10f)continue;
                bool roda=false;if(m.wheelVisuals!=null)foreach(var w in m.wheelVisuals)if(w!=null&&(r.transform==w||r.transform.IsChildOf(w))){roda=true;break;}
                if(roda)continue;
                Mesh mesh=null;bool own=false;var mf=r.GetComponent<MeshFilter>();if(mf!=null)mesh=mf.sharedMesh;
                if(r is SkinnedMeshRenderer sk&&sk.sharedMesh!=null&&sk.sharedMesh.isReadable){mesh=new Mesh();sk.BakeMesh(mesh,true);own=true;}
                if(mesh==null||!mesh.isReadable)continue;var vertices=mesh.vertices;
                for(int i=0;i<vertices.Length;i++)
                {
                    float d=(r.transform.TransformPoint(vertices[i])-alvo).sqrMagnitude;
                    if(d<melhor){melhor=d;referencia=r.transform;escolhida=r as SkinnedMeshRenderer;indice=i;}
                }
                if(own)Destroy(mesh);
            }
            if(escolhida!=null)
            {
                var pesos=escolhida.sharedMesh.boneWeights;var ossos=escolhida.bones;
                if(indice<pesos.Length&&pesos[indice].weight0>.7f&&pesos[indice].boneIndex0<ossos.Length&&ossos[pesos[indice].boneIndex0]!=null)
                    referencia=ossos[pesos[indice].boneIndex0];
            }
            pontoLocal=referencia.InverseTransformPoint(alvo);eixoLocal=referencia.InverseTransformDirection(dir);cimaLocal=referencia.InverseTransformDirection(transform.up);
            dupla=tipo==3;
            if(dupla)segundaBoca=transform.InverseTransformPoint(m.leanPivot.TransformPoint(new Vector3(.2443f,.5219f,-.7613f)));
            outrasBocas.Clear();var ficha=KxGame.Ficha(tipo);
            if(ficha!=null&&ficha.SaidasEscape.Length>1)
            {
                dupla=false;
                for(int i=1;i<ficha.SaidasEscape.Length;i++)
                {
                    var direcao=i<ficha.EixosEscape.Length?ficha.EixosEscape[i]:ficha.EscapeDir;
                    outrasBocas.Add(new Boca{posicao=transform.InverseTransformPoint(m.leanPivot.TransformPoint(ficha.SaidasEscape[i])),rotacao=Quaternion.Inverse(transform.rotation)*Quaternion.LookRotation(m.leanPivot.TransformDirection(direcao),m.leanPivot.up)});
                }
            }
        }
        void EmitirChamas(ParticleSystem.EmitParams p)
        {
            flame.Emit(p,1);
            foreach(var b in outrasBocas){var q=p;q.position=b.posicao+b.rotacao*p.position;q.rotation3D=(b.rotacao*Quaternion.Euler(p.rotation3D)).eulerAngles;flame.Emit(q,1);}
            if(dupla){p.position+=segundaBoca;flame.Emit(p,1);}
        }

        void LateUpdate()
        {
            if(referencia!=null)transform.SetPositionAndRotation(referencia.TransformPoint(pontoLocal),Quaternion.LookRotation(referencia.TransformDirection(eixoLocal),referencia.TransformDirection(cimaLocal)));
            if(brilho==null)return;brilhoT=Mathf.Max(0f,brilhoT-Time.deltaTime);
            float alcance=.28f;Vector3 p=brilho.transform.position;
            if(Physics.Raycast(p+Vector3.up*.025f,Vector3.down,out var chao,1f,~(1<<2),QueryTriggerInteraction.Ignore))
                alcance=Mathf.Min(alcance,Mathf.Max(0f,p.y-chao.point.y)*.7f);
            brilho.enabled=brilhoT>0f&&alcance>.025f;brilho.range=Mathf.Max(.01f,alcance);
            float k=Mathf.Clamp01(brilhoT/Mathf.Max(.01f,brilhoDur));brilho.intensity=brilhoPico*k*k;
        }

        void Awake()
        {
            flame=Sistema("ChamaNaPonteira",true,48);var main=flame.main;
            main.startSize3D=true;main.startSpeed=0;main.startLifetime=.055f;
            var r=flame.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Mesh;r.mesh=TexturasEfeito.Jato;
            r.alignment=ParticleSystemRenderSpace.Local;chamaMat=KxShaders.NewParticle(true);
            chamaMat.SetColor("_BaseColor",new Color(1.8f,1.8f,1.8f,1f));chamaMat.SetTexture("_BaseMap",TexturasEfeito.Chama);chamaMat.SetFloat("_Cull",0f);r.sharedMaterial=chamaMat;
            var atlas=flame.textureSheetAnimation;atlas.enabled=true;atlas.numTilesX=4;atlas.numTilesY=2;
            atlas.frameOverTime=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,0,1,1));atlas.cycleCount=1;
            atlas.startFrame=new ParticleSystem.MinMaxCurve(0f,1f);
            var color=flame.colorOverLifetime;color.enabled=true;
            var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.8f,.6f),1)},
                new[]{new GradientAlphaKey(.6f,0),new GradientAlphaKey(.85f,.15f),new GradientAlphaKey(0,1)});color.color=grad;
            var size=flame.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.75f),new Keyframe(.15f,1),new Keyframe(.65f,.85f),new Keyframe(1,.25f)));
            var bg=new GameObject("BrilhoDaPonteira");bg.layer=2;bg.transform.SetParent(transform,false);bg.transform.localPosition=Vector3.forward*.025f;
            brilho=bg.AddComponent<Light>();brilho.type=LightType.Point;brilho.color=new Color(1,.50f,.18f);brilho.range=.28f;brilho.intensity=0;brilho.shadows=LightShadows.None;
            smoke=Sistema("GasResidual",false,12);var sm=smoke.main;sm.startLifetime=new ParticleSystem.MinMaxCurve(.10f,.18f);
            sm.startSize=new ParticleSystem.MinMaxCurve(.012f,.025f);sm.startColor=new Color(.6f,.62f,.65f,.06f);sm.gravityModifier=-.015f;
            var sr=smoke.GetComponent<ParticleSystemRenderer>();sr.renderMode=ParticleSystemRenderMode.Billboard;fumacaMat=KxShaders.NewParticle(false);
            fumacaMat.SetColor("_BaseColor",Color.white);fumacaMat.SetTexture("_BaseMap",TexturasEfeito.Faisca);sr.sharedMaterial=fumacaMat;
            var sc=smoke.colorOverLifetime;sc.enabled=true;var sg=new Gradient();sg.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.35f,0),new GradientAlphaKey(0,1)});sc.color=sg;
            var go=new GameObject("SomDaPonteira");go.layer=2;go.transform.SetParent(transform,false);estalo=go.AddComponent<AudioSource>();
            estalo.playOnAwake=false;estalo.spatialBlend=1;estalo.minDistance=4;estalo.maxDistance=100;estalo.rolloffMode=AudioRolloffMode.Logarithmic;estalo.dopplerLevel=0;estalo.volume=.8f;
            ConfigurarSom(0,"original");
        }
        public void ConfigurarSom(int tipo,string escape)
        {
            int hz=Mathf.Clamp(AudioSettings.outputSampleRate,16000,48000);
            if(tipoSom==tipo&&taxaSom==hz&&escapeSom==escape)return;
            tipoSom=tipo;taxaSom=hz;escapeSom=escape;var motor=MotoSomPerfis.Para(tipo);var perfil=MotoSomPerfis.ParaEscape(escape);
            for(int i=0;i<clips.Length;i++)
            {
                var anterior=clips[i];var pcm=SomPonteira.Gerar(hz,(uint)(1729+i*271+tipo*997),motor,perfil);
                clips[i]=AudioClip.Create("Estalo "+tipo+" "+escape+" "+i,pcm.Length,1,hz,false);clips[i].SetData(pcm,0);
                if(anterior!=null){if(Application.isPlaying)Destroy(anterior);else DestroyImmediate(anterior);}
            }
        }
        ParticleSystem Sistema(string nome,bool local,int max)
        {
            var go=new GameObject(nome);go.layer=2;go.transform.SetParent(transform,false);var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var m=ps.main;m.playOnAwake=false;m.loop=false;m.duration=.25f;m.maxParticles=max;
            m.simulationSpace=local?ParticleSystemSimulationSpace.Local:ParticleSystemSimulationSpace.World;
            var e=ps.emission;e.enabled=false;var shape=ps.shape;shape.enabled=false;
            var r=ps.GetComponent<ParticleSystemRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return ps;
        }
        public void Pop(float k)=>Pop(k,false);
        public void Pop(float k,bool athlon)
        {
            if (!isActiveAndEnabled) return;
            if(!isActiveAndEnabled||!float.IsFinite(k)||k<=0f)return;
            if(moto!=null&&(!moto.EngineOn||moto.Crashed||moto.Guardada))return;
            k=Mathf.Clamp01(k);popCount++;lastPop=k;lastAthlon=athlon;
            // Mensagens atrasadas podem trazer vários eventos juntos: não empilha explosões no mesmo quadro.
            if(Time.timeAsDouble<proximoVisual)return;proximoVisual=Time.timeAsDouble+.045;
            if(!flame.isPlaying)flame.Play(false);
            float largura=Mathf.Clamp(raioBoca*5.2f,.048f,.095f),comprimento=k<.1f?.07f: .08f+.24f*Mathf.Sqrt(k);
            var p=new ParticleSystem.EmitParams{position=new Vector3(0,0,.002f),velocity=Vector3.zero,
                startSize3D=new Vector3(largura,largura,comprimento),startLifetime=Mathf.Lerp(.075f,.115f,k),
                rotation3D=new Vector3(0,0,(popCount*137.5f)%360),startColor=new Color(1,1,1,.85f),applyShapeToPosition=false};
            EmitirChamas(p);
            for(int i=0;i<2;i++)
            {
                p.position=new Vector3((i==0?-1:1)*raioBoca*.30f,0,.004f);
                p.startSize3D=new Vector3(largura*.55f,largura*.55f,comprimento*(i==0?.78f:1.12f));
                p.rotation3D=new Vector3(i==0?-4f:5f,i==0?6f:-5f,(popCount*83f+i*70f)%360);
                p.startColor=new Color(1,.85f,.65f,.48f);EmitirChamas(p);
            }
            brilhoDur=Mathf.Lerp(.065f,.10f,k);brilhoT=brilhoDur;brilhoPico=Mathf.Lerp(.45f,1.4f,k);
            if(k>.48f)
            {
                if(!smoke.isPlaying)smoke.Play(false);
                var sp=new ParticleSystem.EmitParams{position=transform.position+transform.forward*.015f,velocity=transform.forward*.7f+(moto!=null?moto.BodyVelocity*.7f:Vector3.zero),applyShapeToPosition=false};smoke.Emit(sp,1);
            }
            if(athlon)engineAudio?.QueuePop(k);
            else if(Application.isPlaying&&estalo!=null&&estalo.isActiveAndEnabled)estalo.PlayOneShot(clips[popCount%clips.Length],Mathf.Lerp(.35f,.85f,k));
        }
        void OnDisable()
        {
            if(flame!=null)flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(smoke!=null)smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(estalo!=null)estalo.Stop();
            if(brilho!=null){brilho.intensity=0;brilho.enabled=false;}brilhoT=0;
        }
        void OnDestroy()
        {
            if(chamaMat!=null)Destroy(chamaMat);if(fumacaMat!=null)Destroy(fumacaMat);foreach(var clip in clips)if(clip!=null)Destroy(clip);
        }
    }
}
