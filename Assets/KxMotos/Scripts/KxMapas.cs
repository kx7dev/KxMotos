using System.Collections;
using System.Collections.Generic;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Mapas do jogo.
    ///  - "cidade": a cidade gerada por código (CityBuilder), como sempre foi.
    ///  - "pg2": o mapa Projeto Grau 2, importado (Assets/KxMotos/Maps/ProjetoGrau2). É uma cena própria
    ///    (KxMapa_ProjetoGrau2) carregada POR CIMA da cena principal: a moto, o piloto, a câmera, a HUD e o online
    ///    continuam sendo montados pelo KxGame exatamente como antes. O mapa só traz o cenário e as colisões.
    ///
    /// Dados que vêm junto (Resources/Mapas):
    ///  - ProjetoGrau2_ruas.json: pontos de rua tirados das faixas de tráfego do mapa original (para nascer e para
    ///    "voltar para a rua") e a direção do sol original.
    ///  - ProjetoGrau2_mapa.png/.json: minimapa (vista de cima), gerado no editor (menu KxMotos > Mapa Projeto Grau 2).
    ///
    /// Online: quem cria a sala grava o mapa nela; quem entra num mapa diferente troca de mapa e entra de novo sozinho.
    /// </summary>
    public static class KxMapas
    {
        public const string Cidade = "cidade", ProjetoGrau2 = "pg2";
        public static readonly string[] Ids = { Cidade, ProjetoGrau2 };
        const string Pref = "kx_mapa";
        const string PropSala = "mapa";

        class Externo { public string cena, ruas, minimapa; }

        static Externo Info(string id) => id == ProjetoGrau2
            ? new Externo { cena = "KxMapa_ProjetoGrau2", ruas = "Mapas/ProjetoGrau2_ruas", minimapa = "Mapas/ProjetoGrau2_mapa" }
            : null;

        [System.Serializable] class Sol { public float[] rot; public float[] cor; public float intensidade; }
        [System.Serializable] class Ruas { public int versao; public string nome; public string cena; public Sol sol; public float[] ruas; }
        [System.Serializable] class Minimapa { public float centroX, centroZ, tamanho; }

        // nome mostrado no jogo (botão MAPA da pausa e tela de carregamento); o id interno "pg2" continua o mesmo
        public static string NomeDe(string id) => id == ProjetoGrau2 ? "Bairro KX" : "Cidade KxMotos";

        /// <summary>O mapa existe neste build? (cena no Build Settings e dados em Resources)</summary>
        public static bool Disponivel(string id)
        {
            if (id == Cidade) return true;
            var i = Info(id);
            return i != null && Application.CanStreamedLevelBeLoaded(i.cena) && Resources.Load<TextAsset>(i.ruas) != null;
        }

        /// <summary>Mapa escolhido no menu (fica salvo no aparelho). Padrão: Projeto Grau 2, se estiver no build.</summary>
        public static string Escolhido
        {
            get
            {
                string s = PlayerPrefs.GetString(Pref, ProjetoGrau2);
                return Disponivel(s) ? s : Cidade;
            }
            set { PlayerPrefs.SetString(Pref, value); PlayerPrefs.Save(); }
        }

        /// <summary>Mapa montado agora.</summary>
        public static string Atual { get; private set; } = Cidade;
        public static bool UsandoMapaImportado => Atual != Cidade;
        /// <summary>false enquanto a cena do mapa ainda está carregando.</summary>
        public static bool Pronto { get; private set; } = true;

        static string entrarNaSala;   // código da sala para entrar depois de trocar de mapa

        // ------------------------------------------------------------------ montagem (chamado pelo KxGame.Awake)
        /// <summary>
        /// Monta o mapa escolhido. Para a cidade de código devolve false (o KxGame chama o CityBuilder como antes).
        /// Para um mapa importado: preenche os pontos de rua e o minimapa já, pausa a física e carrega a cena por cima;
        /// quando ela chega, ajusta a altura dos pontos ao chão, coloca a moto na rua e solta a física.
        /// </summary>
        public static bool Montar(List<Vector3> pontos, List<Vector3> direcoes)
        {
            Runner.Criar();
            Atual = Escolhido;
            var info = Info(Atual);
            if (info == null) { Pronto = true; return false; }

            var ta = Resources.Load<TextAsset>(info.ruas);
            Ruas dados = ta != null ? JsonUtility.FromJson<Ruas>(ta.text) : null;
            if (dados == null || dados.ruas == null || dados.ruas.Length < 10)
            {
                Debug.LogWarning("[KxMotos] Dados do mapa " + Atual + " não encontrados. Usando a cidade.");
                Atual = Cidade; Pronto = true; return false;
            }

            // nada da cidade de código: sem grade de ruas no mapa da HUD, sem garagens/oficinas dela
            CityMap.Begin(0, 0f, 0f, 0f, 0f);
            Locais.Todos.Clear();
            LocaisMapa.Montar(Atual);   // oficina, remap e pontos de carro marcados à mão neste mapa (com seta 3D)

            pontos.Clear(); direcoes.Clear();
            var r = dados.ruas;
            for (int i = 0; i + 4 < r.Length; i += 5)
            {
                pontos.Add(new Vector3(r[i], r[i + 1], r[i + 2]));
                var d = new Vector3(r[i + 3], 0f, r[i + 4]);
                direcoes.Add(d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward);
            }

            var tex = Resources.Load<Texture2D>(info.minimapa);
            var mj = Resources.Load<TextAsset>(info.minimapa);
            var mm = mj != null ? JsonUtility.FromJson<Minimapa>(mj.text) : null;
            if (tex != null && mm != null && mm.tamanho > 1f)
            {
                CityBuilder.MapTexture = tex;
                CityBuilder.MapCenter = new Vector2(mm.centroX, mm.centroZ);
                CityBuilder.MapSize = mm.tamanho;
            }
            else CityBuilder.MapTexture = null;

            Pronto = false;
            Runner.I.Carregar(info, dados, pontos);
            return true;
        }

        // ------------------------------------------------------------------ troca de mapa
        /// <summary>Próximo mapa disponível (para o botão do menu).</summary>
        public static string Proximo(string id)
        {
            int k = System.Array.IndexOf(Ids, id);
            for (int n = 1; n <= Ids.Length; n++)
            {
                string c = Ids[(k + n + Ids.Length) % Ids.Length];
                if (Disponivel(c)) return c;
            }
            return id;
        }

        /// <summary>Troca de mapa: salva a escolha e reinicia o mundo (sai da sala online, se estiver em uma).</summary>
        public static void Trocar(string id)
        {
            if (!Disponivel(id)) return;
            Escolhido = id;
            Time.timeScale = 1f;
            AudioListener.pause = false;   // a pausa do menu deixa o som pausado
            var principal = SceneManager.GetSceneAt(0);
            SceneManager.LoadScene(principal.buildIndex >= 0 ? principal.buildIndex : 0, LoadSceneMode.Single);
        }

        /// <summary>Usado pelo online: troca para o mapa da sala e entra nela de novo depois de carregar.</summary>
        public static void TrocarEEntrar(string id, string codigoDaSala)
        {
            entrarNaSala = codigoDaSala;
            Trocar(id);
        }

        // ------------------------------------------------------------------ online
        /// <summary>Propriedades gravadas na sala por quem cria (só membros leem).</summary>
        public static Dictionary<string, SessionProperty> PropriedadesDaSala() => new Dictionary<string, SessionProperty>
        {
            { PropSala, new SessionProperty(Atual, VisibilityPropertyOptions.Member) },
        };

        /// <summary>Mapa da sala (sala criada por versão antiga do jogo = cidade).</summary>
        public static string MapaDaSala(ISession s)
        {
            if (s?.Properties != null && s.Properties.TryGetValue(PropSala, out var p) && p != null && !string.IsNullOrEmpty(p.Value))
                return p.Value;
            return Cidade;
        }

        // ------------------------------------------------------------------ recarregar o mundo
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Atual = Cidade; Pronto = true; entrarNaSala = null;
            SceneManager.sceneLoaded -= AoCarregarCena;
            SceneManager.sceneLoaded += AoCarregarCena;
        }

        static void AoCarregarCena(Scene s, LoadSceneMode modo)
        {
            // trocar de mapa recarrega a cena principal: o KxGame nasce de novo (o Boot dele só roda na 1ª vez)
            if (modo != LoadSceneMode.Single || Time.frameCount <= 1) return;
            if (Object.FindAnyObjectByType<KxGame>() == null)
                new GameObject("KxGame").AddComponent<KxGame>();
        }

        // ------------------------------------------------------------------ carregamento (corrotina + tela)
        class Runner : MonoBehaviour
        {
            public static Runner I;
            GameObject tela;
            Text texto;

            public static void Criar()
            {
                if (I != null) return;
                I = new GameObject("KxMapas").AddComponent<Runner>();
            }

            void Start()
            {
                if (!string.IsNullOrEmpty(entrarNaSala)) StartCoroutine(EntrarNaSalaDepois());
            }

            IEnumerator EntrarNaSalaDepois()
            {
                while (!Pronto) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
                string c = entrarNaSala;
                entrarNaSala = null;
                if (KxOnline.Instance != null && !string.IsNullOrEmpty(c)) KxOnline.Instance.JoinRoom(c);
            }

            public void Carregar(Externo info, Ruas dados, List<Vector3> pontos) => StartCoroutine(CarregarRotina(info, dados, pontos));

            IEnumerator CarregarRotina(Externo info, Ruas dados, List<Vector3> pontos)
            {
                float escala = Time.timeScale;
                Time.timeScale = 0f;   // sem física até o chão existir (a moto cairia no vazio)
                MostrarTela("Carregando mapa " + NomeDe(Atual) + "...");
                var op = SceneManager.LoadSceneAsync(info.cena, LoadSceneMode.Additive);
                if (op == null)
                {
                    Debug.LogError("[KxMotos] Cena do mapa não está no build: " + info.cena);
                    Time.timeScale = escala > 0f ? escala : 1f;
                    EsconderTela(); Pronto = true; yield break;
                }
                while (!op.isDone)
                {
                    if (texto != null) texto.text = "Carregando mapa " + NomeDe(Atual) + "...  " + Mathf.RoundToInt(op.progress * 100f) + "%";
                    yield return null;
                }
                var cena = SceneManager.GetSceneByName(info.cena);
                Preparar(cena, dados);
                Physics.SyncTransforms();
                AjustarAoChao(pontos);
                yield return null;
                Pronto = true;
                Time.timeScale = escala > 0f ? escala : 1f;
                KxGame.Instance?.ResetBikeToTrack();
                EsconderTela();
            }

            static void Preparar(Scene cena, Ruas dados)
            {
                // o sol do mapa fica na cena só para assar luz no editor; no jogo vale o sol do KxMotos,
                // virado para a mesma direção do sol original do mapa
                Light solMapa = null;
                if (cena.IsValid())
                    foreach (var root in cena.GetRootGameObjects())
                        foreach (var l in root.GetComponentsInChildren<Light>(true))
                            if (l.type == LightType.Directional) { solMapa = l; l.enabled = false; }
                if (dados.sol != null && dados.sol.rot != null && dados.sol.rot.Length == 4)
                {
                    var rot = new Quaternion(dados.sol.rot[0], dados.sol.rot[1], dados.sol.rot[2], dados.sol.rot[3]);
                    foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                        if (l.type == LightType.Directional && l != solMapa && l.enabled) l.transform.rotation = rot;
                }
                // celular: troca de LOD um pouco mais cedo (o mapa já vem com LOD Groups)
                if (Plataforma.Toque) QualitySettings.lodBias = Mathf.Min(QualitySettings.lodBias, 1f);
            }

            /// <summary>Os pontos de rua vêm das faixas de tráfego: coloca cada um em cima do chão de verdade.</summary>
            static void AjustarAoChao(List<Vector3> pontos)
            {
                int mask = ~(1 << 2);
                for (int i = 0; i < pontos.Count; i++)
                {
                    var p = pontos[i];
                    if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit h, 14f, mask, QueryTriggerInteraction.Ignore))
                        pontos[i] = new Vector3(p.x, h.point.y + 0.05f, p.z);
                }
            }

            void MostrarTela(string msg)
            {
                if (tela != null) { texto.text = msg; tela.SetActive(true); return; }
                tela = new GameObject("TelaCarregandoMapa");
                tela.transform.SetParent(transform, false);
                var c = tela.AddComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 5000;
                var sc = tela.AddComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1920f, 1080f);
                sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                var bg = new GameObject("Fundo", typeof(RectTransform), typeof(Image));
                bg.transform.SetParent(tela.transform, false);
                var rt = (RectTransform)bg.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                bg.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 1f);
                var tg = new GameObject("Texto", typeof(RectTransform), typeof(Text));
                tg.transform.SetParent(tela.transform, false);
                var tr = (RectTransform)tg.transform;
                tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
                tr.sizeDelta = new Vector2(1400f, 120f);
                texto = tg.GetComponent<Text>();
                texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                texto.fontSize = 44;
                texto.alignment = TextAnchor.MiddleCenter;
                texto.color = Color.white;
                texto.text = msg;
            }

            void EsconderTela()
            {
                if (tela != null) tela.SetActive(false);
            }
        }
    }
}
