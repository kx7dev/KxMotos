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
            ConfigureMobileGraphics();
            Debug.Log("[KxMotos] Opções do iOS aplicadas (" + BundleId + ").");
        }

        /// <summary>
        /// Qualidade "Mobile" (a que o iPhone usa): visual padrão de celular, sem HDR nem cor de cinema,
        /// sombra com 2 faixas e borda suave leve. O jogo ajusta o resto pelo menu de gráficos.
        /// Também mantém a neblina no build (o Unity tirava porque a cena salva não tem neblina).
        /// </summary>
        [MenuItem("KxMotos/Celular/Aplicar gráficos de celular")]
        public static void ConfigureMobileGraphics()
        {
            KxMateriaisBase.Ensure();

            var mobile = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/Settings/Mobile_RPAsset.asset");
            if (mobile != null)
            {
                var so = new SerializedObject(mobile);
                SetInt(so, "m_SupportsHDR", 0);
                SetInt(so, "m_MSAA", 4);
                SetFloat(so, "m_RenderScale", 1f);
                SetInt(so, "m_MainLightShadowsSupported", 1);
                SetInt(so, "m_MainLightShadowmapResolution", 2048);
                SetFloat(so, "m_ShadowDistance", 80f);
                SetInt(so, "m_ShadowCascadeCount", 2);
                SetFloat(so, "m_Cascade2Split", 0.15f);
                SetInt(so, "m_SoftShadowsSupported", 1);
                SetInt(so, "m_SoftShadowQuality", 1);   // baixa: barata no celular
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 4);
                SetInt(so, "m_ColorGradingMode", 0);    // LDR (padrão de celular)
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mobile);
            }
            else Debug.LogWarning("[KxMotos] Assets/Settings/Mobile_RPAsset.asset não encontrado.");

            var gfx = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (gfx != null)
            {
                var so = new SerializedObject(gfx);
                SetInt(so, "m_FogStripping", 1);      // personalizado: mantém a neblina linear usada pelo jogo
                SetInt(so, "m_FogKeepLinear", 1);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
        }

        static void SetInt(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("[KxMotos] Campo não encontrado: " + name); return; }
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v != 0;
            else p.intValue = v;   // em enum, intValue é o valor real (ex.: MSAA 4 = 4x)
        }

        static void SetFloat(SerializedObject so, string name, float v)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogWarning("[KxMotos] Campo não encontrado: " + name); return; }
            p.floatValue = v;
        }

        [MenuItem("KxMotos/iPhone/Gerar projeto do Xcode (pasta build/iOS)")]
        public static void BuildMenu() => Build();

        /// <summary>Chamado pelo GameCI: -executeMethod KxMotos.EditorTools.BuildIOS.Build</summary>
        public static void Build()
        {
            ApplySettings();
            KxMateriaisBase.Ensure(true);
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
