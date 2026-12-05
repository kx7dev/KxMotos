using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Build para Windows (PC). Usado pelo GitHub Actions (.github/workflows/windows.yml) e pelo
    /// menu KxMotos > Windows. Gera KxMotos.exe + a pasta de dados em build/StandaloneWindows64.
    /// Espelha o BuildIOS.cs, mas com as opções do Standalone Windows (nada de iOS aqui).
    /// </summary>
    public static class BuildWindows
    {
        [MenuItem("KxMotos/Windows/Aplicar opções do PC")]
        public static void ApplySettings()
        {
            var win = NamedBuildTarget.Standalone;
            PlayerSettings.companyName = "kx";
            PlayerSettings.productName = "KxMotos";
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1")
                PlayerSettings.bundleVersion = "1.0";
            // Mono: compila o PC num runner Linux do GitHub de graça.
            // (IL2CPP de Windows exigiria uma máquina Windows pra compilar o C++.)
            PlayerSettings.SetScriptingBackend(win, ScriptingImplementation.Mono2x);
            PlayerSettings.SetManagedStrippingLevel(win, ManagedStrippingLevel.Minimal);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            Debug.Log("[KxMotos] Opções do PC (Windows) aplicadas.");
        }

        [MenuItem("KxMotos/Windows/Gerar o jogo de PC (pasta build/StandaloneWindows64)")]
        public static void BuildMenu() => Build();

        /// <summary>Chamado pelo GameCI: -executeMethod KxMotos.EditorTools.BuildWindows.Build</summary>
        public static void Build()
        {
            ApplySettings();
            KxMateriaisBase.Ensure(true);   // garante os materiais/shaders base no build (o jogo monta tudo em código)
            string path = Arg("-customBuildPath");
            if (string.IsNullOrEmpty(path)) path = "build/StandaloneWindows64/KxMotos";
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) path += ".exe";
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[KxMotos] Build Windows: {s.result}, {s.totalErrors} erro(s), {s.totalSize / (1024 * 1024)} MB em {path}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
