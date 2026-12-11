using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>Telas da oficina numa oficina do mapa. -kxModo hud</summary>
    public static partial class KxTesteReforma
    {
        static Camera camUi; static RenderTexture rtUi;
        static void Ui(Hud h, string met, params object[] a) => typeof(Hud).GetMethods(BF).First(x => x.Name == met && x.GetParameters().Length == a.Length).Invoke(h, a);
        static void Camada() { foreach (var c in Object.FindObjectsByType<Canvas>()) if (c.worldCamera == camUi) foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5; Canvas.ForceUpdateCanvases(); }
        static IEnumerator FotoUi(string nome) { yield return Espera(2); Camada(); yield return Espera(4); RenderTexture.active = rtUi; var t = new Texture2D(rtUi.width, rtUi.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rtUi.width, rtUi.height), 0, 0); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(saida, nome + ".jpg"), t.EncodeToJPG(90)); Object.DestroyImmediate(t); }
        static IEnumerator Telas(MotoController m, int k)
        {
            var h = Object.FindAnyObjectByType<Hud>();
            if (camUi == null)
            {
                rtUi = new RenderTexture(1920, 1080, 24); camUi = new GameObject("câmera da interface").AddComponent<Camera>(); camUi.clearFlags = CameraClearFlags.SolidColor; camUi.cullingMask = 1 << 5; camUi.nearClipPlane = .1f; camUi.farClipPlane = 10f; camUi.transform.position = new Vector3(0, -5000, 0); camUi.targetTexture = rtUi; cam.cullingMask &= ~(1 << 5);
                foreach (var c in Object.FindObjectsByType<Canvas>()) if (c.renderMode != RenderMode.WorldSpace && c.isRootCanvas) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camUi; c.planeDistance = 1f; }
            }
            var of = Locais.Todos.First(l => l.tipo == Locais.Tipo.Oficina && !l.EmBreve); var rb = m.GetComponent<Rigidbody>(); rb.position = m.transform.position = of.porta + Vector3.up * .05f; yield return Espera(20); var mo = m.GetComponent<MotoMontagem>(); var c2 = m.GetComponent<MotoPersonalizacao>();
            Priv(h, "oficinaAba", 1); Priv(h, "categoriaMontagem", MotoSlot.Frente); Ui(h, "OpenLocalPanel", of); mo.Prever(mo.Encontrar(MotoSlot.Frente), "farol_redondo"); Ui(h, "RefreshLocalPanel"); yield return FotoUi("hud_" + k + "_frente");
            if (mo.Encontrar(MotoSlot.Placa) != null) { mo.CancelarPrevia(); Priv(h, "categoriaMontagem", MotoSlot.Placa); Priv(h, "focoPeca", true); mo.Prever(mo.Encontrar(MotoSlot.Placa), "nenhuma"); Ui(h, "RefreshLocalPanel"); yield return FotoUi("hud_" + k + "_placa"); Priv(h, "focoPeca", false); }
            foreach (var (slot, id) in new[] { (MotoSlot.LuzFarol, 0), (MotoSlot.LuzSetas, 1), (MotoSlot.LuzLanterna, 1), (MotoSlot.LuzPartida, 1) })
            {
                var s = mo.Encontrar(slot); if (s == null) continue; mo.CancelarPrevia(); Priv(h, "categoriaMontagem", slot); Priv(h, "focoPeca", true); mo.Prever(s, s.variantes[Mathf.Min(id, s.variantes.Count - 1)].id); Ui(h, "RefreshLocalPanel"); yield return Espera(75); yield return FotoUi("hud_" + k + "_" + slot); Priv(h, "focoPeca", false);
            }
            Ui(h, "CloseLocalPanel"); yield return Espera(5); KxMotoEletronica.Pedir(2); yield return Espera(12); for (int i = 0; i < 90 && !m.GetComponent<KxMotoEletronica>().PiscaEsq; i++) yield return null; yield return FotoUi("hud_" + k + "_jogo_alerta"); KxMotoEletronica.Pedir(2); yield return Espera(3);
            Ui(h, "TogglePause"); yield return FotoUi("hud_" + k + "_pausa"); Ui(h, "TogglePause"); yield return Espera(3); Ui(h, "OpenLocalPanel", of);
            mo.CancelarPrevia(); Priv(h, "oficinaAba", 2); Priv(h, "regiaoPintura", "Tanque"); Ui(h, "RefreshLocalPanel"); c2.IniciarPrevia(); c2.PintarCarroceria(new Color(.10f, .45f, .40f), 4); Ui(h, "RefreshLocalPanel"); yield return FotoUi("hud_" + k + "_pintura"); Ui(h, "CloseLocalPanel"); yield return Espera(3); Conferir($"{k} fechar sem aplicar cancela", !c2.EmPrevia && c2.CapturarCores().Count == 0);
            foreach (var (t, ok) in new[] { ("#A01020", true), ("a01020", true), ("160,16,32", true), ("300,1,1", false), ("#12", false), ("azul", false), ("", false) }) Conferir("cor digitada " + t, Hud.LerCor(t, out _) == ok);
        }
    }
}
