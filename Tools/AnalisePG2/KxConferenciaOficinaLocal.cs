#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using KxMotos;

/// <summary>Somente numa cópia isolada. Preferências separadas, cenários de conferência e capturas do renderer.</summary>
[DefaultExecutionOrder(900)]
public class KxConferenciaOficinaLocal : MonoBehaviour
{
    const string Flag = "kx_qa_oficina_posto";
    const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Get(object o, string n) => o.GetType().GetField(n, B).GetValue(o);
    static void Set(object o, string n, object v) => o.GetType().GetField(n, B).SetValue(o, v);
    static object Call(object o, string n, params object[] args) => o.GetType().GetMethod(n, B).Invoke(o, args);
    public static void Batch()
    {
        PlayerSettings.companyName = "kx-validacao-local"; PlayerSettings.productName = "KxMotos-Oficina-Posto";
        SessionState.SetBool(Flag+"_mapa",Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteMapa")>=0);
        SessionState.SetBool(Flag+"_remap",Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteRemap")>=0);
        SessionState.SetBool(Flag+"_inventario",Array.IndexOf(Environment.GetCommandLineArgs(),"-catalogarPecas")>=0);
        KxGame.ModoCidade = false; KxGame.MotoEscolhida = 0; SessionState.SetBool(Flag, true);
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Modo()
    {
        if(SessionState.GetBool(Flag,false)&&SessionState.GetBool(Flag+"_mapa",false)){KxGame.ModoCidade=true;KxMapas.Escolhido=KxMapas.ProjetoGrau2;}
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (SessionState.GetBool(Flag, false) && FindAnyObjectByType<KxConferenciaOficinaLocal>() == null)
            new GameObject("QA oficina e posto").AddComponent<KxConferenciaOficinaLocal>();
    }
    MotoController m; Hud hud; Camera cam; int erros; string pasta;
    readonly StringBuilder log = new StringBuilder("Conferência automatizada dos modelos e interfaces. Não é pilotagem manual.\n");
    void Exigir(bool ok, string s) { log.AppendLine((ok ? "OK " : "FALHOU ") + s); if (!ok) erros++; }
    IEnumerator Start()
    {
        pasta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "oficina_visual")); Directory.CreateDirectory(pasta);
        yield return null;
        while (KxGame.Instance == null || KxGame.Instance.LocalMoto == null) yield return null;
        yield return new WaitForSeconds(2f);
        IEnumerator roteiro = SessionState.GetBool(Flag+"_inventario",false)?RoteiroInventario():SessionState.GetBool(Flag+"_mapa",false) ? RoteiroMapa() : SessionState.GetBool(Flag+"_remap",false) ? RoteiroRemap() : Roteiro();
        while (true)
        {
            object espera = null; bool continua;
            try { continua = roteiro.MoveNext(); if (continua) espera = roteiro.Current; }
            catch (Exception e) { Debug.LogException(e); log.AppendLine(e.ToString()); erros++; break; }
            if (!continua) break; yield return espera;
        }
        log.AppendLine("Falhas: " + erros); File.WriteAllText(Path.Combine(pasta, SessionState.GetBool(Flag+"_mapa",false)?"relatorio_mapa.txt":SessionState.GetBool(Flag+"_remap",false)?"relatorio_remap_fino.txt":"relatorio.txt"), log.ToString());
        SessionState.EraseBool(Flag); EditorApplication.Exit(erros == 0 ? 0 : 1);
    }
    void Preparar()
    {
        m = KxGame.Instance.LocalMoto; m.enabled = false; m.input.enabled = false;
        var rb = m.GetComponent<Rigidbody>(); rb.isKinematic = true;
        m.ResetTo(new Vector3(0f, 0.1f, 0f), Quaternion.identity);
        hud = FindAnyObjectByType<Hud>(); cam = Camera.main;
        var chase = cam.GetComponent<ChaseCamera>(); if (chase != null) chase.enabled = false;
        cam.transform.SetPositionAndRotation(new Vector3(3f, 1.5f, 3f), Quaternion.LookRotation(new Vector3(-3f, -0.6f, -3f)));
    }
    IEnumerator RoteiroInventario()
    {
        for(int kind=0;kind<6;kind++)
        {
            Call(KxGame.Instance,"MontarMoto",kind);yield return null;Preparar();
            var lista=new StringBuilder();
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!(r is MeshRenderer||r is SkinnedMeshRenderer)||r.GetComponentInParent<Rider>()!=null||r.GetComponentInParent<ExhaustFx>()!=null)continue;
                string path=r.name;var t=r.transform.parent;while(t!=null&&t!=m.leanPivot){path=t.name+"/"+path;t=t.parent;}
                var b=r.bounds;var p=m.leanPivot.InverseTransformPoint(b.center);
                lista.Append(path+" | centro="+p.ToString("F4")+" tamanho="+b.size.ToString("F4")+" | ");foreach(var mat in r.sharedMaterials)lista.Append(mat!=null?mat.name+";":"nulo;");lista.AppendLine();
            }
            File.WriteAllText(Path.Combine(pasta,"modelo_completo_"+kind+".txt"),lista.ToString());
        }
    }
    IEnumerator RoteiroMapa()
    {
        while(!KxMapas.Pronto)yield return null;
        for(int i=0;i<25;i++)yield return null;
        Preparar();Set(hud,"toastTimer",0f);
        Exigir(KxMapas.Atual==KxMapas.ProjetoGrau2,"Jogo inicializa diretamente no Bairro KX");
        int marcas=0;foreach(var l in Locais.Todos)if(l.noMapa)marcas++;
        Exigir(marcas==2,"Mapa do jogo usa somente oficina e posto");
        m.ResetTo(new Vector3(107.2f,13.1f,390f),Quaternion.Euler(0f,272f,0f));
        cam.transform.SetPositionAndRotation(new Vector3(123f,15.3f,382f),Quaternion.LookRotation(new Vector3(-24f,-.3f,0f)));
        for(int i=0;i<8;i++)yield return null;Capturar("indicativos_oficina",1920,1080);
        m.ResetTo(new Vector3(-113.9f,-2.5f,446.8f),Quaternion.Euler(0f,117f,0f));
        cam.transform.SetPositionAndRotation(new Vector3(-108f,1.2f,438f),Quaternion.LookRotation(new Vector3(-8f,-1f,12f)));
        for(int i=0;i<8;i++)yield return null;Capturar("indicativos_posto",1920,1080);
        Call(hud,"OpenBigMap");for(int i=0;i<8;i++)yield return null;
        Exigir(Get(hud,"bigPanel") is RectTransform painel && painel.gameObject.activeSelf,"Mapa grande abre com os serviços agrupados");Capturar("mapa_servicos",1920,1080);
    }
    IEnumerator RoteiroRemap()
    {
        Preparar();
        for(int estado=0;estado<3;estado++)
        {
            if(estado==2){Call(hud,"CloseLocalPanel");Call(KxGame.Instance,"MontarMoto",2);yield return null;Preparar();}
            m.mods.turbo=(byte)(estado==0?0:1);m.mods.athlon=estado>0;
            var local=new Locais.Local{tipo=Locais.Tipo.Remap,nome="KX Tune",centro=m.transform.position,porta=m.transform.position,dentro=m.transform.position};
            Call(hud,"OpenLocalPanel",local);Set(hud,"remapFino",true);Call(hud,"RefreshLocalPanel");
            for(int i=0;i<5;i++)yield return null;
            var painel=(RectTransform)Get(hud,"localContent");
            foreach(var t in painel.GetComponentsInChildren<RectTransform>())
            {
                bool turbo=t.name=="PRESSÃO DO TURBO",athlon=t.name=="2-STEP · MÓDULO ATHLON";
                if(!turbo&&!athlon)continue;
                var botoes=t.GetComponentsInChildren<Button>();bool ativo=turbo?estado>0:estado==1;
                Exigir(botoes.Length==2&&botoes[0].interactable==ativo&&botoes[1].interactable==ativo,(turbo?"Pressão":"2-step")+" disponível conforme kit/transmissão, cenário "+estado);
            }
            Capturar(estado==0?"remap_fino":estado==1?"remap_fino_preparada":"remap_fino_pcx",1920,1080);
        }
    }
    IEnumerator Roteiro()
    {
        Preparar();
        for (int kind = 0; kind < 6; kind++)
        {
            if (kind != KxGame.MotoAtual) { Call(KxGame.Instance, "MontarMoto", kind); yield return null; Preparar(); }
            for (int i = 0; i < 8; i++) yield return null;
            var c = m.GetComponent<MotoPersonalizacao>();
            log.AppendLine("\n" + KxGame.MotoNomes[kind] + " pecas=" + c.Pecas.Count + " escape=" + c.Escapes + " placa=" + c.SuportesPlaca);
            var lista = new StringBuilder();
            foreach (var p in c.Pecas) lista.AppendLine(p.nome + " | " + p.id + " | " + p.renderer.name + " | " + p.renderer.bounds + " | removivel=" + p.podeRetirar);
            File.WriteAllText(Path.Combine(pasta, "pecas_" + kind + ".txt"), lista.ToString());
            Exigir(c.Pecas.Count > 5, "Catálogo real da moto " + kind);
            Exigir(c.Escapes > 0, "Escape separável identificado " + kind);
            if(kind==1){cam.transform.SetPositionAndRotation(new Vector3(1.1f,.9f,-1.8f),Quaternion.LookRotation(new Vector3(-1.1f,-.45f,1.3f)));yield return null;Capturar("cg_escape_montado",1280,720);}
            c.MontarGrupo(true, false); if(kind==1){yield return null;yield return null;Capturar("cg_sem_escape",1280,720);} Exigir(m.exhaust == null || !m.exhaust.gameObject.activeSelf, "Escape retirado não emite chama flutuante " + kind);
            c.MontarGrupo(true, true); Exigir(m.exhaust.gameObject.activeSelf, "Escape reinstalado reativa efeito " + kind);
            var peca = c.Pecas.Find(p => !p.escape && !p.placa);
            var mat = peca.renderer.sharedMaterials[peca.material];
            Color original = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            c.Pintar(peca, Color.red, 0); var bloco = new MaterialPropertyBlock(); peca.renderer.GetPropertyBlock(bloco, peca.material);
            Exigir(bloco.GetColor("_BaseColor") == Color.red, "Cor individual aplicada " + kind);
            Exigir(!mat.HasProperty("_BaseColor") || mat.GetColor("_BaseColor") == original, "Pintura não altera material compartilhado " + kind);
            string id = peca.id; c.GravarAgora();
            Call(KxGame.Instance, "MontarMoto", kind); yield return null; Preparar(); c = m.GetComponent<MotoPersonalizacao>();
            var relida = c.Pecas.Find(p => p.id == id);
            Exigir(relida != null && c.Estado(relida).pintada && c.Estado(relida).cor == Color.red, "Pintura persiste na remontagem " + kind);
            c.RestaurarTudo(); c.GravarAgora();
            if(kind==2)
            {
                m.Rabeta.AcumularContato(80f);Call(m.Rabeta,"AtualizarMalhas");c.Configurar(m,kind);m.Rabeta.Restaurar();
                bool slots=true;foreach(var item in c.Pecas)if(item.material>=item.renderer.sharedMaterials.Length)slots=false;
                Exigir(slots,"Reparar rabeta não deixa slots temporários no catálogo");
                c.MontarGrupo(false,false);
                var pontos=(System.Collections.Generic.List<Vector3>)Get(m.Rabeta,"apoio");var donos=(System.Collections.Generic.List<Renderer>)Get(m.Rabeta,"donosApoio");bool valido=false;
                for(int n=0;n<pontos.Count;n++)if((pontos[n]-m.Rabeta.PontoApoio).sqrMagnitude<.000001f&&donos[n].enabled)valido=true;
                Exigir(valido,"Apoio ignora suporte de placa retirado");c.MontarGrupo(false,true);
            }
        }
        Call(KxGame.Instance, "MontarMoto", 0); yield return null; Preparar();
        var oficina = new Locais.Local { tipo = Locais.Tipo.Oficina, nome = "Oficina de Motos KX", centro = m.transform.position, porta = m.transform.position, dentro = m.transform.position };
        Call(hud, "OpenLocalPanel", oficina); for (int i = 0; i < 10; i++) yield return null;
        Capturar("oficina_mecanica", 1920, 1080);
        Set(hud, "oficinaAba", 1); Call(hud, "RefreshLocalPanel"); for (int i = 0; i < 10; i++) yield return null;
        Capturar("oficina_pecas", 1920, 1080); Capturar("oficina_pecas_celular", 2340, 1080);
        var remap = new Locais.Local { tipo = Locais.Tipo.Remap, nome = "KX Tune", centro = m.transform.position, porta = m.transform.position, dentro = m.transform.position };
        Call(hud, "OpenLocalPanel", remap); for (int i = 0; i < 5; i++) yield return null;
        var a = ((RemapAjuste)Get(hud, "remapAj")).Copia(); a.mapaTorque[7] = 10; Set(hud, "remapAj", a);
        var antes = m.ajusteRemap.Copia();
        Call(hud, "GravarRemap"); m.transform.position += Vector3.right * 30f; Call(hud, "UpdateRemap");
        Exigir(!(bool)Get(hud, "remapGravando") && antes.Igual(m.ajusteRemap), "Mover moto cancela remap sem aplicar rascunho");
        m.transform.position = remap.centro; Call(hud, "OpenLocalPanel", remap);
        a = ((RemapAjuste)Get(hud, "remapAj")).Copia(); a.mapaTorque[7] = 10; Set(hud, "remapAj", a);
        Call(hud, "RefreshLocalPanel"); for (int i = 0; i < 5; i++) yield return null;
        Capturar("remap", 1920, 1080); Capturar("remap_celular", 2340, 1080);
        Set(hud, "remapFino", true); Call(hud, "RefreshLocalPanel"); yield return null; Capturar("remap_fino", 1920, 1080);
        Call(hud, "GravarRemap"); Set(hud, "remapT", 1.1f); Call(hud, "UpdateRemap");
        Exigir(m.ajusteRemap.mapaTorque != null && m.ajusteRemap.mapaTorque[7] == 10, "Gravação concluída instala mapa no controlador");
        Call(hud, "CloseLocalPanel");
        Locais.Todos.Clear(); LocaisMapa.Montar(KxMapas.ProjetoGrau2); var bomba = Locais.Todos.Find(l => l.tipo == Locais.Tipo.Posto);
        m.ResetTo(bomba.centro, Quaternion.identity); m.Tanque.Consumir(m.Tanque.capacidade * 1800f, 1f);
        Call(hud, "OpenLocalPanel", bomba); Exigir(m.ComecarAbastecimento(bomba, 5f) == null, "Posto inicia abastecimento da moto real");
        for (int i = 0; i < 20; i++) yield return null;
        Capturar("posto", 1920, 1080); Capturar("posto_celular", 2340, 1080);
        float litros = m.Tanque.litros; Call(hud, "CloseLocalPanel");
        Exigir(!m.Abastecendo && m.Tanque.litros == litros, "Fechar posto conserva volume parcial");
        // Conferência do galpão e posto no mapa importado real, sem substituir sua geometria.
        foreach(var raiz in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            bool manter=raiz==m.gameObject||raiz.GetComponent<KxGame>()!=null||raiz.GetComponent<Camera>()!=null||raiz.GetComponent<Light>()!=null
                ||raiz.GetComponent<Canvas>()!=null||raiz.GetComponent<UnityEngine.EventSystems.EventSystem>()!=null||raiz.GetComponent<UnityEngine.Rendering.Volume>()!=null||raiz==gameObject||raiz.name=="LocaisDoMapa"||raiz.GetComponent<KxOnline>()!=null;
            if(!manter)raiz.SetActive(false);
        }
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("KxMapa_ProjetoGrau2",UnityEngine.SceneManagement.LoadSceneMode.Additive);
        for(int i=0;i<30;i++)yield return null;
        m.ResetTo(new Vector3(107.2f,13.1f,390f),Quaternion.Euler(0f,272f,0f));
        cam.transform.SetPositionAndRotation(new Vector3(123f,15.3f,382f),Quaternion.LookRotation(new Vector3(-24f,-.3f,0f)));
        for(int i=0;i<8;i++)yield return null;Capturar("indicativos_oficina",1920,1080);
        m.ResetTo(new Vector3(-113.9f,-2.5f,446.8f),Quaternion.Euler(0f,117f,0f));
        cam.transform.SetPositionAndRotation(new Vector3(-108f,1.2f,438f),Quaternion.LookRotation(new Vector3(-8f,-1f,12f)));
        for(int i=0;i<8;i++)yield return null;Capturar("indicativos_posto",1920,1080);

    }
    void DiagnosticarCG()
    {
        var txt=new StringBuilder("ponteira="+m.exhaust.transform.position+"\n");
        foreach(var f in m.leanPivot.GetComponentsInChildren<MeshFilter>())
        {
            if(!f.name.StartsWith("Rest_")||f.sharedMesh==null||!f.sharedMesh.isReadable)continue;
            var mesh=f.sharedMesh;var v=mesh.vertices;var tri=mesh.triangles;var pai=new int[v.Length];var dict=new System.Collections.Generic.Dictionary<Vector3Int,int>();
            int Raiz(int i){while(pai[i]!=i){pai[i]=pai[pai[i]];i=pai[i];}return i;}
            void Unir(int x,int y){x=Raiz(x);y=Raiz(y);if(x!=y)pai[x]=y;}
            for(int i=0;i<v.Length;i++){pai[i]=i;var k=new Vector3Int(Mathf.RoundToInt(v[i].x*10000),Mathf.RoundToInt(v[i].y*10000),Mathf.RoundToInt(v[i].z*10000));if(dict.TryGetValue(k,out int j))Unir(i,j);else dict.Add(k,i);}
            for(int i=0;i<tri.Length;i+=3){Unir(tri[i],tri[i+1]);Unir(tri[i],tri[i+2]);}
            var bounds=new System.Collections.Generic.Dictionary<int,Bounds>();var dist=new System.Collections.Generic.Dictionary<int,float>();
            foreach(int i in tri){int k=Raiz(i);var w=f.transform.TransformPoint(v[i]);var p=m.leanPivot.InverseTransformPoint(w);if(!bounds.TryGetValue(k,out var b)){b=new Bounds(p,Vector3.zero);dist[k]=999f;}b.Encapsulate(p);bounds[k]=b;dist[k]=Mathf.Min(dist[k],Vector3.Distance(w,m.exhaust.transform.position));}
            foreach(var k in bounds.Keys)if(dist[k]<.4f)txt.AppendLine(f.name+" dist="+dist[k]+" min="+bounds[k].min.ToString("F4")+" max="+bounds[k].max.ToString("F4"));
        }
        File.WriteAllText(Path.Combine(pasta,"cg_ilhas.txt"),txt.ToString());
    }
    void Capturar(string nome, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24); rt.Create();
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.renderMode == RenderMode.ScreenSpaceOverlay)
        { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 0.3f; }
        cam.targetTexture = rt; cam.aspect = (float)w / h; Canvas.ForceUpdateCanvases();
        RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
        RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0f, 0f, w, h), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(pasta, nome + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; rt.Release(); Destroy(rt); Destroy(tex);
    }
}
#endif
