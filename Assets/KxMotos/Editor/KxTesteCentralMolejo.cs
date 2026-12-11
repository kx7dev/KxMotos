using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace KxMotos
{
    [InitializeOnLoad]
    public static class KxTesteCentralMolejo
    {
        const string Ativo = "KxTesteCentralMolejo.Ativo";
        const string Resultado = "KxTesteCentralMolejo.Resultado";
        static int etapa, quadro, quadroCaptura;
        static double inicio;
        static string pasta;
        static Transform painel;
        static Rider pilotoReal;
        static Quaternion poseInicial;
        static int modelo;

        static KxTesteCentralMolejo()
        {
            if (SessionState.GetBool(Ativo, false)) EditorApplication.update += Avancar;
            else if (SessionState.GetInt(Resultado, -1) >= 0) EditorApplication.delayCall += Sair;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Este teste executa em batch no Editor.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Ativo, true);
            EditorApplication.update -= Avancar;
            EditorApplication.update += Avancar;
            EditorApplication.EnterPlaymode();
        }

        public static void BatchNumerico()
        {
            try
            {
                ValidarPacote();
                ValidarControlesNoSolver();
                Debug.Log("[MOLEJO] 7 perfis com codec validado. Os 29 controles têm efeito mensurável no solver.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        static void Avancar()
        {
            if (!Application.isPlaying || Time.frameCount == quadro) return;
            quadro = Time.frameCount;
            try
            {
                if (inicio == 0d) inicio = EditorApplication.timeSinceStartup;
                Exigir(EditorApplication.timeSinceStartup - inicio < 150d, "tempo excedido ao carregar ou animar a central");
                var hud = UnityEngine.Object.FindAnyObjectByType<Hud>();
                if (hud == null || Rider.Instance == null) return;
                if (etapa == 0)
                {
                    if (quadro < 5) return;
                    ValidarPacote();
                    ValidarControlesNoSolver();
                    modelo = KxGame.MotoAtual;
                    pilotoReal = Rider.Instance;
                    typeof(Hud).GetMethod("TogglePause", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
                    Clicar(hud.transform, "MOLEJO");
                    painel = hud.transform.Find("Central MOLEJO");
                    Exigir(painel != null && painel.gameObject.activeInHierarchy && Time.timeScale == 0f, "entrada pelo menu da pausa");
                    Exigir(painel.GetComponentsInChildren<Slider>(true).Length == PerfilMolejo.QuantidadeControles, "contagem de controles");
                    ExercitarConfiguracao();
                    Clicar(painel, "Corpo");
                    Exigir(painel.GetComponentsInChildren<Slider>().Length == 10, "aba de regiões do corpo");
                    Clicar(painel, "Grau e quebrão");
                    poseInicial = OssoPrevia("spine2").localRotation;
                    quadroCaptura = quadro + 30;
                    etapa++;
                    return;
                }

                if (etapa == 1 && quadro >= quadroCaptura && MolejoConfiguracoes.TryPrevia(modelo, true, out float tempo, out _) && tempo >= 1.8f)
                {
                    var ocupante = OssoPrevia("spine2");
                    Exigir(Quaternion.Angle(ocupante.localRotation, poseInicial) > .2f, "garupa deve se mover durante a pausa");
                    Exigir(Rider.Instance == pilotoReal, "prévia substituiu piloto real");
                    var textura = painel.GetComponentInChildren<RawImage>().texture as RenderTexture;
                    Exigir(textura != null && textura.IsCreated(), "câmera da prévia");
                    pasta = Path.GetFullPath("Logs/Visual/molejo/central");
                    Directory.CreateDirectory(pasta);
                    Capturar(textura, Path.Combine(pasta, "previa-garupa-grau.png"));
                    CapturarCentral(hud, 1600, 900, new Rect(0, 0, 1600, 900), "central-pc.png");
                    CapturarCentral(hud, 1792, 828, new Rect(105, 25, 1582, 803), "central-paisagem-area-segura.png");
                    quadroCaptura = quadro + 6;
                    etapa++;
                    return;
                }

                if (etapa == 2 && quadro >= quadroCaptura)
                {
                    Clicar(painel, "Voltar à pausa");
                    Exigir(!painel.gameObject.activeSelf, "central permaneceu aberta");
                    Exigir(!MolejoConfiguracoes.TryPrevia(modelo, true, out _, out _), "prévia permaneceu ativa");
                    quadroCaptura = quadro + 4;
                    etapa++;
                    return;
                }

                if (etapa == 3 && quadro >= quadroCaptura)
                {
                    Exigir(!Resources.FindObjectsOfTypeAll<MotoController>().Any(m => m.name == "Moto da prévia MOLEJO"),
                        "moto de vitrine não foi destruída");
                    Exigir(!Resources.FindObjectsOfTypeAll<Rider>().Any(r => r.name == "Garupa da prévia MOLEJO"),
                        "garupa de vitrine não foi destruída");
                    Debug.Log("[MOLEJO] Central passou em abertura pela pausa, efeito dos 29 controles no solver, edição ao vivo, persistência, restauração, prévia da garupa e liberação da vitrine.");
                    Finalizar(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Finalizar(1);
            }
        }

        static void ExercitarConfiguracao()
        {
            string chave = "kx.molejo.v1." + modelo + ".garupa";
            bool tinha = PlayerPrefs.HasKey(chave);
            string anterior = PlayerPrefs.GetString(chave, "");
            try
            {
                var piloto = MolejoConfiguracoes.Obter(modelo, false);
                var garupaAntes = MolejoConfiguracoes.Obter(modelo, true);
                Clicar(painel, "Garupa");
                Clicar(painel, "Esta moto");
                Clicar(painel, "Ultra Solto");
                Exigir(MolejoConfiguracoes.Obter(modelo, true).Predefinicao == PredefinicaoMolejo.UltraSolto, "preset da garupa");
                Slider slider = EncontrarControle("Intensidade geral");
                slider.value = slider.maxValue;
                Exigir(MolejoConfiguracoes.Obter(modelo, true).Intensidade == slider.maxValue, "limite de intensidade");
                float intensidadeEditada = Mathf.Abs(garupaAntes.Intensidade - 1.12f) < .001f ? 1.17f : 1.12f;
                slider.value = intensidadeEditada;
                VerificarExtremo("Inércia", "Inércia lateral", ItemMolejo.InerciaLateral);
                VerificarExtremo("Corpo", "Joelhos", ItemMolejo.Joelhos);
                VerificarExtremo("Manobras", "Zerinho", ItemMolejo.Zerinho);
                VerificarExtremo("Reações", "Absorção de impacto", ItemMolejo.Impactos);
                var atual = MolejoConfiguracoes.Obter(modelo, true);
                Exigir(atual.Predefinicao == PredefinicaoMolejo.Personalizado && Mathf.Abs(atual.Intensidade - intensidadeEditada) < .001f,
                    "slider em tempo real");
                Exigir(MolejoConfiguracoes.Obter(modelo, false).Intensidade == piloto.Intensidade, "garupa alterou piloto");
                Clicar(painel, "Salvar perfil");
                Exigir(PlayerPrefs.GetString(chave, "") != anterior && PlayerPrefs.HasKey(chave), "gravação por moto e ocupante");
                Clicar(painel, "Restaurar padrão");
                Exigir(MolejoConfiguracoes.Obter(modelo, true).Predefinicao == PerfilMolejo.Padrao, "restauração");
                Clicar(painel, "Desfazer");
                Exigir(MolejoConfiguracoes.Obter(modelo, true).Predefinicao == PredefinicaoMolejo.Personalizado, "desfazer");
                Clicar(painel, "Usar global");
                Exigir(MolejoConfiguracoes.Obter(modelo, true).Predefinicao == MolejoConfiguracoes.Obter(-1, true).Predefinicao,
                    "herança de configuração global");
            }
            finally
            {
                if (tinha) PlayerPrefs.SetString(chave, anterior);
                else PlayerPrefs.DeleteKey(chave);
                PlayerPrefs.Save();
            }
        }

        static Slider EncontrarControle(string nome) => painel.GetComponentsInChildren<Slider>().First(s => s.name == "Ajuste " + nome);

        static void VerificarExtremo(string aba, string nome, ItemMolejo item)
        {
            Clicar(painel, aba);
            var slider = EncontrarControle(nome);
            slider.value = slider.maxValue;
            Exigir(Mathf.Abs(MolejoConfiguracoes.Obter(modelo, true).Get(item) - slider.maxValue) < .001f, "limite de " + nome);
            slider.value = slider.minValue;
            Exigir(Mathf.Abs(MolejoConfiguracoes.Obter(modelo, true).Get(item) - slider.minValue) < .001f, "mínimo de " + nome);
        }

        static Transform OssoPrevia(string osso)
        {
            var garupa = GameObject.Find("Garupa da prévia MOLEJO")?.GetComponent<Rider>();
            Exigir(garupa != null && garupa.IsPillion, "garupa própria na vitrine");
            return (Transform)typeof(Rider).GetField(osso, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(garupa);
        }

        static void ValidarPacote()
        {
            foreach (PredefinicaoMolejo id in Enum.GetValues(typeof(PredefinicaoMolejo)))
            {
                var perfil = PerfilMolejo.ObterPredefinido(id);
                var pacote = new byte[PerfilMolejo.BytesRede + 4];
                perfil.Escrever(pacote, 4);
                Exigir(PerfilMolejo.Ler(pacote, 4, PerfilMolejo.BytesRede, out var copia, out int lidos), "pacote íntegro");
                Exigir(copia.Predefinicao == id && lidos == PerfilMolejo.BytesRede, "identidade do perfil");
                Exigir(!PerfilMolejo.Ler(pacote, 4, PerfilMolejo.BytesRede - 1, out _, out _), "pacote truncado");
                for (int i = 0; i < PerfilMolejo.QuantidadeControles; i++)
                    Exigir(Mathf.Abs(perfil.Get((ItemMolejo)i) - copia.Get((ItemMolejo)i)) <= .006f, "precisão da quantização");
            }
        }

        static void ValidarControlesNoSolver()
        {
            for (int i = 0; i < PerfilMolejo.QuantidadeControles; i++)
            {
                var item = (ItemMolejo)i;
                var faixa = PerfilMolejo.Faixa(item);
                var min = PerfilMolejo.ObterPredefinido(PerfilMolejo.Padrao);
                var max = min;
                min.Set(item, faixa.Minimo);
                max.Set(item, faixa.Maximo);
                var a = new MolejoCorporal();
                var b = new MolejoCorporal();
                float diferenca = 0f;
                for (int j = 0; j < 160; j++)
                {
                    float t = j * .01f;
                    var sinais = new MolejoCorporal.Entrada
                    {
                        acel = new Vector3(2.5f * Mathf.Sin(t * 8f), 1.4f * Mathf.Cos(t * 7f), 3f * Mathf.Sin(t * 5f)),
                        giro = new Vector3(1f, 3f, 4f) * Mathf.Sin(t * 4f),
                        acelAngular = new Vector3(1f, 4f, 2f) * Mathf.Cos(t * 3f),
                        grau = .45f, quebrao = .38f * Mathf.Sin(t * 6f), zerinho = .45f,
                        freio = .8f, acelerador = .7f, impacto = .35f * Mathf.Max(0f, Mathf.Sin(t * 12f)),
                        secundario = .5f * Mathf.Sin(t * 3f), vibracao = .35f * Mathf.Sin(t * 30f)
                    };
                    a.Passo(sinais, min, 1f, false, .01f);
                    b.Passo(sinais, max, 1f, false, .01f);
                    diferenca = Mathf.Max(diferenca, (a.Quadril(1f) - b.Quadril(1f)).magnitude * 100f);
                    for (int r = 0; r <= (int)MolejoCorporal.Regiao.Tornozelo; r++)
                    {
                        var regiao = (MolejoCorporal.Regiao)r;
                        diferenca = Mathf.Max(diferenca, (a.Angulo(regiao, 1f) - b.Angulo(regiao, 1f)).magnitude);
                    }
                }
                Exigir(float.IsFinite(diferenca) && diferenca >= .012f, "sem resposta mensurável no solver: " + faixa.Rotulo);
            }
        }

        static void CapturarCentral(Hud hud, int largura, int altura, Rect areaSegura, string nome)
        {
            Canvas canvas = hud.GetComponent<Canvas>();
            var modo = canvas.renderMode;
            var cameraAnterior = canvas.worldCamera;
            float distanciaAnterior = canvas.planeDistance;
            var telaAnterior = Hud.TesteTela;
            var areaAnterior = Hud.TesteAreaSegura;
            var textura = new RenderTexture(largura, altura, 24, RenderTextureFormat.ARGB32);
            var camera = new GameObject("Câmera de verificação da Central MOLEJO").AddComponent<Camera>();
            camera.enabled = false;
            camera.targetTexture = textura;
            camera.transform.position = new Vector3(0f, -5000f, 0f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 1 << 5;
            camera.farClipPlane = 10f;
            camera.allowHDR = false;
            var dados = camera.GetUniversalAdditionalCameraData();
            dados.renderPostProcessing = false;
            dados.renderShadows = false;
            var elementos = hud.GetComponentsInChildren<Transform>(true);
            var camadas = new int[elementos.Length];
            try
            {
                for (int i = 0; i < elementos.Length; i++)
                {
                    camadas[i] = elementos[i].gameObject.layer;
                    elementos[i].gameObject.layer = 5;
                }
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Hud.TesteTela = new Vector2Int(largura, altura);
                Hud.TesteAreaSegura = areaSegura;
                Canvas.ForceUpdateCanvases();
                typeof(Hud).GetMethod("UpdateHudSafeArea", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, new object[] { true });
                typeof(Hud).GetMethod("AjustarCentralMolejo", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = textura });
                Capturar(textura, Path.Combine(pasta, nome));
                var cantos = new Vector3[4];
                ((RectTransform)painel.Find("Conteúdo")).GetWorldCorners(cantos);
                foreach (var canto in cantos)
                {
                    Vector2 p = RectTransformUtility.WorldToScreenPoint(camera, canto);
                    Exigir(areaSegura.Contains(p), "painel fora da área segura em " + nome);
                }
            }
            finally
            {
                Hud.TesteTela = telaAnterior;
                Hud.TesteAreaSegura = areaAnterior;
                canvas.renderMode = modo;
                canvas.worldCamera = cameraAnterior;
                canvas.planeDistance = distanciaAnterior;
                for (int i = 0; i < elementos.Length; i++) elementos[i].gameObject.layer = camadas[i];
                camera.targetTexture = null;
                UnityEngine.Object.Destroy(camera.gameObject);
                textura.Release();
                UnityEngine.Object.Destroy(textura);
            }
        }

        static void Capturar(RenderTexture textura, string caminho)
        {
            RenderTexture anterior = RenderTexture.active;
            Texture2D png = new Texture2D(textura.width, textura.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = textura;
                png.ReadPixels(new Rect(0, 0, textura.width, textura.height), 0, 0);
                png.Apply();
                File.WriteAllBytes(caminho, png.EncodeToPNG());
                Color fundo = png.GetPixel(0, 0);
                int amostras = 0;
                const int grade = 20;
                for (int y = 1; y < grade; y++)
                    for (int x = 1; x < grade; x++)
                    {
                        Color p = png.GetPixel(x * textura.width / grade, y * textura.height / grade);
                        if (Mathf.Abs(p.r - fundo.r) + Mathf.Abs(p.g - fundo.g) + Mathf.Abs(p.b - fundo.b) > .12f)
                            amostras++;
                    }
                Exigir(amostras >= 16, Path.GetFileName(caminho) + " renderizou apenas o fundo");
            }
            finally
            {
                RenderTexture.active = anterior;
                UnityEngine.Object.Destroy(png);
            }
        }

        static void Clicar(Transform raiz, string rotulo)
        {
            var botao = raiz.GetComponentsInChildren<Button>().FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == rotulo);
            Exigir(botao != null && botao.interactable, "botão " + rotulo);
            botao.onClick.Invoke();
        }

        static void Exigir(bool condicao, string contexto)
        {
            if (!condicao) throw new InvalidOperationException("Central MOLEJO · " + contexto);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Avancar;
            SessionState.SetBool(Ativo, false);
            SessionState.SetInt(Resultado, codigo);
            EditorApplication.ExitPlaymode();
            EditorApplication.delayCall += Sair;
        }

        static void Sair()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int codigo = SessionState.GetInt(Resultado, -1);
            if (codigo < 0) return;
            SessionState.EraseInt(Resultado);
            EditorApplication.Exit(codigo);
        }
    }
}
