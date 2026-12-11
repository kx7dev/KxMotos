using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace KxMotos
{
    public sealed class OficinaPreview : MonoBehaviour, IDragHandler, IScrollHandler
    {
        Camera cameraPreview;
        RenderTexture textura;
        MotoController moto;
        Renderer[] piloto;bool[] visibilidade;Light chave,preenchimento;
        static float ultimoAngulo=-135f,ultimaAltura=14f;
        float angulo = -135f, altura = 14f, distancia = 2.8f;
        Vector3 centroLocal=new Vector3(0f,.68f,0f);float minimo=.6f;
        /// <summary>Categoria de luz aberta: a moto mostra o conjunto funcionando enquanto a prévia estiver na tela.</summary>
        public MotoSlot? luz;
        public void Preparar(MotoController alvo)
        {
            moto = alvo;
            piloto=Rider.Instance!=null?Rider.Instance.GetComponentsInChildren<Renderer>():new Renderer[0];visibilidade=new bool[piloto.Length];
            RenderPipelineManager.beginCameraRendering+=AntesDaCamera;RenderPipelineManager.endCameraRendering+=DepoisDaCamera;
            angulo=ultimoAngulo;altura=ultimaAltura;
            // mesma proporção do quadro na tela, senão a moto sai esticada
            var quadro = ((RectTransform)transform).rect; float nitidez = Application.isMobilePlatform ? 1.25f : 1.9f; int larg = quadro.width > 8f ? Mathf.Clamp(Mathf.RoundToInt(quadro.width * nitidez), 256, 2048) : 1500, alt = quadro.width > 8f ? Mathf.Clamp(Mathf.RoundToInt(quadro.height * nitidez), 128, 2048) : 975;
            textura = new RenderTexture(larg, alt, 24) { name = "Oficina · prévia da moto" };
            var g = new GameObject("Câmera da oficina"); cameraPreview = g.AddComponent<Camera>();
            cameraPreview.targetTexture = textura; cameraPreview.clearFlags = CameraClearFlags.SolidColor;
            cameraPreview.backgroundColor = new Color(0.075f, 0.09f, 0.11f);
            cameraPreview.cullingMask = 1 << 2; cameraPreview.fieldOfView = 34f;
            cameraPreview.nearClipPlane = 0.05f; cameraPreview.farClipPlane = 14f; cameraPreview.depth = -10f;
            cameraPreview.allowHDR = !Application.isMobilePlatform; cameraPreview.allowMSAA = false;
            chave=Luz(g.transform,new Vector3(-1.2f,1.4f,.5f),3.2f,new Color(1f,.96f,.90f));
            preenchimento=Luz(g.transform,new Vector3(1.5f,.4f,1.3f),2.1f,new Color(.80f,.89f,1f));
            GetComponent<RawImage>().texture = textura;
            LateUpdate();
        }
        static Light Luz(Transform pai,Vector3 pos,float intensidade,Color cor){var g=new GameObject("Luz de inspeção da oficina");g.transform.SetParent(pai,false);g.transform.localPosition=pos;var l=g.AddComponent<Light>();l.type=LightType.Point;l.intensity=intensidade;l.range=6;l.color=cor;l.shadows=LightShadows.None;l.cullingMask=1<<2;return l;}
        void AntesDaCamera(ScriptableRenderContext _,Camera cam){if(cam!=cameraPreview)return;for(int i=0;i<piloto.Length;i++)if(piloto[i]!=null){visibilidade[i]=piloto[i].forceRenderingOff;piloto[i].forceRenderingOff=true;}}
        void DepoisDaCamera(ScriptableRenderContext _,Camera cam){if(cam!=cameraPreview)return;RestaurarPiloto();}
        void RestaurarPiloto(){if(piloto==null)return;for(int i=0;i<piloto.Length;i++)if(piloto[i]!=null)piloto[i].forceRenderingOff=visibilidade[i];}
        public void OnDrag(PointerEventData e) { angulo -= e.delta.x * 0.4f; altura = Mathf.Clamp(altura + e.delta.y * 0.2f, -5f, 60f);ultimoAngulo=angulo;ultimaAltura=altura; }
        public void OnScroll(PointerEventData e) { distancia = Mathf.Clamp(distancia - e.scrollDelta.y * 0.2f, minimo, 4.5f); }
        public void Zoom(float passo){distancia=Mathf.Clamp(distancia+passo*Mathf.Clamp01(distancia),minimo,4.5f);}
        /// <summary>Enquadra a saída principal: boca, ponteira e o espaço da chama.</summary>
        public void FocarBoca()
        {
            if(moto==null||moto.exhaust==null||moto.exhaust.Bocas.Count==0)return;
            Vector3 p=Vector3.zero,d=Vector3.zero;int n=moto.exhaust.Bocas.Count;for(int i=0;i<n;i++){moto.exhaust.Pose(i,out var a,out var q);p+=a;d+=q*Vector3.forward;}
            p=moto.leanPivot.InverseTransformPoint(p/n);d=moto.leanPivot.InverseTransformDirection(d.normalized);
            centroLocal=p+d*.10f;minimo=.35f;distancia=1.25f;altura=10f;angulo=p.x>=-.02f?-62f:62f;LateUpdate();
        }
        public void Focar(MotoMontagem.Slot slot)
        {
            if(slot==null){centroLocal=new Vector3(0,.68f,0);distancia=2.8f;return;}
            centroLocal=slot.volume.center;distancia=slot.tipo==MotoSlot.Escape?1.4f:KxKitsLuz.EhLuz(slot.tipo)?1.25f:1.8f;
            if(slot.objeto!=null){var info=slot.objeto.GetComponent<MotoPecaModelo>();if(info!=null)centroLocal=moto.leanPivot.InverseTransformPoint(info.transform.TransformPoint(info.volume.center));}
            angulo=slot.tipo==MotoSlot.Escape?-65f:slot.tipo==MotoSlot.Painel?-12f:slot.tipo==MotoSlot.Rabeta||slot.tipo==MotoSlot.Placa||slot.tipo==MotoSlot.SetasTras||slot.tipo==MotoSlot.Bagagem?-40f:slot.tipo==MotoSlot.LuzLanterna?-18f:KxKitsLuz.EhLuz(slot.tipo)?-162f:-145f;altura=slot.tipo==MotoSlot.Painel?28f:12f;
        }
        void LateUpdate()
        {
            if (moto == null || cameraPreview == null) return;
            if (luz != null) KxIluminacaoMoto.Demonstrar(moto, luz.Value);
            Vector3 centro = moto.leanPivot.TransformPoint(centroLocal);
            Quaternion q = moto.leanPivot.rotation * Quaternion.Euler(altura, angulo, 0f);
            cameraPreview.transform.SetPositionAndRotation(centro + q * Vector3.back * distancia, q);
        }
        void OnEnable() { if (cameraPreview != null) cameraPreview.enabled = true;if(chave!=null)chave.enabled=true;if(preenchimento!=null)preenchimento.enabled=true; }
        void OnDisable() { if (cameraPreview != null) cameraPreview.enabled = false;if(chave!=null)chave.enabled=false;if(preenchimento!=null)preenchimento.enabled=false;RestaurarPiloto(); }
        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering-=AntesDaCamera;RenderPipelineManager.endCameraRendering-=DepoisDaCamera;RestaurarPiloto();
            if (cameraPreview != null) Destroy(cameraPreview.gameObject);
            if (textura != null) { textura.Release(); Destroy(textura); }
        }
    }
}
