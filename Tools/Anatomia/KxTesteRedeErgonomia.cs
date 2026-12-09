#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using KxMotos;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
#endif

public sealed class KxTesteRedeErgonomia : MonoBehaviour
{
    const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
    static bool ativo => Array.IndexOf(Environment.GetCommandLineArgs(), "-kxRedeErgonomia") >= 0;
    bool host;
    string pasta;
    float prazo;

    static string Arg(string nome)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, nome);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Preparar()
    {
        if (ativo) KxGame.ModoCidade = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Criar()
    {
        if (ativo) new GameObject("Teste local de ergonomia").AddComponent<KxTesteRedeErgonomia>();
    }

#if UNITY_EDITOR
    public static void EditorBatch()
    {
        if (!Application.isBatchMode || !ativo) throw new InvalidOperationException("Use batchmode e -kxRedeErgonomia.");
        PlayerSettings.companyName = "KxMotos QA local";
        PlayerSettings.productName = Array.IndexOf(Environment.GetCommandLineArgs(), "-kxHostErgonomia") >= 0
            ? "Rede ergonomia Host" : "Rede ergonomia Cliente";
        KxGame.ModoCidade = false;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    public static void Build()
    {
        PlayerSettings.companyName = "KxMotos QA local";
        PlayerSettings.productName = "Rede ergonomia";
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.runInBackground = true;
        const string caminhoCena = "Assets/KxMotos/AnatomiaRedeQA.unity";
        var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(cena, caminhoCena);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { caminhoCena },
            locationPathName = Arg("-kxBuildRede"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
#endif

    IEnumerator Start()
    {
        host = Array.IndexOf(Environment.GetCommandLineArgs(), "-kxHostErgonomia") >= 0;
        pasta = Arg("-kxSaidaRede");
        Directory.CreateDirectory(pasta);
        prazo = Time.realtimeSinceStartup + 70f;
        IEnumerator teste = Rodar();
        while (true)
        {
            object aguarde;
            try
            {
                if (!teste.MoveNext()) break;
                aguarde = teste.Current;
                if (Time.realtimeSinceStartup > prazo) throw new TimeoutException("Tempo limite para o outro processo.");
            }
            catch (Exception e)
            {
                File.WriteAllText(Arquivo(host), "FALHA " + e);
                Debug.LogException(e);
                Sair(1);
                yield break;
            }
            yield return aguarde;
        }
        Sair(0);
    }

    static void Sair(int codigo)
    {
#if UNITY_EDITOR
        EditorApplication.Exit(codigo);
#else
        Application.Quit(codigo);
#endif
    }

    string Arquivo(bool dono) => Path.Combine(pasta, dono ? "host.txt" : "cliente.txt");

    IEnumerator Rodar()
    {
        while (KxGame.Instance == null || KxGame.Instance.LocalMoto == null) yield return null;
        var game = KxGame.Instance;
        typeof(KxGame).GetMethod("MontarMoto", Privado).Invoke(game, new object[] { host ? 8 : 4 });
        yield return null;
        var moto = game.LocalMoto;
        moto.enabled = false;
        moto.input.enabled = false;
        moto.GetComponent<Rigidbody>().isKinematic = true;
        moto.ResetTo(new Vector3(host ? 0f : 2f, .04f, 0f), Quaternion.identity);
        moto.SetParked(false);
        var online = KxOnline.Instance;
        Exigir(online.TesteIniciarLocal(host, ushort.Parse(Arg("-kxPortaRede"))), "Transporte local");
        if (host)
        {
            EstadoHost(moto);
            while (!TemGarupa(moto)) yield return null;
            var oficina = moto.GetComponent<MotoMontagem>();
            oficina.Instalar(oficina.Encontrar(MotoSlot.Escape), "nenhuma");
            Exigir(TemGarupa(moto), "Garupa remota na Ducati do host");
            File.WriteAllText(Arquivo(true), "OK host: garupa remota vinculada à Ducati. Escape removido durante a sessão.");
            while (!File.Exists(Arquivo(false))) yield return null;
            Exigir(File.ReadAllText(Arquivo(false)).StartsWith("OK", StringComparison.Ordinal), "Confirmação do cliente");
        }
        else
        {
            MotoController ducati;
            while ((ducati = online.TesteRemotos().Find(m => m.GetComponent<MotoMontagem>()?.Tipo == 8)) == null) yield return null;
            typeof(KxOnline).GetField("localPillionOf", Privado).SetValue(online, 0ul);
            Rider.Instance.SetPillion(ducati);
            var oficina = ducati.GetComponent<MotoMontagem>();
            while (oficina.Encontrar(MotoSlot.Escape).exibida != "nenhuma") yield return null;
            Exigir(Rider.Instance.IsPillion && Rider.Instance.pillionHost == ducati, "Ocupação da garupa no cliente");
            Exigir(Mathf.Abs(ducati.Wheelie - 48f) < 1f && Mathf.Abs(ducati.Lean + 24f) < 1f, "Grau e quebrão replicados");
            Exigir(Mathf.Abs(ducati.FrontBrake - .65f) < .01f && Mathf.Abs(ducati.Clutch - .40f) < .01f
                && Mathf.Abs(ducati.Throttle - .50f) < .01f && Mathf.Abs(ducati.RearBrakeLever - .30f) < .01f,
                "Freios, embreagem e acelerador replicados");
            Exigir(Quaternion.Angle(ducati.steerPivot.localRotation,
                Quaternion.AngleAxis(17f, ducati.steerAxis)) < 1f, "Esterço do guidão replicado");
            File.WriteAllText(Arquivo(false), "OK cliente: índice 8, ocupação, comandos, esterço, grau, quebrão e variante de escape.");
            yield return new WaitForSecondsRealtime(.7f);
        }
    }

    static bool TemGarupa(MotoController moto)
    {
        foreach (var rider in FindObjectsByType<Rider>(FindObjectsSortMode.None))
            if (rider.remote && rider.IsPillion && rider.pillionHost == moto) return true;
        return false;
    }

    static void EstadoHost(MotoController moto)
    {
        void Set(string nome, float valor) => typeof(MotoController).GetField(nome, Privado).SetValue(moto, valor);
        Set("wheelie", 48f);
        Set("lean", -24f);
        Set("brake", .65f);
        Set("rearBrake", .30f);
        Set("clutch", .40f);
        Set("throttle", .50f);
        Set("forwardSpeed", 13f);
        Set("visSteer", 17f);
    }

    static void Exigir(bool ok, string nome)
    {
        if (!ok) throw new InvalidOperationException(nome);
        Debug.Log("[Ergonomia rede] " + nome);
    }
}
#endif
