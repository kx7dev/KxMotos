using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Painel OLED — preparação dos assets e prévia das telas sem abrir o jogo.
    ///  • Preparar: importa o atlas SDF (linear, um canal, mipmaps) e cria Resources/PainelOLED/kx_painel_oled.mat
    ///    (garante o shader e o atlas no build — PC e iOS).
    ///  • Previa: cada tela (malha real, achatada no plano do UV em mm) é desenhada com dados de exemplo em vários
    ///    estados e salva em Logs/Visual/painel_oled/previa/ (10 px por mm).
    /// Lote: -executeMethod KxMotos.EditorTools.KxPainelOLEDPrevia.Lote [-kxTelas 5_0,6_0] [-kxPxMm 10]
    /// </summary>
    public static class KxPainelOLEDPrevia
    {
        public const string Atlas = "Assets/KxMotos/Art/Paineis/OLED/kx_oled_fonte.png";
        public const string Material = "Assets/KxMotos/Resources/PainelOLED/kx_painel_oled.mat";

        [MenuItem("KxMotos/Visual/Painel OLED: preparar assets", priority = 21)]
        public static void Preparar()
        {
            var imp = AssetImporter.GetAtPath(Atlas) as TextureImporter;
            if (imp == null) throw new Exception("atlas não encontrado: " + Atlas);
            bool mudou = false;
            void Set<T>(ref T campo, T v) { if (!EqualityComparer<T>.Default.Equals(campo, v)) { campo = v; mudou = true; } }
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            var tipo = s.textureType; Set(ref tipo, TextureImporterType.SingleChannel); s.textureType = tipo;
            var canal = s.singleChannelComponent; Set(ref canal, TextureImporterSingleChannelComponent.Red); s.singleChannelComponent = canal;
            var srgb = s.sRGBTexture; Set(ref srgb, false); s.sRGBTexture = srgb;
            var mip = s.mipmapEnabled; Set(ref mip, true); s.mipmapEnabled = mip;
            var filtro = s.filterMode; Set(ref filtro, FilterMode.Trilinear); s.filterMode = filtro;
            var aniso = s.aniso; Set(ref aniso, 4); s.aniso = aniso;
            var wrap = s.wrapMode; Set(ref wrap, TextureWrapMode.Clamp); s.wrapMode = wrap;
            imp.SetTextureSettings(s);
            // sem compressão: a distância precisa dos 8 bits (R8 = 2 MB + mipmaps)
            foreach (var plat in new[] { "Standalone", "iPhone", "Android" })
            {
                var ps = imp.GetPlatformTextureSettings(plat);
                if (!ps.overridden || ps.format != TextureImporterFormat.R8 || ps.maxTextureSize != 2048)
                { ps.overridden = true; ps.format = TextureImporterFormat.R8; ps.maxTextureSize = 2048; imp.SetPlatformTextureSettings(ps); mudou = true; }
            }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; mudou = true; }
            if (imp.streamingMipmaps) { imp.streamingMipmaps = false; mudou = true; }   // o shader escolhe o mip sozinho
            if (mudou) imp.SaveAndReimport();

            var sh = Shader.Find("KxMotos/PainelOLED");
            if (sh == null) throw new Exception("shader KxMotos/PainelOLED não compilou");
            var m = AssetDatabase.LoadAssetAtPath<Material>(Material);
            if (m == null) { Directory.CreateDirectory(Path.GetDirectoryName(Material)); m = new Material(sh) { name = "kx_painel_oled" }; AssetDatabase.CreateAsset(m, Material); }
            m.shader = sh;
            m.SetTexture("_KxFonte", AssetDatabase.LoadAssetAtPath<Texture2D>(Atlas));
            // vidro com antirreflexo: suavidade, F0, espalhamento difuso (preto profundo mesmo ao sol), queda de ângulo
            m.SetVector("_KxVidro", new Vector4(.94f, .018f, .0035f, .18f));
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[KxPainelOLED] assets preparados");
        }

        // ------------------------------------------------------------------ prévia
        struct Estado { public string nome; public Vector4[] kx; }

        static Estado[] Estados(float corte, float lenta)
        {
            Vector4[] Base(float vel, float rpm, float marcha, float tLiga = 30f)
            {
                return new[]
                {
                    new Vector4(vel, rpm, corte, marcha), new Vector4(.68f, 89f, 12873f, 57.3f), new Vector4(20f, 41f, 1f, tLiga),
                    new Vector4(0, 0, 0, 0), new Vector4(0, 0, 2, 3), new Vector4(0, 0, 0, 0), new Vector4(24.6f, 213f, 0, 1),
                    new Vector4(38, 41, 0.3f, 0), new Vector4(lenta, 12.8f, rpm, marcha == 0 ? 1 : 0),
                };
            }
            var parado = Base(0, lenta, 0);
            var reta = Base(57, corte * .52f, 3); reta[5] = new Vector4(-4, 0, .45f, 0);
            var corteE = Base(112, corte, 2); corteE[4] = new Vector4(0, 1, 3, 2); corteE[6].z = 1;
            var partida = Base(0, lenta, 0, 1.25f);
            var abertura = Base(0, 0, 0, .45f);
            var alerta = Base(31, corte * .62f, 2); alerta[3] = new Vector4(1, 0, 1, 1); alerta[4] = new Vector4(.7f, 0, 0, 5);
            alerta[1] = new Vector4(.08f, 118f, 12873f, 57.3f); alerta[5] = new Vector4(41, 32, .8f, 0);
            var frio = Base(23, corte * .4f, 1); frio[1].y = 31f; frio[4].z = 1; frio[3] = new Vector4(0, 1, 0, 0);
            return new[]
            {
                new Estado { nome = "a_parado_N", kx = parado }, new Estado { nome = "b_reta_57", kx = reta },
                new Estado { nome = "c_corte", kx = corteE }, new Estado { nome = "d_partida", kx = partida },
                new Estado { nome = "e_abertura", kx = abertura }, new Estado { nome = "f_alertas_grau", kx = alerta },
                new Estado { nome = "g_motor_frio", kx = frio },
            };
        }

        public static void Lote()
        {
            int code = 0;
            try { Preparar(); if (!Environment.GetCommandLineArgs().Contains("-kxSoPreparar")) Previa(); } catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Previa()
        {
            var args = Environment.GetCommandLineArgs();
            int ia = Array.IndexOf(args, "-kxTelas"); var so = ia >= 0 && ia + 1 < args.Length ? new HashSet<string>(args[ia + 1].Split(',')) : null;
            int ip = Array.IndexOf(args, "-kxPxMm"); float pxMm = ip >= 0 ? float.Parse(args[ip + 1], System.Globalization.CultureInfo.InvariantCulture) : 10f;
            string saida = Path.GetFullPath("Logs/Visual/painel_oled/previa"); Directory.CreateDirectory(saida);
            var json = Resources.Load<TextAsset>("PainelOLED/telas_medidas");
            var lista = JsonUtility.FromJson<KxPainelOLED.ListaTelas>(json.text).telas;
            var modelo = AssetDatabase.LoadAssetAtPath<Material>(Material);
            var go = new GameObject("_previa"); go.hideFlags = HideFlags.HideAndDontSave;
            var camGo = new GameObject("_camera_previa"); camGo.hideFlags = HideFlags.HideAndDontSave;
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.16f, .16f, .17f);
            cam.transform.position = new Vector3(0, 0, -1); cam.transform.rotation = Quaternion.identity; cam.nearClipPlane = .1f; cam.farClipPlane = 5f;
            cam.cullingMask = 1 << 30; go.layer = 30;
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black;
            foreach (var t in lista)
            {
                string chave = $"{t.moto}_{t.indice}";
                if (so != null && !so.Contains(chave)) continue;
                var malha = Resources.Load<Mesh>("PainelOLED/" + t.malha);
                if (malha == null) { Debug.LogWarning("sem malha " + t.malha); continue; }
                // malha achatada no plano do UV (mm → m), nos dois sentidos de giro
                var uv = malha.uv; var tri = malha.triangles;
                var plana = new Mesh();
                var pos = new Vector3[uv.Length]; for (int i = 0; i < uv.Length; i++) pos[i] = new Vector3(uv[i].x, uv[i].y, 0) / 1000f;
                var tri2 = new int[tri.Length * 2]; for (int i = 0; i < tri.Length; i += 3) { tri2[i] = tri[i]; tri2[i + 1] = tri[i + 1]; tri2[i + 2] = tri[i + 2]; tri2[tri.Length + i] = tri[i]; tri2[tri.Length + i + 1] = tri[i + 2]; tri2[tri.Length + i + 2] = tri[i + 1]; }
                plana.vertices = pos; plana.uv = uv; plana.normals = Array.ConvertAll(pos, _ => Vector3.back); plana.triangles = tri2; plana.RecalculateBounds();
                mf.sharedMesh = plana;
                var m = new Material(modelo);
                KxPainelOLED.ConfigurarMaterial(m, t.moto, t.indice, t.largura, t.altura);
                mr.sharedMaterial = m;
                int W = Mathf.CeilToInt((t.largura + 8) * pxMm), H = Mathf.CeilToInt((t.altura + 8) * pxMm);
                cam.orthographicSize = (t.altura + 8) / 2000f; cam.aspect = (float)W / H;
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                cam.targetTexture = rt;
                KxPainelOLED.Ficha(t.moto, out float corte, out float lenta);
                foreach (var e in Estados(corte, lenta))
                {
                    for (int k = 0; k < 9; k++) m.SetVector("_Kx" + k, e.kx[k]);
                    cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(saida, $"tela_{t.moto:00}_{t.indice}_{e.nome}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
                cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(m); Object.DestroyImmediate(plana);
            }
            Object.DestroyImmediate(go); Object.DestroyImmediate(camGo);
            Debug.Log("[KxPainelOLED] prévia em " + saida);
        }
    }
}
