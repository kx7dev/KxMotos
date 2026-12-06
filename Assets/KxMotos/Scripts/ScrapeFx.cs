using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>Grãos curtos de metal no contato. Acumula contatos do quadro e emite uma vez,
    /// sem multiplicar o orçamento por cada chamada e sem iluminar o asfalto.</summary>
    [DefaultExecutionOrder(500)]
    public class ScrapeFx:MonoBehaviour
    {
        public EngineAudio engineAudio;
        public Rigidbody body;
        [System.NonSerialized] public MotoController moto;
        struct Contato {public Vector3 ponto,normal;public float k,metal;}
        readonly Contato[] contatos=new Contato[4];int nContatos,sequencia;
        ParticleSystem sparks,poeira;Material material,materialPoeira;float emitAcc,dustAcc,level;
        uint rng=98731;
        float Rand(){rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;return (rng&0xFFFFFF)/16777216f;}
        void Awake()
        {
            sparks=Sistema("FaiscasDeContato",160);var m=sparks.main;m.startLifetime=new ParticleSystem.MinMaxCurve(.045f,.14f);
            m.startSize=new ParticleSystem.MinMaxCurve(.0018f,.004f);m.startColor=new Color(1,.65f,.25f,.8f);m.gravityModifier=1.1f;
            var col=sparks.colorOverLifetime;col.enabled=true;var g=new Gradient();g.SetKeys(
                new[]{new GradientColorKey(new Color(1,.75f,.35f),0),new GradientColorKey(new Color(.8f,.22f,.035f),1)},
                new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(.5f,.45f),new GradientAlphaKey(0,1)});col.color=g;
            var c=sparks.collision;c.enabled=true;c.type=ParticleSystemCollisionType.World;c.quality=ParticleSystemCollisionQuality.Low;c.dampen=.6f;c.bounce=.12f;c.lifetimeLoss=.7f;c.collidesWith=~(1<<2);
            var r=sparks.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Stretch;r.velocityScale=.003f;r.lengthScale=1.1f;
            material=KxShaders.NewParticle(true);material.SetColor("_BaseColor",new Color(1.1f,1f,.85f,1));material.SetTexture("_BaseMap",TexturasEfeito.Faisca);r.sharedMaterial=material;
            poeira=Sistema("ResiduoDaRaspagem",24);var d=poeira.main;d.startLifetime=new ParticleSystem.MinMaxCurve(.08f,.20f);d.startSize=new ParticleSystem.MinMaxCurve(.008f,.022f);
            d.startColor=new Color(.38f,.34f,.28f,.10f);d.gravityModifier=.12f;
            var pr=poeira.GetComponent<ParticleSystemRenderer>();pr.renderMode=ParticleSystemRenderMode.Billboard;materialPoeira=KxShaders.NewParticle(false);
            materialPoeira.SetColor("_BaseColor",Color.white);materialPoeira.SetTexture("_BaseMap",TexturasEfeito.Faisca);pr.sharedMaterial=materialPoeira;
            var pc=poeira.colorOverLifetime;pc.enabled=true;var pg=new Gradient();pg.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.5f,0),new GradientAlphaKey(0,1)});pc.color=pg;
        }
        ParticleSystem Sistema(string nome,int max)
        {
            var go=new GameObject(nome);go.layer=2;go.transform.SetParent(transform,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;m.playOnAwake=false;m.loop=false;m.duration=.25f;m.maxParticles=max;m.simulationSpace=ParticleSystemSimulationSpace.World;
            var e=ps.emission;e.enabled=false;var s=ps.shape;s.enabled=false;var r=ps.GetComponent<ParticleSystemRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return ps;
        }
        public void Scrape(Vector3 ponto,float k)=>Scrape(ponto,k,Vector3.up,1f);
        public void Scrape(Vector3 ponto,float k,Vector3 normal,float metal=1f)
        {
            if(!float.IsFinite(k)||k<=0f||!float.IsFinite(ponto.x)||!float.IsFinite(ponto.y)||!float.IsFinite(ponto.z))return;
            normal=normal.sqrMagnitude>.01f?normal.normalized:Vector3.up;
            for(int i=0;i<nContatos;i++)if((ponto-contatos[i].ponto).sqrMagnitude<.04f*.04f)
            {var c=contatos[i];c.k=Mathf.Max(c.k,Mathf.Clamp01(k));c.metal=Mathf.Max(c.metal,Mathf.Clamp01(metal));contatos[i]=c;return;}
            if(nContatos<contatos.Length)contatos[nContatos++]=new Contato{ponto=ponto,normal=normal,k=Mathf.Clamp01(k),metal=Mathf.Clamp01(metal)};
        }
        void LateUpdate()
        {
            float dt=Mathf.Min(Time.deltaTime,.05f);Vector3 v=moto!=null?moto.BodyVelocity:body!=null?body.linearVelocity:Vector3.zero;
            float speed=Vector3.ProjectOnPlane(v,Vector3.up).magnitude;
            if(nContatos>0&&speed>1.2f&&dt>0f)
            {
                float intensidade=0,metal=0;
                for(int i=0;i<nContatos;i++){intensidade=Mathf.Max(intensidade,contatos[i].k);metal+=contatos[i].metal;}
                metal/=nContatos;float carga=intensidade*Mathf.Clamp01(speed/10f);
                emitAcc+=dt*(8f+30f*carga)*metal;dustAcc+=dt*12f*carga*(1f-metal);
                int n=Mathf.Min(4,Mathf.FloorToInt(emitAcc)),dust=Mathf.Min(2,Mathf.FloorToInt(dustAcc));emitAcc-=n;dustAcc-=dust;
                if(n>0&&!sparks.isPlaying)sparks.Play(false);if(dust>0&&!poeira.isPlaying)poeira.Play(false);
                for(int i=0;i<n+dust;i++)
                {
                    var c=contatos[sequencia++%nContatos];
                    for(int j=0;j<nContatos&&((i<n&&c.metal<=0f)||(i>=n&&c.metal>=1f));j++)c=contatos[sequencia++%nContatos];
                    Vector3 dir=Vector3.ProjectOnPlane(v,c.normal).normalized,side=Vector3.Cross(c.normal,dir);
                    var ep=new ParticleSystem.EmitParams{position=c.ponto+c.normal*.003f+side*((Rand()-.5f)*.008f),
                        velocity=v*(.16f+.12f*Rand())-dir*(.35f+.65f*Rand())+c.normal*(.12f+.42f*Rand())+side*((Rand()-.5f)*.75f),applyShapeToPosition=false};
                    if(i<n)sparks.Emit(ep,1);else poeira.Emit(ep,1);
                }
                level=Mathf.Max(level,.22f*carga);
            }
            else {emitAcc=0f;dustAcc=0f;}
            nContatos=0;if(engineAudio!=null)engineAudio.scrape=level;level=Mathf.MoveTowards(level,0,dt*3f);
        }
        void OnDisable()
        {nContatos=0;emitAcc=dustAcc=level=0;if(sparks!=null)sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);if(poeira!=null)poeira.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);if(engineAudio!=null)engineAudio.scrape=0;}
        void OnDestroy(){if(material!=null)Destroy(material);if(materialPoeira!=null)Destroy(materialPoeira);}
    }
}
