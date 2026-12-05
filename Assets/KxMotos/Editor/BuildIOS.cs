using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Build para iPhone. Usado pelo GitHub Actions (.github/workflows/ios.yml) e pelo menu
    /// KxMotos > iPhone. Ajusta as opções do iOS (identificador, tela deitada, IL2CPP) e
    /// gera o projeto do Xcode, que o Mac da nuvem transforma em .ipa.
    /// </summary>
    public static class BuildIOS
    {
        public const string BundleId = "com.kx.kxmotos";

        [MenuItem("KxMotos/iPhone/Aplicar opções do iOS")]
        public static void ApplySettings()
        {
            var ios = NamedBuildTarget.iOS;
            PlayerSettings.companyName = "kx";
            PlayerSettings.productName = "KxMotos";
            PlayerSettings.SetApplicationIdentifier(ios, BundleId);
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1")
                PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(ios, 1);   // ARM64
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;   // quem assina é o Sideloadly (Apple ID grátis)
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.hideHomeButton = true;
            // jogo deitado (as duas posições), nunca em pé
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.SetManagedStrippingLevel(ios, ManagedStrippingLevel.Minimal);
            Debug.Log("[KxMotos] Opções do iOS aplicadas (" + BundleId + ").");
        }

        [MenuItem("KxMotos/iPhone/Gerar projeto do Xcode (pasta build/iOS)")]
        public static void BuildMenu() => Build();

        /// <summary>Chamado pelo GameCI: -executeMethod KxMotos.EditorTools.BuildIOS.Build</summary>
        public static void Build()
        {
            ApplySettings();
            string path = Arg("-customBuildPath") ?? "build/iOS/iOS";
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[KxMotos] Build iOS: {s.result}, {s.totalErrors} erro(s), {s.totalSize / (1024 * 1024)} MB em {path}");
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
