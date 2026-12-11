using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>Vitrine local. O rig de jogo reage a um cenário repetível em tempo não escalado.</summary>
    [DefaultExecutionOrder(-200)]
    sealed class HudMolejoPrevia : MonoBehaviour, IDragHandler
    {
        // A moto de vitrine fica fora de alcance da câmera, dos pontos de colisão e dos sons da partida.
        static readonly Vector3 Posicao = new Vector3(0f, -1000f, 0f);
        const int Camada = 29;
        MotoController moto;
        Rider piloto, garupa;
        Camera cameraPrevia;
        RenderTexture quadro;
        int modelo, cenario;
        bool editarGarupa, porMoto;
        float tempo, angulo = -118f, altura = 12f;

        public bool Montar(int tipoModelo, MotoController usada)
        {
            if (KxGame.Instance == null) return false;
            modelo = tipoModelo;
            tempo = 0f;
            moto = KxGame.Instance.BuildRemoteBike(modelo, out piloto, out var pintura, out _);
            if (moto == null || piloto == null)
            {
                Liberar();
                return false;
            }

            moto.name = "Moto da prévia MOLEJO";
            moto.transform.position = Posicao;
            moto.GetComponent<Rigidbody>().position = Posicao;
            piloto.name = "Piloto da prévia MOLEJO";
            piloto.PreviaMolejoAtiva = true;

            if (usada != null && usada.tipoModelo == modelo)
            {
                var montagem = usada.GetComponent<MotoMontagem>();
                if (montagem != null) moto.GetComponent<MotoMontagem>().Receber(montagem.Capturar());
                var pinturaPorPeca = usada.GetComponent<MotoPersonalizacao>();
                if (pinturaPorPeca != null) moto.GetComponent<MotoPersonalizacao>().ReceberCores(pinturaPorPeca.CapturarCores());
                if (pintura != null && pintura.HasProperty("_BaseColor"))
                    pintura.SetColor("_BaseColor", Hud.Cores[KxGame.IndiceCor(modelo)].cor);
            }

            garupa = Rider.CreateRemote(moto.leanPivot, moto);
            if (garupa != null)
            {
                garupa.name = "Garupa da prévia MOLEJO";
                garupa.PreviaMolejoAtiva = true;
                garupa.SetPillion(moto);
                garupa.transform.position = Posicao;
                DefinirCamada(garupa.transform);
                garupa.gameObject.SetActive(false);
            }

            DefinirCamada(moto.transform);
            foreach (var fonte in moto.GetComponentsInChildren<AudioSource>(true))
            {
                fonte.Stop();
                fonte.enabled = false;
            }

            quadro = new RenderTexture(736, 550, 24) { name = "MOLEJO · prévia corporal" };
            GetComponent<RawImage>().texture = quadro;
            var suporte = new GameObject("Câmera da prévia MOLEJO");
            cameraPrevia = suporte.AddComponent<Camera>();
            cameraPrevia.targetTexture = quadro;
            cameraPrevia.clearFlags = CameraClearFlags.SolidColor;
            cameraPrevia.backgroundColor = new Color(.075f, .09f, .11f);
            cameraPrevia.cullingMask = 1 << Camada;
            cameraPrevia.fieldOfView = 33f;
            cameraPrevia.nearClipPlane = .05f;
            cameraPrevia.farClipPlane = 12f;
            cameraPrevia.depth = -10f;
            cameraPrevia.allowHDR = false;
            cameraPrevia.allowMSAA = false;
            Luz(new Vector3(-2f, 2.8f, 1.7f), 3.9f, new Color(1f, .94f, .87f));
            Luz(new Vector3(1.9f, 2.1f, -1.5f), 2.5f, new Color(.8f, .9f, 1f));
            AtualizarCamera();
            return true;
        }

        void Luz(Vector3 posicao, float intensidade, Color cor)
        {
            var g = new GameObject("Luz da prévia MOLEJO");
            g.transform.SetParent(moto.transform, false);
            g.transform.position = Posicao + posicao;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 7f;
            l.color = cor;
            l.intensity = intensidade;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Camada;
        }

        static void DefinirCamada(Transform t)
        {
            t.gameObject.layer = Camada;
            for (int i = 0; i < t.childCount; i++) DefinirCamada(t.GetChild(i));
        }

        public void Selecionar(bool alvoGarupa, bool escopoMoto, int novoCenario)
        {
            if (cenario != novoCenario) tempo = 0f;
            editarGarupa = alvoGarupa;
            porMoto = escopoMoto;
            cenario = novoCenario;
            if (garupa != null) garupa.gameObject.SetActive(alvoGarupa);
            if (moto != null) AtualizarPoseMoto();
        }

        void Update()
        {
            if (moto == null) return;
            tempo = Mathf.Repeat(tempo + Mathf.Min(.05f, Time.unscaledDeltaTime), MolejoConfiguracoes.DuracaoPrevia);
            AtualizarPoseMoto();
        }

        static float Pulso(float t, float inicio, float fim)
        {
            float onda = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(inicio, fim, t));
            return onda * onda;
        }

        void AtualizarPoseMoto()
        {
            MolejoConfiguracoes.AtualizarPrevia(modelo, editarGarupa, porMoto, cenario, tempo);
            float acel = cenario == 0 ? Pulso(tempo, .25f, 2.5f) : .55f;
            float freio = cenario == 0 ? Pulso(tempo, 3f, 5f) : 0f;
            float grau = cenario == 1 ? Pulso(tempo, .15f, 5.85f) : 0f;
            float quebrao = grau * Mathf.Sin((tempo - .3f) * 3.4f);
            float impacto = cenario == 2 ? Pulso(tempo, 2.7f, 3.35f) : 0f;
            float zerinho = cenario == 3 ? Pulso(tempo, .15f, 5.85f) : 0f;
            Quaternion giro = Quaternion.Euler(0f, cenario == 3 ? tempo * 60f : 0f, 0f);
            moto.transform.rotation = giro;
            float omega = Mathf.PI / 5.7f;
            float arfagem = grau > 0f ? 48f * omega * Mathf.Sin(2f * omega * (tempo - .15f)) : 0f;
            float vel = cenario == 3 ? 5f - 1.2f * zerinho : 5f + 5f * acel - 2f * freio;
            var estado = new MotoNet
            {
                pos = Posicao,
                rot = giro,
                vel = giro * Vector3.forward * vel,
                speed = vel,
                rpm = 1800f + acel * 3200f,
                throttle = acel,
                wheelie = 48f * grau,
                lean = 16f * quebrao + 22f * zerinho,
                steer = .43f * quebrao + .66f * zerinho,
                apoioCorpo = grau * .45f,
                estercoVisual = -18f * quebrao + 28f * zerinho,
                velocidadeArfagem = arfagem,
                frente = freio,
                suspensao = -.055f * impacto,
                arfagem = 2.3f * impacto,
                temErgonomia = true,
                flags = 5
            };
            moto.ReadNet(estado);
        }

        public void OnDrag(PointerEventData evento)
        {
            angulo -= evento.delta.x * .35f;
            altura = Mathf.Clamp(altura + evento.delta.y * .2f, -6f, 40f);
            AtualizarCamera();
        }

        void AtualizarCamera()
        {
            if (cameraPrevia == null) return;
            Quaternion rotacao = Quaternion.Euler(altura, angulo, 0f);
            Vector3 alvo = Posicao + new Vector3(0f, 1.06f, -.15f);
            cameraPrevia.transform.SetPositionAndRotation(alvo + rotacao * Vector3.back * 4.15f, rotacao);
        }

        void OnDisable() => Liberar();
        void OnDestroy() => Liberar();

        public void Liberar()
        {
            MolejoConfiguracoes.EncerrarPrevia();
            if (garupa != null)
            {
                garupa.gameObject.SetActive(false);
                Destroy(garupa.gameObject);
                garupa = null;
            }
            if (moto != null)
            {
                moto.gameObject.SetActive(false);
                KxAcabamentoMoto.Liberar(new[] { moto.gameObject });
                Destroy(moto.gameObject);
                moto = null;
                piloto = null;
            }
            if (cameraPrevia != null)
            {
                cameraPrevia.enabled = false;
                Destroy(cameraPrevia.gameObject);
                cameraPrevia = null;
            }
            if (quadro != null)
            {
                GetComponent<RawImage>().texture = null;
                quadro.Release();
                Destroy(quadro);
                quadro = null;
            }
        }
    }
}
