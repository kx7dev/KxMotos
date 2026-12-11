using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Bocas do escapamento e o evento de afterfire: posição, direção e raio reais de cada saída, o som espacial do estouro e a
    /// contagem que vai para a rede. Chama, luz, partículas e calor do mesmo evento ficam no EscapeSistema, disparados no mesmo
    /// quadro: som e imagem nunca saem separados.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class ExhaustFx : MonoBehaviour
    {
        public sealed class Boca
        {
            public Transform ancora; public Vector3 ponto, eixo, cima; public float raio = .018f, peso = 1f;
            /// <summary>Bocas com o mesmo número saem do mesmo tubo e dividem o gás do mesmo evento.</summary>
            public int ligada;
        }
        public EngineAudio engineAudio;
        public ChaseCamera chaseCamera;
        public float raioBoca = .018f;
        [System.NonSerialized] public int popCount;
        [System.NonSerialized] public float lastPop;
        [System.NonSerialized] public bool lastAthlon;
        [System.NonSerialized] public uint lastPacote;
        readonly List<Boca> bocas = new List<Boca>(4);
        public IReadOnlyList<Boca> Bocas => bocas;
        MotoController moto; double proximoVisual; int recentes; float janelaRecentes;

        // ------------------------------------------------------------------ som
        AudioSource estalo, eco; AudioLowPassFilter filtro, filtroEco; readonly AudioClip[] clips = new AudioClip[4 * Variantes]; const int Variantes = 3;
        int tipoSom = -1, taxaSom, ultimoClip = -1; string escapeSom; float timbreSom;
        struct Adiado { public float em, volume, tom; public int clip; public bool eco; }
        readonly List<Adiado> adiados = new List<Adiado>(8); float proximoEco, atrasoEco, forcaEco; Vector3 pontoEco;
        public int SonsTocados { get; private set; } public float UltimoAtrasoEco => atrasoEco;

        static readonly Dictionary<int, int[]> Ligadas = new Dictionary<int, int[]> { { 6, new[] { 0, 0, 1, 1 } }, { 8, new[] { 0, 1 } } };

        // ------------------------------------------------------------------ bocas
        void Limpar() => bocas.Clear();
        void Somar(Transform ancora, Vector3 ponto, Vector3 eixo, Vector3 cima, float raio, float peso = 1f, int ligada = 0)
        {
            bocas.Add(new Boca { ancora = ancora, ponto = ponto, eixo = eixo.normalized, cima = cima, raio = Mathf.Clamp(raio, .006f, .045f), peso = peso, ligada = ligada });
            if (bocas.Count == 1) { raioBoca = bocas[0].raio; Seguir(); }
        }
        /// <summary>Uma boca medida na própria peça (ponteiras do catálogo).</summary>
        public void FixarBoca(Transform ancora, Vector3 ponto, Vector3 eixo, float raio, bool duas) { Limpar(); Somar(ancora, ponto, eixo, Vector3.up, raio); }
        /// <summary>Escapamento modelado para esta moto: cada saída vem com centro, direção e raio da própria malha.</summary>
        public void FixarPeca(EscapePeca p)
        {
            Limpar(); for (int i = 0; i < p.bocas.Length; i++) { int lig = p.moto == 6 && p.bocas.Length == 4 ? i / 2 : p.moto == 8 ? i : 0; float maior = Mathf.Max(p.raios); Somar(p.transform, p.bocas[i], p.eixos[i], Vector3.up, p.raios[i], Mathf.Clamp01(p.raios[i] * p.raios[i] / (maior * maior)), lig); }
        }
        public void Pose(int i, out Vector3 p, out Quaternion q)
        {
            if (i < 0 || i >= bocas.Count || bocas[i].ancora == null) { p = transform.position; q = transform.rotation; return; }
            var b = bocas[i]; p = b.ancora.TransformPoint(b.ponto); var f = b.ancora.TransformDirection(b.eixo); var c = b.ancora.TransformDirection(b.cima); q = Quaternion.LookRotation(f, Mathf.Abs(Vector3.Dot(f.normalized, c.normalized)) > .98f ? b.ancora.right : c);
        }
        void Seguir() { if (bocas.Count == 0 || bocas[0].ancora == null) return; Pose(0, out var p, out var q); transform.SetPositionAndRotation(p, q); }

        /// <summary>Saídas do escapamento de fábrica. Prende cada uma à peça mais próxima da boca: acompanha suspensão, grau e queda.</summary>
        public void Encaixar(MotoController m, int tipo)
        {
            moto = m; ConfigurarSom(tipo, engineAudio != null ? engineAudio.PerfilEscape : "original");
            Vector3 p0 = m.leanPivot.InverseTransformPoint(transform.position), d0 = m.leanPivot.InverseTransformDirection(transform.forward); var pontos = new List<Vector3> { p0 }; var eixos = new List<Vector3> { d0 };
            float raio = tipo == 2 ? .0105f : tipo == 3 ? .0115f : tipo == 1 ? .012f : tipo == 4 ? .016f : tipo == 6 ? .023f : .015f;
            if (tipo == 3) { pontos.Add(new Vector3(.2443f, .5219f, -.7613f)); eixos.Add(d0); }
            var ficha = KxGame.Ficha(tipo); if (ficha != null && ficha.SaidasEscape.Length > 1) { pontos.Clear(); eixos.Clear(); for (int i = 0; i < ficha.SaidasEscape.Length; i++) { pontos.Add(ficha.SaidasEscape[i]); eixos.Add(i < ficha.EixosEscape.Length ? ficha.EixosEscape[i] : ficha.EscapeDir); } }
            Limpar(); Ligadas.TryGetValue(tipo, out var lig);
            for (int i = 0; i < pontos.Count; i++)
            {
                Vector3 alvo = m.leanPivot.TransformPoint(pontos[i]); var ancora = Ancora(m, alvo); Somar(ancora, ancora.InverseTransformPoint(alvo), ancora.InverseTransformDirection(m.leanPivot.TransformDirection(eixos[i])), ancora.InverseTransformDirection(m.leanPivot.up), tipo == 3 && i == 1 ? .0135f : raio, 1f, lig != null && i < lig.Length ? lig[i] : 0);
            }
            AtualizarSom();
        }

        Transform Ancora(MotoController m, Vector3 alvo)
        {
            Transform referencia = m.leanPivot; float melhor = .10f * .10f; SkinnedMeshRenderer escolhida = null; int indice = 0;
            foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Rider>() != null || r.bounds.SqrDistance(alvo) > .10f * .10f) continue;
                bool roda = false; if (m.wheelVisuals != null) foreach (var w in m.wheelVisuals) if (w != null && (r.transform == w || r.transform.IsChildOf(w))) { roda = true; break; }
                if (roda) continue; Mesh mesh = null; bool own = false; var mf = r.GetComponent<MeshFilter>(); if (mf != null) mesh = mf.sharedMesh;
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null && sk.sharedMesh.isReadable) { mesh = new Mesh(); sk.BakeMesh(mesh, true); own = true; }
                if (mesh == null || !mesh.isReadable) continue; var vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) { float d = (r.transform.TransformPoint(vertices[i]) - alvo).sqrMagnitude; if (d < melhor) { melhor = d; referencia = r.transform; escolhida = r as SkinnedMeshRenderer; indice = i; } }
                if (own) Destroy(mesh);
            }
            if (escolhida != null)
            {
                var pesos = escolhida.sharedMesh.boneWeights; var ossos = escolhida.bones; if (indice < pesos.Length && pesos[indice].weight0 > .7f && pesos[indice].boneIndex0 < ossos.Length && ossos[pesos[indice].boneIndex0] != null) referencia = ossos[pesos[indice].boneIndex0];
            }
            return referencia;
        }

        void LateUpdate()
        {
            Seguir(); float t = Time.unscaledTime;
            for (int i = adiados.Count - 1; i >= 0; i--) if (t >= adiados[i].em) { var a = adiados[i]; adiados.RemoveAt(i); if (a.eco) { if (eco != null) { eco.transform.position = pontoEco; eco.pitch = a.tom; eco.PlayOneShot(clips[a.clip], a.volume); } } else Tocar(a.clip, a.volume, a.tom, false); }
        }

        // ------------------------------------------------------------------ eventos
        void Awake()
        {
            AudioSource Fonte(string nome, Transform pai, float min) { var go = new GameObject(nome) { layer = 2 }; go.transform.SetParent(pai, false); var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 1; s.minDistance = min; s.maxDistance = 160; s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0; s.volume = .8f; return s; }
            estalo = Fonte("SomDaPonteira", transform, 4f); eco = Fonte("EcoDaPonteira", transform, 5f); filtro = estalo.gameObject.AddComponent<AudioLowPassFilter>(); filtro.cutoffFrequency = 22000f; filtroEco = eco.gameObject.AddComponent<AudioLowPassFilter>(); filtroEco.cutoffFrequency = 2600f;
            ConfigurarSom(0, "original");
        }
        /// <summary>Compatibilidade com pacotes antigos: só a força do estalo.</summary>
        public void Pop(float k) => Pop(k, false);
        public void Pop(float k, bool athlon)
        {
            if (!float.IsFinite(k) || k <= 0f) return; k = Mathf.Clamp01(k);
            Disparar(new EventoEscape { energia = k, athlon = athlon, tipo = k < .16f ? TipoEstouro.Estalinho : k < .36f ? TipoEstouro.EstaloSeco : k < .66f ? TipoEstouro.Estouro : TipoEstouro.EstouroForte, pulsos = 1, riqueza = .2f + .7f * k, chama = k > .35f ? (k - .3f) * 1.1f : 0f, duracao = .05f + .09f * k, semente = (ushort)(popCount * 677 & 4095) });
        }
        /// <param name="soBoca">-1 = todas; 0.. = testar uma saída (oficina).</param>
        /// <param name="previa">Teste da oficina: toca com o motor desligado e não aquece nem suja a moto.</param>
        public void Disparar(EventoEscape ev, int soBoca = -1, bool previa = false)
        {
            if (!isActiveAndEnabled || !float.IsFinite(ev.energia) || ev.energia <= 0f) return; if (!previa && moto != null && (!moto.EngineOn || moto.Crashed || moto.Guardada)) return;
            ev.energia = Mathf.Clamp01(ev.energia); ev.chama = Mathf.Clamp01(ev.chama); ev.pulsos = (byte)Mathf.Clamp(ev.pulsos, 1, 4);
            if (!previa) { popCount++; lastPop = ev.energia; lastAthlon = ev.athlon; lastPacote = ev.Empacotar(); }
            // mensagens atrasadas podem trazer vários eventos juntos, e um cliente modificado pode mandar demais: teto por segundo
            double agora = Time.unscaledTimeAsDouble; if (agora < proximoVisual) return; proximoVisual = agora + .03; if (Time.unscaledTime - janelaRecentes > 1f) { janelaRecentes = Time.unscaledTime; recentes = 0; } if (++recentes > 20) return;
            if (ev.athlon && !previa) engineAudio?.QueuePop(ev.energia); else Som(ev, previa);
            if (moto != null) EscapeSistema.Garantir(moto)?.AoQueimar(ev, bocas, soBoca, previa);
        }

        void Som(in EventoEscape ev, bool previa)
        {
            if (!Application.isPlaying || estalo == null || !estalo.isActiveAndEnabled) return; var sis = moto != null ? moto.GetComponent<EscapeSistema>() : null; var fx = sis != null ? sis.Efeito : EfeitoEscape.Padrao; uint r = ev.semente * 2654435761u | 1u; float S() { r ^= r << 13; r ^= r >> 17; r ^= r << 5; return (r & 0xFFFF) / 65536f; }
            bool pers = fx.perfil == EfeitoEscape.Personalizado; float vol = Mathf.Lerp(.30f, 1f, Mathf.Pow(ev.energia, .7f)) * (pers ? fx.volume : 1f) * KxSomMix.Motor(moto != null && moto.remote), tom = (.93f + .14f * S()) * Mathf.Lerp(1.06f, .94f, ev.energia) * (moto != null && moto.remote && engineAudio != null ? engineAudio.doppler : 1f);
            Ambiente(); float t = Time.unscaledTime;
            for (int p = 0; p < ev.pulsos; p++)
            {
                int tipo = Mathf.Max(0, (int)ev.tipo - (p > 0 ? 1 : 0)), clip = tipo * Variantes + (int)(S() * Variantes) % Variantes; if (clip == ultimoClip) clip = tipo * Variantes + (clip + 1) % Variantes; ultimoClip = clip; float v = vol * (p == 0 ? 1f : .78f - .2f * p), tm = tom * (1f + .05f * (S() - .5f));
                if (p == 0) Tocar(clip, v, tm, true); else if (adiados.Count < 10) adiados.Add(new Adiado { em = t + p * (.018f + .028f * S()), clip = clip, volume = v, tom = tm });
                if (p == 0 && forcaEco > .02f && adiados.Count < 10) adiados.Add(new Adiado { em = t + atrasoEco, clip = clip, volume = v * forcaEco, tom = tm * .985f, eco = true });
            }
        }
        void Tocar(int clip, float vol, float tom, bool conta) { if (estalo == null || clips[clip] == null) return; estalo.pitch = tom; estalo.PlayOneShot(clips[clip], vol); if (conta) SonsTocados++; }

        /// <summary>Reflexão na parede mais próxima (rua estreita, túnel, garagem): atraso e perda saem da distância medida; parede entre a boca e o ouvinte abafa.</summary>
        void Ambiente()
        {
            var veiculo = moto != null ? moto.somVeiculo : null; bool bloq = veiculo != null && veiculo.Ocluida; float dist = veiculo != null && moto.remote ? veiculo.DistanciaOuvinte : 0f; filtro.cutoffFrequency = bloq ? 1500f : Mathf.Lerp(22000f, 5500f, Mathf.Clamp01(dist / 220f));
            if (Time.unscaledTime < proximoEco) return; proximoEco = Time.unscaledTime + .35f; forcaEco = 0f; if (!KxSomMix.Espacial || KxSomMix.NivelQualidade < KxSomMix.Qualidade.Media) return;
            var p = transform.position + Vector3.up * .3f; var lado = transform.right; lado.y = 0f; lado.Normalize(); var tras = Vector3.Cross(lado, Vector3.up); float menor = 26f; int achou = 0; bool teto = Physics.Raycast(p, Vector3.up, out var ht, 9f, ~(1 << 2), QueryTriggerInteraction.Ignore); if (teto) { menor = ht.distance; pontoEco = ht.point; achou++; }
            for (int i = 0; i < 4; i++) { var d = i == 0 ? lado : i == 1 ? -lado : i == 2 ? tras : -tras; if (Physics.Raycast(p, d, out var h, 25f, ~(1 << 2), QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < .5f) { achou++; if (h.distance < menor) { menor = h.distance; pontoEco = h.point; } } }
            if (achou == 0) return; atrasoEco = Mathf.Clamp(2f * menor / 343f, .012f, .16f); forcaEco = Mathf.Clamp01(.10f * achou + (teto ? .22f : 0f)) * Mathf.Clamp01(1.15f - menor / 27f);
        }

        public void AtualizarSom() { if (moto != null) ConfigurarSom(moto.tipoModelo, engineAudio != null ? engineAudio.PerfilEscape : "original"); }
        public void ConfigurarSom(int tipo, string escape)
        {
            int hz = Mathf.Clamp(AudioSettings.outputSampleRate, 16000, 48000); var sis = moto != null ? moto.GetComponent<EscapeSistema>() : null; float timbre = sis != null && sis.Efeito.perfil == EfeitoEscape.Personalizado ? sis.Efeito.timbre : 0f;
            if (tipoSom == tipo && taxaSom == hz && escapeSom == escape && timbreSom == timbre) return; tipoSom = tipo; taxaSom = hz; escapeSom = escape; timbreSom = timbre; var motor = MotoSomPerfis.Para(tipo); var perfil = MotoSomPerfis.ParaEscape(escape, tipo); float comp = EscapeFichas.Para(tipo, escape).comprimento;
            for (int i = 0; i < clips.Length; i++)
            {
                var anterior = clips[i]; var pcm = SomPonteira.Gerar(hz, (uint)(1729 + i * 271 + tipo * 997), motor, perfil, i / Variantes, comp, timbre); clips[i] = AudioClip.Create("Estouro " + tipo + " " + escape + " " + i, pcm.Length, 1, hz, false); clips[i].SetData(pcm, 0);
                if (anterior != null) { if (Application.isPlaying) Destroy(anterior); else DestroyImmediate(anterior); }
            }
        }
        void OnDisable() { if (estalo != null) estalo.Stop(); if (eco != null) eco.Stop(); adiados.Clear(); if (moto != null) moto.GetComponent<EscapeSistema>()?.Chamas?.Parar(); }
        void OnDestroy() { foreach (var clip in clips) if (clip != null) Destroy(clip); }
    }
}
